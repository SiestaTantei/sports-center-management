using System.Text.Json;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Checkins;
using SportsCenterManagement.Application.Mappers;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Application.Services.Implementations;

public sealed class CheckinService(
    IUnitOfWork              unitOfWork,
    IMemberCheckinRepository checkinRepo,
    IUserRepository          userRepo,
    ISubscriptionRepository  subRepo,
    IClassBookingRepository  bookingRepo,
    IAuditLogRepository      auditLogRepo) : ICheckinService
{
    private static readonly TimeSpan DuplicateCooldown = TimeSpan.FromMinutes(15);

    public async Task<ServiceResult<CheckinLookupResponse>> LookupMemberAsync(
        string identifier, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(identifier))
            return ServiceResult<CheckinLookupResponse>.Failure(
                ErrorCodes.ValidationError, "Vui lòng nhập mã hội viên, số điện thoại hoặc email.");

        var trimmed = identifier.Trim();
        User? member = !trimmed.StartsWith('0') && long.TryParse(trimmed, out var numericId) && trimmed.Length <= 8
            ? await userRepo.GetByIdWithProfileAsync(numericId, ct)
            : null;

        member ??= await userRepo.GetByMemberCodeOrPhoneAsync(trimmed, ct);

        if (member is null || member.Role?.Code != RoleCodes.Member)
            return ServiceResult<CheckinLookupResponse>.Failure(
                ErrorCodes.UserNotFound, "Không tìm thấy hội viên khớp với thông tin tra cứu.");

        var subs  = await subRepo.GetByMemberIdAsync(member.Id, ct);
        var today = VietnamClock.Today;
        var (chosenSub, canCheckin, evalStatus, evalMsg, _) = EvaluateMembership(member, subs, today, hasClassBooking: false);

        var dayStart = VietnamClock.StartOfDay(today);
        var dayEnd   = VietnamClock.StartOfDay(today.AddDays(1));
        var bookings = await bookingRepo.GetMemberBookingsForDateRangeAsync(member.Id, dayStart, dayEnd, ct);

        if (chosenSub is not null)
            chosenSub.Member = member;

        return ServiceResult<CheckinLookupResponse>.Success(new CheckinLookupResponse
        {
            Member              = UserMapper.ToResponse(member),
            CurrentSubscription = chosenSub is not null ? MembershipMapper.ToSubscriptionResponse(chosenSub) : null,
            CanCheckin          = canCheckin,
            EvaluationStatus    = evalStatus,
            EvaluationMessage   = evalMsg,
            TodayBookings       = bookings.Select(b => new CheckinTodayBookingSummary
            {
                BookingId = b.Id,
                SessionId = b.SessionId,
                ClassName = b.Session.Class.Name,
                RoomName  = b.Session.Room.Name,
                CoachName = b.Session.Coach.FullName,
                StartTime = b.Session.StartTime,
                EndTime   = b.Session.EndTime,
                Status    = b.Status,
            }).ToList(),
        });
    }

    public async Task<ServiceResult<CheckinResponse>> CreateCheckinAsync(
        CreateCheckinRequest request, long staffId, CancellationToken ct = default)
    {
        await using var tx = await unitOfWork.BeginTransactionAsync(ct);

        var lockedUser = await userRepo.GetByIdForUpdateAsync(request.MemberId, ct);
        if (lockedUser is null)
            return ServiceResult<CheckinResponse>.Failure(ErrorCodes.UserNotFound, "Không tìm thấy hội viên.");

        var member = await userRepo.GetByIdWithProfileAsync(request.MemberId, ct);
        if (member is null || member.Role?.Code != RoleCodes.Member)
            return ServiceResult<CheckinResponse>.Failure(ErrorCodes.ValidationError, "Tài khoản không phải hội viên (MEMBER).");

        var now = DateTimeOffset.UtcNow;

        // 1. Chống bấm đúp check-in trong vòng 15 phút
        var recent = await checkinRepo.GetLatestByMemberSinceAsync(member.Id, now - DuplicateCooldown, ct);
        if (recent is not null)
        {
            var vnTime = recent.CheckedInAt.ToOffset(VietnamClock.Offset).ToString("HH:mm");
            return ServiceResult<CheckinResponse>.Failure(
                ErrorCodes.DuplicateCheckin,
                $"Hội viên vừa được điểm danh lúc {vnTime}. Không thể check-in trùng trong vòng 15 phút.");
        }

        // 2. Nếu có đính kèm buổi học đã đặt, kiểm tra booking hợp lệ
        ClassBooking? classBooking = null;
        if (request.ClassBookingId.HasValue)
        {
            classBooking = await bookingRepo.GetByIdWithDetailsAsync(request.ClassBookingId.Value, ct);
            if (classBooking is null || classBooking.MemberId != member.Id)
                return ServiceResult<CheckinResponse>.Failure(
                    ErrorCodes.BookingNotFound, "Không tìm thấy lượt đặt lớp của hội viên này.");

            if (classBooking.Status != BookingStatus.Booked && classBooking.Status != BookingStatus.Attended)
                return ServiceResult<CheckinResponse>.Failure(
                    ErrorCodes.BookingInvalidStatus,
                    $"Lượt đặt lớp đang ở trạng thái '{classBooking.Status}', không thể điểm danh.");

            // Lượt đặt chỉ dùng để vào cửa đúng ngày của buổi học, và buổi học phải còn diễn ra.
            if (classBooking.Session.Status == SessionStatus.Cancelled)
                return ServiceResult<CheckinResponse>.Failure(
                    ErrorCodes.SessionCancelled, "Buổi học của lượt đặt này đã bị huỷ.");
            var sessionDate = DateOnly.FromDateTime(classBooking.Session.StartTime.ToOffset(VietnamClock.Offset).DateTime);
            if (sessionDate != VietnamClock.Today)
                return ServiceResult<CheckinResponse>.Failure(
                    ErrorCodes.BookingInvalidStatus,
                    $"Lượt đặt này dành cho buổi học ngày {sessionDate:dd/MM/yyyy}, không dùng để check-in hôm nay.");
            if (now > classBooking.Session.EndTime)
                return ServiceResult<CheckinResponse>.Failure(
                    ErrorCodes.BookingInvalidStatus, "Buổi học của lượt đặt này đã kết thúc.");
        }

        // 3. Kiểm tra tự động hiệu lực gói tập (check-in ra/vào cổng trung tâm của hội viên; điểm danh buổi học thuộc quyền HLV)
        var subs  = await subRepo.GetByMemberIdAsync(member.Id, ct);
        var today = VietnamClock.Today;
        var (chosenSub, canCheckin, evalStatus, evalMsg, errorCode) =
            EvaluateMembership(member, subs, today, hasClassBooking: classBooking is not null);

        if (!canCheckin)
            return ServiceResult<CheckinResponse>.Failure(errorCode ?? ErrorCodes.NoActiveSubscription, evalMsg);

        var checkin = new MemberCheckin
        {
            MemberId       = member.Id,
            SubscriptionId = chosenSub?.Id,
            ClassBookingId = classBooking?.Id,
            CheckedInBy    = staffId,
            CheckinStatus  = evalStatus,
            WarningMessage = evalStatus == CheckinStatus.Warning ? evalMsg : null,
            CheckedInAt    = now,
            Note           = request.Note?.Trim(),
        };

        await checkinRepo.AddAsync(checkin, ct);
        await unitOfWork.SaveChangesAsync(ct);

        await auditLogRepo.LogAsync(
            actorId:    staffId,
            action:     "MEMBER_CHECKIN",
            entityType: "MemberCheckin",
            entityId:   checkin.Id.ToString(),
            newValues:  JsonSerializer.Serialize(new
            {
                checkin.MemberId,
                checkin.SubscriptionId,
                checkin.ClassBookingId,
                checkin.CheckinStatus,
                checkin.WarningMessage,
            }),
            ct: ct);

        await tx.CommitAsync(ct);

        var saved = await checkinRepo.GetByIdWithDetailsAsync(checkin.Id, ct);
        return ServiceResult<CheckinResponse>.Success(MapToResponse(saved!));
    }

    public async Task<ServiceResult<CheckinResponse>> CheckoutAsync(
        long checkinId, long staffId, CancellationToken ct = default)
    {
        var checkin = await checkinRepo.GetByIdWithDetailsAsync(checkinId, ct);
        if (checkin is null)
            return ServiceResult<CheckinResponse>.Failure(ErrorCodes.CheckinNotFound, "Không tìm thấy lượt điểm danh.");

        if (checkin.CheckedOutAt.HasValue)
            return ServiceResult<CheckinResponse>.Failure(ErrorCodes.Conflict, "Hội viên đã được ghi nhận ra về trước đó.");

        checkin.CheckedOutAt = DateTimeOffset.UtcNow;
        checkinRepo.Update(checkin);
        await checkinRepo.SaveChangesAsync(ct);

        return ServiceResult<CheckinResponse>.Success(MapToResponse(checkin));
    }

    public async Task<ServiceResult<TodayCheckinListResponse>> GetCheckinsByDateAsync(
        CheckinFilterQuery query, CancellationToken ct = default)
    {
        var date     = query.Date ?? VietnamClock.Today;
        var startUtc = VietnamClock.StartOfDay(date);
        var endUtc   = VietnamClock.StartOfDay(date.AddDays(1));

        var (items, total, warningCount) = await checkinRepo.GetByDateRangePagedAsync(
            startUtc, endUtc, query.Keyword, query.Status, query.Page, query.PageSize, ct);

        var mapped = items.Select(MapToResponse).ToList();
        return ServiceResult<TodayCheckinListResponse>.Success(new TodayCheckinListResponse
        {
            Date         = date,
            TotalToday   = total,
            WarningCount = warningCount,
            Checkins     = PagedResult<CheckinResponse>.From(mapped, total, query.Page, query.PageSize),
        });
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static (Subscription? Sub, bool CanCheckin, string Status, string Message, string? ErrorCode)
        EvaluateMembership(User member, IReadOnlyList<Subscription> subs, DateOnly today, bool hasClassBooking)
    {
        if (member.Status != UserStatus.Active)
            return (null, false, CheckinStatus.Denied,
                $"Tài khoản hội viên đang ở trạng thái '{member.Status}', không thể điểm danh.",
                ErrorCodes.AccountInactive);

        // 1. Tìm gói ACTIVE đang trong thời hạn hiệu lực
        var validActive = subs
            .Where(s => s.Status == SubscriptionStatus.Active && s.StartDate <= today && s.EndDate >= today)
            .OrderByDescending(s => s.EndDate)
            .FirstOrDefault();

        if (validActive is not null)
        {
            if (!hasClassBooking && validActive.RemainingClasses.HasValue && validActive.RemainingClasses.Value <= 0)
                return (validActive, false, CheckinStatus.Denied,
                    $"Gói '{validActive.Plan?.Name}' đã sử dụng hết số buổi cho phép (0 buổi còn lại).",
                    ErrorCodes.RemainingClassesZero);

            var daysLeft = validActive.EndDate.DayNumber - today.DayNumber;
            var warnings = new List<string>();
            if (daysLeft <= 3)
                warnings.Add(daysLeft == 0 ? "hết hạn vào cuối ngày hôm nay" : $"chỉ còn {daysLeft} ngày sử dụng");
            if (validActive.RemainingClasses.HasValue && validActive.RemainingClasses.Value <= 2)
                warnings.Add($"chỉ còn {validActive.RemainingClasses.Value} buổi tập");

            if (warnings.Count > 0)
            {
                return (validActive, true, CheckinStatus.Warning,
                    $"Hợp lệ (Cảnh báo: Gói '{validActive.Plan?.Name}' {string.Join(", ", warnings)} — nhắc hội viên gia hạn).",
                    null);
            }

            return (validActive, true, CheckinStatus.Allowed,
                $"Gói '{validActive.Plan?.Name}' hợp lệ đến {validActive.EndDate:dd/MM/yyyy}.",
                null);
        }

        // 2. Gói đang bảo lưu (FROZEN)
        var frozen = subs.FirstOrDefault(s => s.Status == SubscriptionStatus.Frozen);
        if (frozen is not null)
            return (frozen, false, CheckinStatus.Denied,
                $"Gói '{frozen.Plan?.Name}' đang trong thời gian bảo lưu (FROZEN). Vui lòng mở lại gói trước khi check-in.",
                ErrorCodes.SubscriptionFrozen);

        // 3. Gói ACTIVE nhưng chưa tới ngày bắt đầu
        var upcoming = subs
            .Where(s => s.Status == SubscriptionStatus.Active && s.StartDate > today)
            .OrderBy(s => s.StartDate)
            .FirstOrDefault();
        if (upcoming is not null)
            return (upcoming, false, CheckinStatus.Denied,
                $"Gói '{upcoming.Plan?.Name}' chưa đến ngày hiệu lực (bắt đầu từ {upcoming.StartDate:dd/MM/yyyy}).",
                ErrorCodes.NoActiveSubscription);

        // 4. Gói đã hết hạn
        var expired = subs
            .Where(s => s.Status == SubscriptionStatus.Expired || (s.Status == SubscriptionStatus.Active && s.EndDate < today))
            .OrderByDescending(s => s.EndDate)
            .FirstOrDefault();
        if (expired is not null)
            return (expired, false, CheckinStatus.Denied,
                $"Gói '{expired.Plan?.Name}' đã hết hạn ngày {expired.EndDate:dd/MM/yyyy}. Vui lòng gia hạn gói tập.",
                ErrorCodes.SubscriptionExpired);

        return (null, false, CheckinStatus.Denied,
            "Hội viên chưa đăng ký gói tập nào đang hoạt động.",
            ErrorCodes.NoActiveSubscription);
    }

    private static CheckinResponse MapToResponse(MemberCheckin c) => new()
    {
        CheckinId           = c.Id,
        MemberId            = c.MemberId,
        MemberCode          = c.Member?.MemberProfile?.MemberCode ?? string.Empty,
        MemberName          = c.Member?.FullName ?? string.Empty,
        MemberPhone         = c.Member?.Phone ?? string.Empty,
        SubscriptionId      = c.SubscriptionId,
        PlanName            = c.Subscription?.Plan?.Name,
        SubscriptionEndDate = c.Subscription?.EndDate,
        RemainingClasses    = c.Subscription?.RemainingClasses,
        ClassBookingId      = c.ClassBookingId,
        ClassName           = c.ClassBooking?.Session?.Class?.Name,
        CheckinStatus       = c.CheckinStatus,
        WarningMessage      = c.WarningMessage,
        CheckedInAt         = c.CheckedInAt,
        CheckedOutAt        = c.CheckedOutAt,
        CheckedInByName     = c.CheckedInByStaff?.FullName ?? string.Empty,
        Note                = c.Note,
    };
}
