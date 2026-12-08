using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Coach;

namespace SportsCenterManagement.Application.Services.Interfaces;

public interface INotificationService
{
    Task<ServiceResult<NotificationResponse>> SendAsync(CreateNotificationRequest request, long createdBy, CancellationToken ct = default);
    Task<ServiceResult<int>> SendToCoachMembersAsync(BroadcastNotificationRequest request, long coachId, CancellationToken ct = default);
    Task<ServiceResult<int>> SendBulkAsync(BulkNotificationRequest request, long coachId, CancellationToken ct = default);
    Task<ServiceResult<IReadOnlyList<NotificationResponse>>> GetByUserAsync(long userId, int page, int pageSize, CancellationToken ct = default);
    Task<ServiceResult<IReadOnlyList<NotificationResponse>>> GetSentAsync(long senderId, int page, int pageSize, CancellationToken ct = default);
    Task<ServiceResult<NotificationResponse>> MarkReadAsync(long notificationId, long userId, CancellationToken ct = default);
    Task<ServiceResult<int>> GetUnreadCountAsync(long userId, CancellationToken ct = default);
    Task<ServiceResult<int>> MarkAllReadAsync(long userId, CancellationToken ct = default);

    /// <summary>Tìm người nhận theo nhóm (học viên/HLV/nhân viên/tất cả) — có phân quyền theo vai trò người gửi.</summary>
    Task<ServiceResult<IReadOnlyList<NotificationRecipientResponse>>> GetRecipientsAsync(
        string audience, string? keyword, string senderRole, CancellationToken ct = default);

    /// <summary>Lễ tân/quản lý gửi thông báo tới danh sách người nhận (có kiểm tra quyền theo vai trò).</summary>
    Task<ServiceResult<int>> SendToRecipientsAsync(
        StaffSendNotificationRequest request, long senderId, string senderRole, CancellationToken ct = default);
}
