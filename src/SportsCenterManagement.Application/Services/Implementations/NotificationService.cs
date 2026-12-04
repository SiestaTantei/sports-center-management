using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Coach;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Application.Services.Implementations;

/// <summary>Gửi & quản lý thông báo cho người dùng (Coach / nhân viên gửi, học viên nhận).</summary>
public sealed class NotificationService(
    INotificationRepository notifRepo,
    IUserRepository userRepo,
    IClassSessionRepository sessionRepo) : INotificationService
{
    private static NotificationResponse ToResponse(Notification n) => new()
    {
        NotificationId = n.Id,
        UserId = n.UserId,
        CreatedBy = n.CreatedBy,
        Title = n.Title,
        Message = n.Message,
        Type = n.Type,
        RelatedUrl = n.RelatedUrl,
        IsRead = n.IsRead,
        CreatedAt = n.CreatedAt,
        ReadAt = n.ReadAt,
    };

    public async Task<ServiceResult<NotificationResponse>> SendAsync(
        CreateNotificationRequest request, long createdBy, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Title) || string.IsNullOrWhiteSpace(request.Message))
            return ServiceResult<NotificationResponse>.Failure(ErrorCodes.ValidationError, "Tiêu đề và nội dung thông báo không được để trống.");

        var recipient = await userRepo.GetByIdAsync(request.RecipientUserId, ct);
        if (recipient is null)
            return ServiceResult<NotificationResponse>.Failure(ErrorCodes.UserNotFound, "Không tìm thấy người nhận.");

        var notification = new Notification
        {
            UserId = request.RecipientUserId,
            CreatedBy = createdBy,
            Title = request.Title.Trim(),
            Message = request.Message.Trim(),
            Type = string.IsNullOrWhiteSpace(request.Type) ? NotificationType.General : request.Type.Trim(),
            RelatedUrl = request.RelatedUrl?.Trim(),
            IsRead = false,
            CreatedAt = DateTimeOffset.UtcNow,
        };
        await notifRepo.AddAsync(notification, ct);
        await notifRepo.SaveChangesAsync(ct);
        return ServiceResult<NotificationResponse>.Success(ToResponse(notification));
    }

    public async Task<ServiceResult<int>> SendToCoachMembersAsync(
        BroadcastNotificationRequest request, long coachId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Title) || string.IsNullOrWhiteSpace(request.Message))
            return ServiceResult<int>.Failure(ErrorCodes.ValidationError, "Tiêu đề và nội dung thông báo không được để trống.");

        var memberIds = await sessionRepo.GetCoachMemberIdsAsync(coachId, ct);
        if (memberIds.Count == 0)
            return ServiceResult<int>.Success(0);

        var count = await SaveManyAsync(memberIds, request.Title, request.Message, request.Type, request.RelatedUrl, coachId, ct);
        return ServiceResult<int>.Success(count);
    }

    public async Task<ServiceResult<int>> SendBulkAsync(
        BulkNotificationRequest request, long coachId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Title) || string.IsNullOrWhiteSpace(request.Message))
            return ServiceResult<int>.Failure(ErrorCodes.ValidationError, "Tiêu đề và nội dung thông báo không được để trống.");
        if (request.RecipientUserIds.Count == 0)
            return ServiceResult<int>.Failure(ErrorCodes.ValidationError, "Chọn ít nhất một người nhận.");

        // Chỉ cho phép gửi tới học viên thực sự thuộc lớp HLV phụ trách.
        var allowed = (await sessionRepo.GetCoachMemberIdsAsync(coachId, ct)).ToHashSet();
        var recipients = request.RecipientUserIds.Where(allowed.Contains).Distinct().ToList();
        if (recipients.Count == 0)
            return ServiceResult<int>.Failure(ErrorCodes.ValidationError, "Không có người nhận hợp lệ trong lớp bạn phụ trách.");

        var count = await SaveManyAsync(recipients, request.Title, request.Message, request.Type, request.RelatedUrl, coachId, ct);
        return ServiceResult<int>.Success(count);
    }

    private async Task<int> SaveManyAsync(
        IReadOnlyCollection<long> memberIds, string title, string message, string? type, string? relatedUrl, long coachId, CancellationToken ct)
    {
        var notifType = string.IsNullOrWhiteSpace(type) ? NotificationType.General : type.Trim();
        var now = DateTimeOffset.UtcNow;

        foreach (var memberId in memberIds)
        {
            await notifRepo.AddAsync(new Notification
            {
                UserId = memberId,
                CreatedBy = coachId,
                Title = title.Trim(),
                Message = message.Trim(),
                Type = notifType,
                RelatedUrl = relatedUrl?.Trim(),
                IsRead = false,
                CreatedAt = now,
            }, ct);
        }

        await notifRepo.SaveChangesAsync(ct);
        return memberIds.Count;
    }

    public async Task<ServiceResult<IReadOnlyList<NotificationResponse>>> GetByUserAsync(
        long userId, int page, int pageSize, CancellationToken ct = default)
    {
        var (items, _) = await notifRepo.GetByUserAsync(userId, page, pageSize, ct);
        return ServiceResult<IReadOnlyList<NotificationResponse>>.Success(items.Select(ToResponse).ToList());
    }

    public async Task<ServiceResult<IReadOnlyList<NotificationResponse>>> GetSentAsync(
        long senderId, int page, int pageSize, CancellationToken ct = default)
    {
        var items = await notifRepo.GetBySenderAsync(senderId, page, pageSize, ct);
        return ServiceResult<IReadOnlyList<NotificationResponse>>.Success(items.Select(ToResponse).ToList());
    }

    public async Task<ServiceResult<NotificationResponse>> MarkReadAsync(
        long notificationId, long userId, CancellationToken ct = default)
    {
        var notification = await notifRepo.GetByIdAsync(notificationId, ct);
        if (notification is null)
            return ServiceResult<NotificationResponse>.Failure("NOTIFICATION_NOT_FOUND", "Không tìm thấy thông báo.");
        if (notification.UserId != userId)
            return ServiceResult<NotificationResponse>.Failure(ErrorCodes.Forbidden, "Bạn không thể đánh dấu thông báo của người khác.");

        if (!notification.IsRead)
        {
            notification.IsRead = true;
            notification.ReadAt = DateTimeOffset.UtcNow;
            notifRepo.Update(notification);
            await notifRepo.SaveChangesAsync(ct);
        }
        return ServiceResult<NotificationResponse>.Success(ToResponse(notification));
    }

    public async Task<ServiceResult<int>> GetUnreadCountAsync(long userId, CancellationToken ct = default)
    {
        var count = await notifRepo.GetUnreadCountAsync(userId, ct);
        return ServiceResult<int>.Success(count);
    }
}
