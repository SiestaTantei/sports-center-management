using System.Security.Cryptography;
using System.Text.Json;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.SupportRequests;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Application.Services.Implementations;

public sealed class SupportRequestService(
    ISupportRequestRepository supportRepo,
    IUserRepository           userRepo,
    ISubscriptionRepository   subRepo,
    IPaymentRepository        paymentRepo,
    IAuditLogRepository       auditLogRepo) : ISupportRequestService
{
    public async Task<ServiceResult<PagedResult<SupportRequestResponse>>> GetPagedAsync(
        SupportRequestFilterQuery query, CancellationToken ct = default)
    {
        var (items, total) = await supportRepo.GetPagedAsync(
            query.Status, query.Priority, query.Category, query.MemberId, query.Keyword,
            query.Page, query.PageSize, ct);

        var mapped = items.Select(MapToResponse).ToList();
        return ServiceResult<PagedResult<SupportRequestResponse>>.Success(
            PagedResult<SupportRequestResponse>.From(mapped, total, query.Page, query.PageSize));
    }

    public async Task<ServiceResult<SupportRequestResponse>> GetByIdAsync(
        long id, CancellationToken ct = default)
    {
        var entity = await supportRepo.GetByIdWithDetailsAsync(id, ct);
        return entity is null
            ? ServiceResult<SupportRequestResponse>.Failure(ErrorCodes.SupportRequestNotFound, "Không tìm thấy phiếu yêu cầu hỗ trợ.")
            : ServiceResult<SupportRequestResponse>.Success(MapToResponse(entity));
    }

    public async Task<ServiceResult<SupportRequestResponse>> CreateAsync(
        CreateSupportRequestDto request, long staffId, CancellationToken ct = default)
    {
        var member = await userRepo.GetByIdWithProfileAsync(request.MemberId, ct);
        if (member is null || member.Role?.Code != RoleCodes.Member)
            return ServiceResult<SupportRequestResponse>.Failure(
                ErrorCodes.UserNotFound, "Không tìm thấy hội viên hoặc tài khoản không phải MEMBER.");

        if (request.AssignedTo.HasValue)
        {
            var assignee = await userRepo.GetByIdWithProfileAsync(request.AssignedTo.Value, ct);
            if (assignee is null || assignee.Status != UserStatus.Active)
                return ServiceResult<SupportRequestResponse>.Failure(
                    ErrorCodes.ValidationError, "Nhân sự được phân công không tồn tại hoặc không hoạt động.");
        }

        var now = DateTimeOffset.UtcNow;
        var ticketCode = $"SR-{VietnamClock.Now:yyyyMMdd}-{RandomNumberGenerator.GetInt32(1000, 9999)}";

        var linkCheck = await ValidateLinksAsync(request.MemberId, request.SubscriptionId, request.PaymentId, ct);
        if (linkCheck is not null) return linkCheck;

        var ticket = new SupportRequest
        {
            TicketCode  = ticketCode,
            MemberId    = request.MemberId,
            CreatedBy   = staffId,
            AssignedTo  = request.AssignedTo ?? staffId,
            SubscriptionId = request.SubscriptionId,
            PaymentId      = request.PaymentId,
            Category    = request.Category.Trim().ToUpperInvariant(),
            Priority    = request.Priority.Trim().ToUpperInvariant(),
            Subject     = request.Subject.Trim(),
            Description = request.Description.Trim(),
            Status      = SupportStatus.Pending,
            CreatedAt   = now,
            UpdatedAt   = now,
        };

        await supportRepo.AddAsync(ticket, ct);
        await supportRepo.SaveChangesAsync(ct);

        await auditLogRepo.LogAsync(
            actorId:    staffId,
            action:     "CREATE_SUPPORT_REQUEST",
            entityType: "SupportRequest",
            entityId:   ticket.Id.ToString(),
            newValues:  JsonSerializer.Serialize(new
            {
                ticket.TicketCode,
                ticket.MemberId,
                ticket.Category,
                ticket.Priority,
                ticket.Subject,
                ticket.Status,
            }),
            ct: ct);

        var loaded = await supportRepo.GetByIdWithDetailsAsync(ticket.Id, ct);
        return ServiceResult<SupportRequestResponse>.Success(MapToResponse(loaded!));
    }

    public async Task<ServiceResult<PagedResult<SupportRequestResponse>>> GetMineAsync(
        long memberId, SupportRequestFilterQuery query, CancellationToken ct = default)
    {
        var (items, total) = await supportRepo.GetPagedAsync(
            query.Status, query.Priority, query.Category, memberId, query.Keyword,
            query.Page, query.PageSize, ct);

        var mapped = items.Select(MapToResponse).ToList();
        return ServiceResult<PagedResult<SupportRequestResponse>>.Success(
            PagedResult<SupportRequestResponse>.From(mapped, total, query.Page, query.PageSize));
    }

    /// <summary>
    /// Hội viên tự gửi yêu cầu (bảo lưu / huỷ gói / hoàn tiền…): MemberId luôn là chính họ,
    /// gói/giao dịch đính kèm phải thuộc về họ.
    /// </summary>
    public async Task<ServiceResult<SupportRequestResponse>> CreateByMemberAsync(
        long memberId, CreateSupportRequestDto request, CancellationToken ct = default)
    {
        var member = await userRepo.GetByIdWithProfileAsync(memberId, ct);
        if (member is null || member.Role?.Code != RoleCodes.Member)
            return ServiceResult<SupportRequestResponse>.Failure(
                ErrorCodes.UserNotFound, "Không tìm thấy hội viên.");

        var linkCheck = await ValidateLinksAsync(memberId, request.SubscriptionId, request.PaymentId, ct);
        if (linkCheck is not null) return linkCheck;

        var now = DateTimeOffset.UtcNow;
        var ticket = new SupportRequest
        {
            TicketCode     = $"SR-{VietnamClock.Now:yyyyMMdd}-{RandomNumberGenerator.GetInt32(1000, 9999)}",
            MemberId       = memberId,
            CreatedBy      = memberId,
            AssignedTo     = null,
            SubscriptionId = request.SubscriptionId,
            PaymentId      = request.PaymentId,
            Category       = request.Category.Trim().ToUpperInvariant(),
            Priority       = string.IsNullOrWhiteSpace(request.Priority) ? SupportPriority.Normal : request.Priority.Trim().ToUpperInvariant(),
            Subject        = request.Subject.Trim(),
            Description    = request.Description.Trim(),
            Status         = SupportStatus.Pending,
            CreatedAt      = now,
            UpdatedAt      = now,
        };

        await supportRepo.AddAsync(ticket, ct);
        await supportRepo.SaveChangesAsync(ct);

        await auditLogRepo.LogAsync(
            actorId:    memberId,
            action:     "CREATE_SUPPORT_REQUEST_SELF",
            entityType: "SupportRequest",
            entityId:   ticket.Id.ToString(),
            newValues:  JsonSerializer.Serialize(new
            {
                ticket.TicketCode,
                ticket.Category,
                ticket.Subject,
                ticket.SubscriptionId,
                ticket.PaymentId,
            }),
            ct: ct);

        var loaded = await supportRepo.GetByIdWithDetailsAsync(ticket.Id, ct);
        return ServiceResult<SupportRequestResponse>.Success(MapToResponse(loaded!));
    }

    /// <summary>Gói/giao dịch đính kèm phải tồn tại và thuộc đúng hội viên.</summary>
    private async Task<ServiceResult<SupportRequestResponse>?> ValidateLinksAsync(
        long memberId, long? subscriptionId, long? paymentId, CancellationToken ct)
    {
        if (subscriptionId is { } sid)
        {
            var sub = await subRepo.GetByIdAsync(sid, ct);
            if (sub is null || sub.MemberId != memberId)
                return ServiceResult<SupportRequestResponse>.Failure(
                    ErrorCodes.SubscriptionNotFound, "Không tìm thấy gói tập của hội viên này.");
        }

        if (paymentId is { } pid)
        {
            var payment = await paymentRepo.GetByIdAsync(pid, ct);
            if (payment is null || payment.MemberId != memberId)
                return ServiceResult<SupportRequestResponse>.Failure(
                    ErrorCodes.PaymentNotFound, "Không tìm thấy giao dịch của hội viên này.");
        }

        return null;
    }

    public async Task<ServiceResult<SupportRequestResponse>> UpdateAsync(
        long id, UpdateSupportRequestDto request, long staffId, CancellationToken ct = default)
    {
        var ticket = await supportRepo.GetByIdWithDetailsAsync(id, ct);
        if (ticket is null)
            return ServiceResult<SupportRequestResponse>.Failure(
                ErrorCodes.SupportRequestNotFound, "Không tìm thấy phiếu yêu cầu hỗ trợ.");

        if (!string.IsNullOrWhiteSpace(request.Category))
            ticket.Category = request.Category.Trim().ToUpperInvariant();

        if (!string.IsNullOrWhiteSpace(request.Priority))
            ticket.Priority = request.Priority.Trim().ToUpperInvariant();

        if (!string.IsNullOrWhiteSpace(request.Subject))
            ticket.Subject = request.Subject.Trim();

        if (!string.IsNullOrWhiteSpace(request.Description))
            ticket.Description = request.Description.Trim();

        if (request.AssignedTo.HasValue)
            ticket.AssignedTo = request.AssignedTo.Value == 0 ? null : request.AssignedTo.Value;

        if (request.ResolutionNote is not null)
            ticket.ResolutionNote = request.ResolutionNote.Trim();

        var now = DateTimeOffset.UtcNow;
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            var newStatus = request.Status.Trim().ToUpperInvariant();
            ticket.Status     = newStatus;
            ticket.ResolvedAt = newStatus == SupportStatus.Resolved ? (ticket.ResolvedAt ?? now) : null;
        }

        ticket.UpdatedAt = now;
        supportRepo.Update(ticket);
        await supportRepo.SaveChangesAsync(ct);

        var loaded = await supportRepo.GetByIdWithDetailsAsync(ticket.Id, ct);
        return ServiceResult<SupportRequestResponse>.Success(MapToResponse(loaded!));
    }

    public async Task<ServiceResult<SupportRequestResponse>> UpdateStatusAsync(
        long id, UpdateSupportStatusRequest request, long staffId, CancellationToken ct = default)
    {
        var ticket = await supportRepo.GetByIdWithDetailsAsync(id, ct);
        if (ticket is null)
            return ServiceResult<SupportRequestResponse>.Failure(
                ErrorCodes.SupportRequestNotFound, "Không tìm thấy phiếu yêu cầu hỗ trợ.");

        var oldStatus = ticket.Status;
        var newStatus = request.Status.Trim().ToUpperInvariant();

        if (newStatus == SupportStatus.Resolved &&
            string.IsNullOrWhiteSpace(request.ResolutionNote) &&
            string.IsNullOrWhiteSpace(ticket.ResolutionNote))
        {
            return ServiceResult<SupportRequestResponse>.Failure(
                ErrorCodes.ValidationError, "Vui lòng nhập ghi chú kết quả xử lý khi đóng phiếu (RESOLVED).");
        }

        var now = DateTimeOffset.UtcNow;
        ticket.Status = newStatus;
        if (request.ResolutionNote is not null)
            ticket.ResolutionNote = request.ResolutionNote.Trim();

        ticket.ResolvedAt = newStatus == SupportStatus.Resolved ? now : null;
        ticket.UpdatedAt  = now;

        supportRepo.Update(ticket);
        await supportRepo.SaveChangesAsync(ct);

        await auditLogRepo.LogAsync(
            actorId:    staffId,
            action:     "UPDATE_SUPPORT_REQUEST_STATUS",
            entityType: "SupportRequest",
            entityId:   ticket.Id.ToString(),
            oldValues:  JsonSerializer.Serialize(new { Status = oldStatus }),
            newValues:  JsonSerializer.Serialize(new { Status = newStatus, ticket.ResolutionNote }),
            ct:         ct);

        var loaded = await supportRepo.GetByIdWithDetailsAsync(ticket.Id, ct);
        return ServiceResult<SupportRequestResponse>.Success(MapToResponse(loaded!));
    }

    private static SupportRequestResponse MapToResponse(SupportRequest r) => new()
    {
        Id             = r.Id,
        TicketCode     = r.TicketCode,
        MemberId       = r.MemberId,
        MemberCode     = r.Member?.MemberProfile?.MemberCode ?? string.Empty,
        MemberName     = r.Member?.FullName ?? string.Empty,
        MemberPhone    = r.Member?.Phone ?? string.Empty,
        CreatedBy      = r.CreatedBy,
        CreatedByName  = r.CreatedByStaff?.FullName ?? string.Empty,
        AssignedTo     = r.AssignedTo,
        AssignedToName = r.AssignedStaff?.FullName,
        SubscriptionId = r.SubscriptionId,
        PaymentId      = r.PaymentId,
        Category       = r.Category,
        Priority       = r.Priority,
        Subject        = r.Subject,
        Description    = r.Description,
        Status         = r.Status,
        ResolutionNote = r.ResolutionNote,
        ResolvedAt     = r.ResolvedAt,
        CreatedAt      = r.CreatedAt,
        UpdatedAt      = r.UpdatedAt,
    };
}
