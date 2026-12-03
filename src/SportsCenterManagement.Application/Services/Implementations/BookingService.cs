using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Bookings.Queries;
using SportsCenterManagement.Application.DTOs.Bookings.Requests;
using SportsCenterManagement.Application.DTOs.Bookings.Responses;
using SportsCenterManagement.Application.Mappers;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Application.Services.Implementations;

public sealed class BookingService(
    IClassBookingRepository bookingRepo,
    IClassSessionRepository sessionRepo,
    ISubscriptionRepository subscriptionRepo,
    IUserRepository userRepo,
    IAuditLogRepository auditLogRepo) : IBookingService
{
    private static readonly TimeSpan MemberCancellationDeadline = TimeSpan.FromHours(4);

    public async Task<ServiceResult<BookingResponse>> CreateBookingAsync(
        CreateBookingRequest request, long bookedBy, long? memberIdOverride, CancellationToken ct = default)
    {
        var actor = await userRepo.GetByIdWithProfileAsync(bookedBy, ct);
        if (actor is null || actor.Status != UserStatus.Active)
            return ServiceResult<BookingResponse>.Failure(ErrorCodes.UserNotFound, "Không tìm thấy tài khoản thao tác.");

        var memberId = memberIdOverride ?? bookedBy;
        var member = memberId == bookedBy ? actor : await userRepo.GetByIdWithProfileAsync(memberId, ct);
        if (member is null || member.Status != UserStatus.Active || member.Role?.Code != RoleCodes.Member)
            return ServiceResult<BookingResponse>.Failure(ErrorCodes.UserNotFound, "Không tìm thấy hội viên hợp lệ.");
        if (memberIdOverride.HasValue && actor.Role?.Code != RoleCodes.Receptionist)
            return ServiceResult<BookingResponse>.Failure(ErrorCodes.Forbidden, "Chỉ lễ tân được đặt lớp hộ hội viên.");

        await using var transaction = await bookingRepo.BeginTransactionAsync(ct);
        var session = await sessionRepo.LockByIdAsync(request.SessionId, ct);
        if (session is null)
            return ServiceResult<BookingResponse>.Failure(ErrorCodes.SessionNotFound, "Không tìm thấy buổi học.");
        if (session.Status != SessionStatus.Scheduled || session.StartTime <= DateTimeOffset.UtcNow)
            return ServiceResult<BookingResponse>.Failure(ErrorCodes.SessionCancelled, "Buổi học đã đóng, bị hủy hoặc đã bắt đầu.");
        if (session.EnrolledCount >= session.MaxCapacity)
            return ServiceResult<BookingResponse>.Failure(ErrorCodes.SessionFull, "Buổi học đã đủ sĩ số.");

        var subscription = await subscriptionRepo.LockEligibleForBookingAsync(memberId, GetClassDate(session.StartTime), ct);
        if (subscription is null)
            return ServiceResult<BookingResponse>.Failure(ErrorCodes.Forbidden,
                "Hội viên không có gói còn hiệu lực vào ngày học hoặc đã hết lượt.");

        if (await bookingRepo.HasActiveBookingAsync(session.Id, memberId, ct))
            return ServiceResult<BookingResponse>.Failure(ErrorCodes.AlreadyBooked, "Hội viên đã đặt buổi học này.");
        if (await bookingRepo.HasOverlappingBookingAsync(memberId, session.StartTime, session.EndTime, ct))
            return ServiceResult<BookingResponse>.Failure(ErrorCodes.BookingScheduleConflict, "Hội viên đã có lớp khác trùng khung giờ.");

        var now = DateTimeOffset.UtcNow;
        var booking = new ClassBooking
        {
            SessionId = session.Id,
            MemberId = memberId,
            SubscriptionId = subscription.Id,
            BookedBy = bookedBy,
            Status = BookingStatus.Booked,
            BookedAt = now,
        };
        session.EnrolledCount++;
        session.UpdatedAt = now;
        if (subscription.RemainingClasses.HasValue) subscription.RemainingClasses--;
        subscription.UpdatedAt = now;
        await bookingRepo.AddAsync(booking, ct);
        await bookingRepo.SaveChangesAsync(ct);

        if (actor.Role?.Code == RoleCodes.Receptionist)
            await auditLogRepo.LogAsync(bookedBy, "COUNTER_BOOKING_CREATED", "class_bookings", booking.Id.ToString(),
                newValues: "{\"status\":\"BOOKED\"}", ct: ct);

        var saved = await bookingRepo.GetActiveBookingAsync(session.Id, memberId, ct) ?? booking;
        var response = BookingMapper.ToResponse(saved);
        await transaction.CommitAsync(ct);
        return ServiceResult<BookingResponse>.Success(response);
    }

    public async Task<ServiceResult> CancelBookingAsync(
        long bookingId, CancelBookingRequest request, long actorId, string actorRole, CancellationToken ct = default)
    {
        await using var transaction = await bookingRepo.BeginTransactionAsync(ct);
        var booking = await bookingRepo.LockByIdAsync(bookingId, ct);
        if (booking is null)
            return ServiceResult.Failure(ErrorCodes.BookingNotFound, "Không tìm thấy lượt đặt lớp.");
        var session = await sessionRepo.LockByIdAsync(booking.SessionId, ct);
        var subscription = await subscriptionRepo.LockByIdAsync(booking.SubscriptionId, ct);
        if (session is null || subscription is null)
            return ServiceResult.Failure(ErrorCodes.BookingNotFound, "Dữ liệu lượt đặt lớp không còn hợp lệ.");
        if (booking.Status != BookingStatus.Booked)
            return ServiceResult.Failure(ErrorCodes.BookingNotCancellable, "Chỉ lượt đặt đang BOOKED mới được hủy.");

        var isMemberOwner = actorRole == RoleCodes.Member && booking.MemberId == actorId;
        if (actorRole == RoleCodes.Member && !isMemberOwner)
            return ServiceResult.Failure(ErrorCodes.Forbidden, "Hội viên chỉ được hủy lượt đặt của mình.");
        var isStaff = actorRole is RoleCodes.Receptionist or RoleCodes.CenterManager;
        if (!isMemberOwner && !isStaff)
            return ServiceResult.Failure(ErrorCodes.Forbidden, "Vai trò hiện tại không được phép hủy lượt đặt.");

        var now = DateTimeOffset.UtcNow;
        if (session.StartTime <= now)
            return ServiceResult.Failure(ErrorCodes.BookingNotCancellable, "Không thể hủy lớp đã bắt đầu.");
        if (isMemberOwner && session.StartTime - now < MemberCancellationDeadline)
            return ServiceResult.Failure(ErrorCodes.BookingCancellationDeadlinePassed, "Hội viên cần hủy trước giờ học ít nhất 4 tiếng.");
        if (!isMemberOwner && session.StartTime - now < MemberCancellationDeadline && string.IsNullOrWhiteSpace(request.CancelReason))
            return ServiceResult.Failure(ErrorCodes.ValidationError, "Lễ tân cần ghi lý do khi hỗ trợ hủy sát giờ.");

        booking.Status = BookingStatus.Cancelled;
        booking.CancelledAt = now;
        booking.CancelReason = request.CancelReason?.Trim();
        session.EnrolledCount--;
        session.UpdatedAt = now;
        if (subscription.RemainingClasses.HasValue) subscription.RemainingClasses++;
        subscription.UpdatedAt = now;
        await bookingRepo.SaveChangesAsync(ct);

        if (!isMemberOwner && actorRole == RoleCodes.Receptionist)
            await auditLogRepo.LogAsync(actorId, "COUNTER_BOOKING_CANCELLED", "class_bookings", booking.Id.ToString(),
                newValues: "{\"status\":\"CANCELLED\"}", ct: ct);
        await transaction.CommitAsync(ct);
        return ServiceResult.Success();
    }

    public async Task<ServiceResult<PagedResult<BookingResponse>>> GetPagedAsync(BookingFilterQuery query, CancellationToken ct = default)
    {
        var (items, total) = await bookingRepo.GetPagedAsync(query.MemberId, query.SessionId, query.CoachId,
            query.Status, query.Page, query.PageSize, ct);
        var responses = items.Select(BookingMapper.ToResponse).ToList();
        return ServiceResult<PagedResult<BookingResponse>>.Success(
            PagedResult<BookingResponse>.From(responses, total, query.Page, query.PageSize));
    }

    public async Task<ServiceResult> CheckInAsync(long bookingId, long actorId, string actorRole, CancellationToken ct = default)
    {
        await using var transaction = await bookingRepo.BeginTransactionAsync(ct);
        var booking = await bookingRepo.LockByIdAsync(bookingId, ct);
        if (booking is null)
            return ServiceResult.Failure(ErrorCodes.BookingNotFound, "Không tìm thấy lượt đặt lớp.");
        var session = await sessionRepo.LockByIdAsync(booking.SessionId, ct);
        if (session is null)
            return ServiceResult.Failure(ErrorCodes.SessionNotFound, "Không tìm thấy buổi học.");
        if (booking.Status != BookingStatus.Booked)
            return ServiceResult.Failure(ErrorCodes.CheckInNotAllowed, "Chỉ hội viên có trạng thái BOOKED mới được điểm danh.");
        if (actorRole == RoleCodes.Coach && session.CoachId != actorId)
            return ServiceResult.Failure(ErrorCodes.Forbidden, "Huấn luyện viên chỉ được điểm danh lớp mình phụ trách.");
        if (actorRole is not (RoleCodes.Coach or RoleCodes.Receptionist or RoleCodes.CenterManager))
            return ServiceResult.Failure(ErrorCodes.Forbidden, "Vai trò hiện tại không được phép điểm danh.");

        booking.Status = BookingStatus.Attended;
        booking.CheckedInAt = DateTimeOffset.UtcNow;
        await bookingRepo.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return ServiceResult.Success();
    }

    private static DateOnly GetClassDate(DateTimeOffset startTime)
    {
        var vietnamTimeZone = TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time");
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(startTime, vietnamTimeZone).DateTime);
    }
}
