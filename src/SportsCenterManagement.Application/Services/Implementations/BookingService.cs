using System.Text.Json;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Bookings.Queries;
using SportsCenterManagement.Application.DTOs.Bookings.Requests;
using SportsCenterManagement.Application.DTOs.Bookings.Responses;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Application.Services.Implementations;

public sealed class BookingService(
    IUnitOfWork             unitOfWork,
    IClassBookingRepository bookingRepo,
    IClassSessionRepository sessionRepo,
    ISubscriptionRepository subRepo,
    IUserRepository         userRepo,
    IAuditLogRepository     auditLogRepo) : IBookingService
{
    public async Task<ServiceResult<BookingResponse>> CreateBookingAsync(
        CreateBookingRequest request,
        long bookedBy,
        long? memberIdOverride,
        CancellationToken ct = default)
    {
        var targetMemberId = memberIdOverride ?? bookedBy;

        await using var tx = await unitOfWork.BeginTransactionAsync(ct);

        // Thứ tự khoá chống deadlock: users (member) -> class_sessions -> subscriptions
        var lockedUser = await userRepo.GetByIdForUpdateAsync(targetMemberId, ct);
        if (lockedUser is null)
            return ServiceResult<BookingResponse>.Failure(ErrorCodes.UserNotFound, "Không tìm thấy hội viên.");

        var member = await userRepo.GetByIdWithProfileAsync(targetMemberId, ct);
        if (member is null || member.Role?.Code != RoleCodes.Member)
            return ServiceResult<BookingResponse>.Failure(
                ErrorCodes.ValidationError, "Tài khoản được đặt lớp phải có vai trò hội viên (MEMBER).");

        if (member.Status != UserStatus.Active)
            return ServiceResult<BookingResponse>.Failure(
                ErrorCodes.AccountInactive, "Tài khoản hội viên đang bị khóa hoặc ngừng hoạt động.");

        var lockedSession = await sessionRepo.GetByIdForUpdateAsync(request.SessionId, ct);
        if (lockedSession is null)
            return ServiceResult<BookingResponse>.Failure(ErrorCodes.SessionNotFound, "Không tìm thấy buổi học.");

        if (lockedSession.Status == SessionStatus.Cancelled)
            return ServiceResult<BookingResponse>.Failure(ErrorCodes.SessionCancelled, "Buổi học này đã bị hủy.");

        if (lockedSession.Status == SessionStatus.Completed)
            return ServiceResult<BookingResponse>.Failure(
                ErrorCodes.SessionInvalidStatus, "Buổi học này đã kết thúc, không thể đặt chỗ.");

        var now = DateTimeOffset.UtcNow;
        if (lockedSession.EndTime <= now)
            return ServiceResult<BookingResponse>.Failure(
                ErrorCodes.SessionInvalidStatus, "Buổi học đã qua thời gian diễn ra.");

        // 1. Kiểm tra sức chứa lớp
        if (lockedSession.EnrolledCount >= lockedSession.MaxCapacity)
            return ServiceResult<BookingResponse>.Failure(
                ErrorCodes.SessionFull,
                $"Lớp học đã đầy ({lockedSession.EnrolledCount}/{lockedSession.MaxCapacity} học viên).");

        // 2. Kiểm tra đã đặt chính buổi này chưa
        if (await bookingRepo.HasActiveBookingAsync(lockedSession.Id, targetMemberId, ct))
            return ServiceResult<BookingResponse>.Failure(
                ErrorCodes.AlreadyBooked, "Hội viên đã đặt chỗ buổi học này rồi.");

        // 3. Kiểm tra trùng giờ với buổi học khác của cùng hội viên
        if (await bookingRepo.HasMemberTimeConflictAsync(targetMemberId, lockedSession.StartTime, lockedSession.EndTime, ct))
            return ServiceResult<BookingResponse>.Failure(
                ErrorCodes.BookingTimeConflict,
                "Hội viên đã có lịch đặt một lớp học khác giao thoa khung giờ này.");

        // 4. Kiểm tra gói tập hợp lệ tại ngày diễn ra buổi học
        var sessionDate = DateOnly.FromDateTime(lockedSession.StartTime.ToOffset(VietnamClock.Offset).DateTime);
        var subs        = await subRepo.GetByMemberIdAsync(targetMemberId, ct);

        var eligibleSubs = subs
            .Where(s => s.Status == SubscriptionStatus.Active && s.StartDate <= sessionDate && s.EndDate >= sessionDate)
            .OrderBy(s => s.EndDate)
            .ToList();

        if (eligibleSubs.Count == 0)
        {
            if (subs.Any(s => s.Status == SubscriptionStatus.Frozen))
                return ServiceResult<BookingResponse>.Failure(
                    ErrorCodes.SubscriptionFrozen,
                    "Gói tập của hội viên đang ở trạng thái bảo lưu (FROZEN), không thể đặt lớp.");

            if (subs.Any(s => s.Status == SubscriptionStatus.Active))
                return ServiceResult<BookingResponse>.Failure(
                    ErrorCodes.NoActiveSubscription,
                    $"Gói tập hiện tại không bao phủ ngày học {sessionDate:dd/MM/yyyy}.");

            return ServiceResult<BookingResponse>.Failure(
                ErrorCodes.NoActiveSubscription,
                "Hội viên chưa có gói tập đang hoạt động (ACTIVE) để đặt lớp.");
        }

        var chosenCandidate = eligibleSubs.FirstOrDefault(s => !s.RemainingClasses.HasValue || s.RemainingClasses.Value > 0);
        if (chosenCandidate is null)
            return ServiceResult<BookingResponse>.Failure(
                ErrorCodes.RemainingClassesZero,
                "Gói tập của hội viên đã hết số buổi đăng ký lớp còn lại.");

        var lockedSub = (await subRepo.GetByIdForUpdateAsync(chosenCandidate.Id, ct))!;
        if (lockedSub.Status != SubscriptionStatus.Active ||
            (lockedSub.RemainingClasses.HasValue && lockedSub.RemainingClasses.Value <= 0))
        {
            return ServiceResult<BookingResponse>.Failure(
                ErrorCodes.RemainingClassesZero,
                "Gói tập không còn buổi hợp lệ để đặt lớp.");
        }

        // 5. Cập nhật sĩ số buổi học, trừ buổi gói tập (nếu giới hạn) và lưu booking
        lockedSession.EnrolledCount += 1;
        lockedSession.UpdatedAt      = now;
        sessionRepo.Update(lockedSession);

        if (lockedSub.RemainingClasses.HasValue)
        {
            lockedSub.RemainingClasses -= 1;
            lockedSub.UpdatedAt         = now;
            subRepo.Update(lockedSub);
        }

        var booking = new ClassBooking
        {
            SessionId      = lockedSession.Id,
            MemberId       = targetMemberId,
            SubscriptionId = lockedSub.Id,
            BookedBy       = bookedBy,
            Status         = BookingStatus.Booked,
            BookedAt       = now,
        };

        await bookingRepo.AddAsync(booking, ct);
        await unitOfWork.SaveChangesAsync(ct);

        await auditLogRepo.LogAsync(
            actorId:    bookedBy,
            action:     "CREATE_CLASS_BOOKING",
            entityType: "ClassBooking",
            entityId:   booking.Id.ToString(),
            newValues:  JsonSerializer.Serialize(new
            {
                booking.SessionId,
                booking.MemberId,
                booking.SubscriptionId,
                booking.BookedBy,
                EnrolledCount    = lockedSession.EnrolledCount,
                RemainingClasses = lockedSub.RemainingClasses,
            }),
            ct: ct);

        await tx.CommitAsync(ct);

        var loaded = await bookingRepo.GetByIdWithDetailsAsync(booking.Id, ct);
        return ServiceResult<BookingResponse>.Success(MapToResponse(loaded!));
    }

    public async Task<ServiceResult> CancelBookingAsync(
        long bookingId, CancelBookingRequest request, long actorId, CancellationToken ct = default)
    {
        var existing = await bookingRepo.GetByIdWithDetailsAsync(bookingId, ct);
        if (existing is null)
            return ServiceResult.Failure(ErrorCodes.BookingNotFound, "Không tìm thấy lượt đặt lớp.");

        await using var tx = await unitOfWork.BeginTransactionAsync(ct);

        await userRepo.GetByIdForUpdateAsync(existing.MemberId, ct);
        var lockedSession = await sessionRepo.GetByIdForUpdateAsync(existing.SessionId, ct);
        var lockedSub     = await subRepo.GetByIdForUpdateAsync(existing.SubscriptionId, ct);
        var lockedBooking = await bookingRepo.GetByIdForUpdateAsync(bookingId, ct);

        if (lockedBooking is null)
            return ServiceResult.Failure(ErrorCodes.BookingNotFound, "Không tìm thấy lượt đặt lớp.");

        if (lockedBooking.Status == BookingStatus.Cancelled)
            return ServiceResult.Failure(ErrorCodes.Conflict, "Lượt đặt lớp này đã được hủy trước đó.");

        if (lockedBooking.Status != BookingStatus.Booked)
            return ServiceResult.Failure(
                ErrorCodes.BookingInvalidStatus,
                $"Chỉ có thể hủy lượt đặt đang ở trạng thái BOOKED (hiện tại: {lockedBooking.Status}).");

        if (lockedSession is not null && lockedSession.Status == SessionStatus.Completed)
            return ServiceResult.Failure(
                ErrorCodes.SessionInvalidStatus, "Không thể hủy đặt chỗ của buổi học đã hoàn thành.");

        var now = DateTimeOffset.UtcNow;
        lockedBooking.Status       = BookingStatus.Cancelled;
        lockedBooking.CancelledAt  = now;
        lockedBooking.CancelReason = string.IsNullOrWhiteSpace(request.CancelReason)
            ? "Hủy đặt lớp theo yêu cầu."
            : request.CancelReason.Trim();
        bookingRepo.Update(lockedBooking);

        if (lockedSession is not null && lockedSession.EnrolledCount > 0)
        {
            lockedSession.EnrolledCount -= 1;
            lockedSession.UpdatedAt      = now;
            sessionRepo.Update(lockedSession);
        }

        if (lockedSub is not null && lockedSub.RemainingClasses.HasValue)
        {
            lockedSub.RemainingClasses += 1;
            lockedSub.UpdatedAt         = now;
            subRepo.Update(lockedSub);
        }

        await unitOfWork.SaveChangesAsync(ct);

        await auditLogRepo.LogAsync(
            actorId:    actorId,
            action:     "CANCEL_CLASS_BOOKING",
            entityType: "ClassBooking",
            entityId:   bookingId.ToString(),
            newValues:  JsonSerializer.Serialize(new
            {
                Status            = BookingStatus.Cancelled,
                lockedBooking.CancelReason,
                EnrolledCount     = lockedSession?.EnrolledCount,
                RemainingClasses  = lockedSub?.RemainingClasses,
            }),
            ct: ct);

        await tx.CommitAsync(ct);
        return ServiceResult.Success();
    }

    public async Task<ServiceResult<PagedResult<BookingResponse>>> GetPagedAsync(
        BookingFilterQuery query, CancellationToken ct = default)
    {
        var fromUtc = query.FromDate?.ToUniversalTime();
        var toUtc   = query.ToDate?.ToUniversalTime();

        var (items, total) = await bookingRepo.GetPagedAsync(
            query.SessionId, query.MemberId, query.Status, fromUtc, toUtc,
            query.Page, query.PageSize, ct);

        var mapped = items.Select(MapToResponse).ToList();
        return ServiceResult<PagedResult<BookingResponse>>.Success(
            PagedResult<BookingResponse>.From(mapped, total, query.Page, query.PageSize));
    }

    public async Task<ServiceResult> CheckInAsync(
        long bookingId, long actorId, CancellationToken ct = default)
    {
        var booking = await bookingRepo.GetByIdWithDetailsAsync(bookingId, ct);
        if (booking is null)
            return ServiceResult.Failure(ErrorCodes.BookingNotFound, "Không tìm thấy lượt đặt lớp.");

        if (booking.Status == BookingStatus.Attended)
            return ServiceResult.Success(); // Idempotent

        if (booking.Status != BookingStatus.Booked)
            return ServiceResult.Failure(
                ErrorCodes.BookingInvalidStatus,
                $"Không thể điểm danh lượt đặt đang ở trạng thái '{booking.Status}'.");

        if (booking.Session.Status == SessionStatus.Cancelled)
            return ServiceResult.Failure(ErrorCodes.SessionCancelled, "Buổi học đã bị hủy, không thể điểm danh.");

        booking.Status      = BookingStatus.Attended;
        booking.CheckedInAt = DateTimeOffset.UtcNow;
        bookingRepo.Update(booking);
        await bookingRepo.SaveChangesAsync(ct);

        await auditLogRepo.LogAsync(
            actorId:    actorId,
            action:     "CHECKIN_CLASS_BOOKING",
            entityType: "ClassBooking",
            entityId:   bookingId.ToString(),
            newValues:  JsonSerializer.Serialize(new { booking.Status, booking.CheckedInAt }),
            ct:         ct);

        return ServiceResult.Success();
    }

    private static BookingResponse MapToResponse(ClassBooking b) => new()
    {
        BookingId        = b.Id,
        SessionId        = b.SessionId,
        ClassName        = b.Session?.Class?.Name ?? string.Empty,
        SportName        = b.Session?.Class?.Sport?.Name ?? string.Empty,
        RoomName         = b.Session?.Room?.Name ?? string.Empty,
        CoachName        = b.Session?.Coach?.FullName ?? string.Empty,
        SessionStartTime = b.Session?.StartTime ?? default,
        SessionEndTime   = b.Session?.EndTime ?? default,
        MemberId         = b.MemberId,
        MemberCode       = b.Member?.MemberProfile?.MemberCode ?? string.Empty,
        MemberName       = b.Member?.FullName ?? string.Empty,
        MemberPhone      = b.Member?.Phone ?? string.Empty,
        SubscriptionId   = b.SubscriptionId,
        BookedBy         = b.BookedBy,
        Status           = b.Status,
        BookedAt         = b.BookedAt,
        CancelledAt      = b.CancelledAt,
        CancelReason     = b.CancelReason,
        CheckedInAt      = b.CheckedInAt,
    };
}
