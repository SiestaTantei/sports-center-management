using System.Text.Json;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Bookings.Queries;
using SportsCenterManagement.Application.DTOs.Bookings.Requests;
using SportsCenterManagement.Application.DTOs.Bookings.Responses;
using SportsCenterManagement.Application.Mappers;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Application.Services.Implementations;

/// <summary>
/// Flow 2 — Đặt chỗ buổi học &amp; điểm danh.
///
/// Chống race-condition: mọi thao tác làm thay đổi sĩ số (đặt / huỷ) đều khoá dòng
/// <c>class_sessions</c> bằng <c>SELECT ... FOR UPDATE</c> trước, rồi mới khoá <c>subscriptions</c>.
/// Thứ tự khoá cố định (session → subscription) để không bị deadlock.
/// </summary>
public sealed class BookingService(
    IUnitOfWork             unitOfWork,
    IClassBookingRepository bookingRepo,
    IClassSessionRepository sessionRepo,
    ISubscriptionRepository subRepo,
    IUserRepository         userRepo,
    IAuditLogRepository     auditLogRepo) : IBookingService
{
    /// <summary>Mở điểm danh trước giờ học bao lâu.</summary>
    private static readonly TimeSpan AttendanceOpensBefore = TimeSpan.FromMinutes(30);

    /// <summary>Sau khi buổi học kết thúc bao lâu thì khoá sổ điểm danh.</summary>
    private static readonly TimeSpan AttendanceClosesAfter = TimeSpan.FromHours(24);
    // =========================================================================
    // ĐẶT CHỖ
    // =========================================================================

    public async Task<ServiceResult<BookingResponse>> CreateBookingAsync(
        CreateBookingRequest request, long actorId, string actorRole, CancellationToken ct = default)
    {
        // 1. Xác định hội viên được đặt chỗ
        long memberId;
        if (actorRole == RoleCodes.Member)
            memberId = actorId;                                  // tự đặt — bỏ qua request.MemberId
        else if (IsStaff(actorRole))
        {
            if (request.MemberId is not > 0)
                return Fail(ErrorCodes.ValidationError, "Vui lòng chọn hội viên cần đặt chỗ (memberId).");
            memberId = request.MemberId.Value;
        }
        else
            return Fail(ErrorCodes.Forbidden, "Bạn không có quyền đặt chỗ buổi học.");

        var member = await userRepo.GetByIdWithProfileAsync(memberId, ct);
        if (member is null)
            return Fail(ErrorCodes.UserNotFound, "Không tìm thấy hội viên.");
        if (member.Role?.Code != RoleCodes.Member || member.Status != UserStatus.Active)
            return Fail(ErrorCodes.MemberInvalid, "Tài khoản này không phải hội viên đang hoạt động.");

        await using var tx = await unitOfWork.BeginTransactionAsync(ct);

        // 2. Khoá buổi học — request đặt chỗ khác cho cùng buổi phải chờ tới khi COMMIT
        var session = await sessionRepo.GetByIdForUpdateAsync(request.SessionId, ct);
        if (session is null)
            return Fail(ErrorCodes.SessionNotFound, "Không tìm thấy buổi học.");
        if (session.Status == SessionStatus.Cancelled)
            return Fail(ErrorCodes.SessionCancelled, "Buổi học này đã bị huỷ.");
        if (session.Status != SessionStatus.Scheduled)
            return Fail(ErrorCodes.SessionInvalidStatus, $"Buổi học đang ở trạng thái '{session.Status}', không nhận đặt chỗ.");

        var now = DateTimeOffset.UtcNow;
        if (now >= session.StartTime)
            return Fail(ErrorCodes.SessionStarted, "Buổi học đã bắt đầu, không thể đặt chỗ nữa.");

        // Lớp đang tạm dừng: các buổi đã xếp (nếu chưa huỷ) vẫn diễn ra cho người đã đặt, nhưng không nhận thêm.
        var classStatus = (await sessionRepo.GetByIdWithDetailsAsync(session.Id, ct))?.Class?.Status;
        if (classStatus is not null && classStatus != ClassStatus.Active)
            return Fail(ErrorCodes.SessionInvalidStatus, "Lớp học này đang tạm dừng, không nhận đặt chỗ mới.");

        // 3. Chặn đặt trùng & trùng giờ
        if (await bookingRepo.GetActiveBookingAsync(session.Id, memberId, ct) is not null)
            return Fail(ErrorCodes.AlreadyBooked, "Hội viên đã đặt chỗ buổi học này rồi.");

        if (await bookingRepo.HasOverlappingBookingAsync(memberId, session.StartTime, session.EndTime, ct))
            return Fail(ErrorCodes.ScheduleConflict, "Hội viên đã đặt một buổi học khác trùng khung giờ này.");

        // 4. Sĩ số
        if (session.EnrolledCount >= session.MaxCapacity)
            return Fail(ErrorCodes.SessionFull, "Buổi học đã đủ chỗ.");

        // 5. Gói tập còn hiệu lực vào ngày học (theo giờ VN) và còn lượt
        var sessionDate = DateOnly.FromDateTime(session.StartTime.ToOffset(VietnamClock.Offset).DateTime);
        var usable = await subRepo.GetUsableForBookingAsync(memberId, sessionDate, ct)
                     ?? await ActivateNextQueuedEarlyAsync(memberId, sessionDate, actorId, ct);
        if (usable is null)
            return Fail(ErrorCodes.NoActiveSubscription,
                $"Hội viên không có gói tập còn hiệu lực và còn lượt vào ngày {sessionDate:dd/MM/yyyy}.");

        var subscription = await subRepo.GetByIdForUpdateAsync(usable.Id, ct);
        if (subscription is null
            || subscription.Status != SubscriptionStatus.Active
            || subscription.RemainingClasses is <= 0)
            return Fail(ErrorCodes.NoActiveSubscription, "Gói tập vừa hết lượt hoặc không còn hiệu lực. Vui lòng thử lại.");

        // 6. Ghi nhận
        var remainingBefore = subscription.RemainingClasses;
        if (subscription.RemainingClasses.HasValue)
        {
            subscription.RemainingClasses -= 1;
            subscription.UpdatedAt = now;
        }

        session.EnrolledCount += 1;
        session.UpdatedAt = now;

        var booking = new ClassBooking
        {
            SessionId      = session.Id,
            MemberId       = memberId,
            SubscriptionId = subscription.Id,
            BookedBy       = actorId,
            Status         = BookingStatus.Booked,
            BookedAt       = now,
        };
        await bookingRepo.AddAsync(booking, ct);

        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (IsUniqueViolation(ex))
        {
            // Lưới an toàn: uq_bookings_active_session_member (session_id, member_id) WHERE status='BOOKED'
            return Fail(ErrorCodes.AlreadyBooked, "Hội viên đã đặt chỗ buổi học này rồi.");
        }

        await tx.CommitAsync(ct);

        await auditLogRepo.LogAsync(
            actorId:    actorId,
            action:     actorRole == RoleCodes.Member ? "CREATE_BOOKING" : "COUNTER_BOOKING_CREATED",
            entityType: "ClassBooking",
            entityId:   booking.Id.ToString(),
            newValues:  JsonSerializer.Serialize(new
            {
                booking.SessionId,
                booking.MemberId,
                booking.SubscriptionId,
                RemainingClassesBefore = remainingBefore,
                RemainingClassesAfter  = subscription.RemainingClasses,
                session.EnrolledCount,
            }),
            ct: ct);

        return await LoadResponseAsync(booking.Id, ct);
    }

    // =========================================================================
    // TRA CỨU
    // =========================================================================

    public async Task<ServiceResult<BookingResponse>> GetByIdAsync(
        long bookingId, long actorId, string actorRole, CancellationToken ct = default)
    {
        var booking = await bookingRepo.GetByIdWithDetailsAsync(bookingId, ct);
        if (booking is null)
            return Fail(ErrorCodes.BookingNotFound, "Không tìm thấy lượt đặt chỗ.");

        if (!CanView(booking, actorId, actorRole))
            return Fail(ErrorCodes.Forbidden, "Bạn không có quyền xem lượt đặt chỗ này.");

        return ServiceResult<BookingResponse>.Success(BookingMapper.ToResponse(booking));
    }

    public async Task<ServiceResult<PagedResult<BookingResponse>>> GetPagedAsync(
        BookingFilterQuery query, CancellationToken ct = default)
    {
        var (items, total) = await bookingRepo.GetPagedAsync(
            query.MemberId, query.SessionId, query.CoachId, query.Status,
            query.Page, query.PageSize, ct);

        var mapped = items.Select(BookingMapper.ToResponse).ToList();
        return ServiceResult<PagedResult<BookingResponse>>.Success(
            PagedResult<BookingResponse>.From(mapped, total, query.Page, query.PageSize));
    }

    // =========================================================================
    // HUỶ ĐẶT CHỖ
    // =========================================================================

    public async Task<ServiceResult<BookingResponse>> CancelBookingAsync(
        long bookingId, CancelBookingRequest request, long actorId, string actorRole, CancellationToken ct = default)
    {
        var isMember = actorRole == RoleCodes.Member;
        if (!isMember && !IsStaff(actorRole))
            return Fail(ErrorCodes.Forbidden, "Bạn không có quyền huỷ đặt chỗ.");

        await using var tx = await unitOfWork.BeginTransactionAsync(ct);

        // Khoá booking trước — 2 request huỷ cùng lúc thì request sau thấy CANCELLED và dừng
        var booking = await bookingRepo.GetByIdForUpdateAsync(bookingId, ct);
        if (booking is null)
            return Fail(ErrorCodes.BookingNotFound, "Không tìm thấy lượt đặt chỗ.");

        if (isMember && booking.MemberId != actorId)
            return Fail(ErrorCodes.Forbidden, "Bạn chỉ có thể huỷ lượt đặt chỗ của chính mình.");

        if (booking.Status != BookingStatus.Booked)
            return Fail(ErrorCodes.BookingInvalidStatus,
                $"Chỉ huỷ được lượt đặt đang giữ chỗ (BOOKED). Trạng thái hiện tại: {booking.Status}.");

        var session = await sessionRepo.GetByIdForUpdateAsync(booking.SessionId, ct);
        var now = DateTimeOffset.UtcNow;
        if (session is not null && now >= session.StartTime)
            return Fail(ErrorCodes.SessionStarted, "Buổi học đã bắt đầu, không thể huỷ đặt chỗ.");

        var reason = request.CancelReason?.Trim();
        booking.Status       = BookingStatus.Cancelled;
        booking.CancelledAt  = now;
        booking.CancelReason = string.IsNullOrEmpty(reason)
            ? (isMember ? "Hội viên tự huỷ." : "Lễ tân huỷ tại quầy.")
            : reason;

        if (session is not null)
        {
            session.EnrolledCount = Math.Max(0, session.EnrolledCount - 1);
            session.UpdatedAt     = now;
        }

        // Hoàn lượt cho gói giới hạn số buổi — chỉ khi gói còn hiệu lực (gói đã huỷ/hết hạn thì lượt không dùng được nữa).
        var subscription = await subRepo.GetByIdForUpdateAsync(booking.SubscriptionId, ct);
        var refunded = false;
        if (subscription?.RemainingClasses is not null && SubscriptionQueue.CanReceiveRefundedClass(subscription))
        {
            subscription.RemainingClasses += 1;
            subscription.UpdatedAt = now;
            refunded = true;
        }

        await unitOfWork.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await auditLogRepo.LogAsync(
            actorId:    actorId,
            action:     "CANCEL_BOOKING",
            entityType: "ClassBooking",
            entityId:   booking.Id.ToString(),
            oldValues:  JsonSerializer.Serialize(new { Status = BookingStatus.Booked }),
            newValues:  JsonSerializer.Serialize(new
            {
                Status   = BookingStatus.Cancelled,
                booking.CancelReason,
                Refunded = refunded,
            }),
            ct: ct);

        return await LoadResponseAsync(booking.Id, ct);
    }

    // =========================================================================
    // ĐIỂM DANH
    // =========================================================================

    public Task<ServiceResult<BookingResponse>> CheckInAsync(
        long bookingId, long actorId, string actorRole, CancellationToken ct = default) =>
        SetAttendanceAsync(bookingId, BookingStatus.Attended, actorId, actorRole, ct);

    public Task<ServiceResult<BookingResponse>> MarkNoShowAsync(
        long bookingId, long actorId, string actorRole, CancellationToken ct = default) =>
        SetAttendanceAsync(bookingId, BookingStatus.NoShow, actorId, actorRole, ct);

    /// <summary>
    /// BOOKED/ATTENDED/NO_SHOW → ATTENDED | NO_SHOW, trong khung điểm danh:
    /// có mặt từ 30 phút trước giờ học, vắng chỉ sau khi buổi học bắt đầu, khoá sổ 24 giờ sau khi kết thúc.
    /// Trong khung được sửa qua lại "có mặt" ↔ "vắng" khi điểm danh nhầm.
    /// Lượt đã trừ lúc đặt chỗ — vắng mặt không được hoàn lượt.
    /// </summary>
    private async Task<ServiceResult<BookingResponse>> SetAttendanceAsync(
        long bookingId, string newStatus, long actorId, string actorRole, CancellationToken ct)
    {
        var booking = await bookingRepo.GetByIdWithDetailsAsync(bookingId, ct);
        if (booking is null)
            return Fail(ErrorCodes.BookingNotFound, "Không tìm thấy lượt đặt chỗ.");

        // Chỉ HLV phụ trách buổi học được điểm danh học viên (Lễ tân / Quản lý chỉ điểm danh HLV).
        if (actorRole != RoleCodes.Coach)
            return Fail(ErrorCodes.Forbidden, "Chỉ HLV phụ trách buổi học mới được điểm danh học viên.");
        if (booking.Session.CoachId != actorId)
            return Fail(ErrorCodes.Forbidden, "Bạn chỉ có thể điểm danh buổi học do mình phụ trách.");

        if (booking.Session.Status == SessionStatus.Cancelled)
            return Fail(ErrorCodes.SessionCancelled, "Buổi học đã bị huỷ, không thể điểm danh.");

        if (booking.Status == BookingStatus.Cancelled)
            return Fail(ErrorCodes.BookingInvalidStatus, "Lượt đặt chỗ đã bị huỷ, không thể điểm danh.");

        if (booking.Status == newStatus)
            return ServiceResult<BookingResponse>.Success(BookingMapper.ToResponse(booking));   // idempotent

        var now   = DateTimeOffset.UtcNow;
        var opens = newStatus == BookingStatus.Attended
            ? booking.Session.StartTime - AttendanceOpensBefore
            : booking.Session.StartTime;                         // chỉ đánh vắng khi buổi học đã bắt đầu
        var closes = booking.Session.EndTime + AttendanceClosesAfter;

        if (now < opens)
            return Fail(ErrorCodes.AttendanceNotOpen, newStatus == BookingStatus.Attended
                ? $"Chỉ điểm danh được từ {AttendanceOpensBefore.TotalMinutes:0} phút trước giờ học."
                : "Chỉ đánh dấu vắng sau khi buổi học đã bắt đầu.");
        if (now > closes)
            return Fail(ErrorCodes.AttendanceNotOpen,
                $"Đã khoá sổ điểm danh ({AttendanceClosesAfter.TotalHours:0} giờ sau khi buổi học kết thúc).");

        var oldStatus = booking.Status;
        booking.Status      = newStatus;
        booking.CheckedInAt = newStatus == BookingStatus.Attended ? now : null;

        await unitOfWork.SaveChangesAsync(ct);

        await auditLogRepo.LogAsync(
            actorId:    actorId,
            action:     newStatus == BookingStatus.Attended ? "CHECKIN_BOOKING" : "MARK_NO_SHOW",
            entityType: "ClassBooking",
            entityId:   booking.Id.ToString(),
            oldValues:  JsonSerializer.Serialize(new { Status = oldStatus }),
            newValues:  JsonSerializer.Serialize(new { Status = newStatus, booking.CheckedInAt }),
            ct: ct);

        return ServiceResult<BookingResponse>.Success(BookingMapper.ToResponse(booking));
    }

    // =========================================================================
    // HELPERS
    // =========================================================================

    private static bool IsStaff(string role) =>
        role is RoleCodes.Receptionist or RoleCodes.CenterManager;

    private static bool CanView(ClassBooking booking, long actorId, string actorRole) => actorRole switch
    {
        RoleCodes.Member => booking.MemberId == actorId,
        RoleCodes.Coach  => booking.Session.CoachId == actorId,
        _                => IsStaff(actorRole),
    };

    private async Task<ServiceResult<BookingResponse>> LoadResponseAsync(long bookingId, CancellationToken ct)
    {
        var loaded = await bookingRepo.GetByIdWithDetailsAsync(bookingId, ct);
        return loaded is null
            ? Fail(ErrorCodes.BookingNotFound, "Không tìm thấy lượt đặt chỗ.")
            : ServiceResult<BookingResponse>.Success(BookingMapper.ToResponse(loaded));
    }

    private static ServiceResult<BookingResponse> Fail(string code, string message) =>
        ServiceResult<BookingResponse>.Failure(code, message);

    /// <summary>PostgreSQL 23505 (unique_violation) — dò qua InnerException để Application không phụ thuộc Npgsql.</summary>
    private static bool IsUniqueViolation(Exception ex)
    {
        for (var curr = ex; curr is not null; curr = curr.InnerException)
        {
            if (curr.GetType().GetProperty("SqlState")?.GetValue(curr) as string == "23505")
                return true;
        }
        return false;
    }

    /// <summary>
    /// Gói đang dùng đã HẾT BUỔI nhưng hội viên đã thanh toán gói kế tiếp ⇒ kích hoạt gói kế tiếp ngay hôm nay
    /// (không chờ gói cũ hết ngày), các gói sau dời theo. Chạy trong transaction đặt lớp.
    /// Trả về gói dùng được cho ngày học sau khi kích hoạt (null nếu không có gì để kích hoạt).
    /// </summary>
    private async Task<Subscription?> ActivateNextQueuedEarlyAsync(
        long memberId, DateOnly sessionDate, long actorId, CancellationToken ct)
    {
        var today = VietnamClock.Today;
        var subs  = await subRepo.GetByMemberIdAsync(memberId, ct);

        var next  = SubscriptionQueue.FindEarlyActivation(subs, today, sessionDate);
        if (next is null)
            return null;

        var locked = await subRepo.GetByIdForUpdateAsync(next.Id, ct);
        if (locked is null || locked.Status != SubscriptionStatus.Active || locked.StartDate <= today)
            return null;

        var oldStart = locked.StartDate;
        var length   = locked.EndDate.DayNumber - locked.StartDate.DayNumber;
        locked.StartDate = today;
        locked.EndDate   = today.AddDays(length);
        locked.UpdatedAt = DateTimeOffset.UtcNow;
        var shifted = SubscriptionQueue.Rechain(subs, today);
        await unitOfWork.SaveChangesAsync(ct);

        await auditLogRepo.LogAsync(actorId, "EARLY_ACTIVATE_SUBSCRIPTION", nameof(Subscription), locked.Id.ToString(),
            oldValues: JsonSerializer.Serialize(new { StartDate = oldStart.ToString("yyyy-MM-dd") }),
            newValues: JsonSerializer.Serialize(new
            {
                StartDate = locked.StartDate.ToString("yyyy-MM-dd"),
                EndDate   = locked.EndDate.ToString("yyyy-MM-dd"),
                Reason    = "Gói trước đã hết buổi",
                Shifted   = shifted.Select(x => new { x.Sub.Id, NewStartDate = x.Sub.StartDate.ToString("yyyy-MM-dd") }),
            }),
            ct: ct);

        return await subRepo.GetUsableForBookingAsync(memberId, sessionDate, ct);
    }

    /// <summary>
    /// Cho hội viên biết TRƯỚC khi đặt: buổi học này sẽ trừ vào gói nào (gói đang dùng hay gói kế tiếp,
    /// có kích hoạt sớm gói kế tiếp không). Cùng quy tắc chọn gói với <see cref="CreateBookingAsync"/>.
    /// </summary>
    public async Task<ServiceResult<BookingSubscriptionPreviewResponse>> PreviewSubscriptionAsync(
        long memberId, long sessionId, CancellationToken ct = default)
    {
        var session = await sessionRepo.GetByIdAsync(sessionId, ct);
        if (session is null)
            return ServiceResult<BookingSubscriptionPreviewResponse>.Failure(ErrorCodes.SessionNotFound, "Không tìm thấy buổi học.");

        var today       = VietnamClock.Today;
        var sessionDate = DateOnly.FromDateTime(session.StartTime.ToOffset(VietnamClock.Offset).DateTime);
        var subs        = await subRepo.GetByMemberIdAsync(memberId, ct);

        var usable = await subRepo.GetUsableForBookingAsync(memberId, sessionDate, ct);
        var target = usable is null ? null : subs.FirstOrDefault(s => s.Id == usable.Id) ?? usable;
        var early  = false;
        if (target is null)
        {
            target = SubscriptionQueue.FindEarlyActivation(subs, today, sessionDate);
            early  = target is not null;
        }
        if (target is null)
            return ServiceResult<BookingSubscriptionPreviewResponse>.Failure(ErrorCodes.NoActiveSubscription,
                $"Bạn không có gói tập còn hiệu lực và còn lượt vào ngày {sessionDate:dd/MM/yyyy}.");

        var length = target.EndDate.DayNumber - target.StartDate.DayNumber;
        return ServiceResult<BookingSubscriptionPreviewResponse>.Success(new BookingSubscriptionPreviewResponse
        {
            SubscriptionId   = target.Id,
            PlanName         = target.Plan?.Name ?? string.Empty,
            RemainingClasses = target.RemainingClasses,
            StartDate        = early ? today : target.StartDate,
            EndDate          = early ? today.AddDays(length) : target.EndDate,
            IsCurrentPackage = !early && target.StartDate <= today,
            ActivatesEarly   = early,
        });
    }
}
