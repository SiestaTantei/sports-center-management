using SportsCenterManagement.Application.DTOs.Bookings.Responses;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Application.Mappers;

public static class BookingMapper
{
    public static BookingResponse ToResponse(ClassBooking booking) => new()
    {
        BookingId        = booking.Id,
        SessionId        = booking.SessionId,
        ClassName        = booking.Session?.Class?.Name ?? string.Empty,
        SessionStartTime = booking.Session?.StartTime ?? default,
        MemberId         = booking.MemberId,
        MemberName       = booking.Member?.FullName ?? string.Empty,
        MemberFitnessGoal = booking.Member?.MemberProfile?.FitnessGoal,
        Status           = booking.Status,
        BookedAt         = booking.BookedAt,
        CancelledAt      = booking.CancelledAt,
        CancelReason     = booking.CancelReason,
        CheckedInAt      = booking.CheckedInAt,
    };
}
