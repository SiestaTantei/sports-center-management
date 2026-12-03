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
        SessionEndTime   = booking.Session?.EndTime ?? default,
        SessionStatus    = booking.Session?.Status ?? string.Empty,
        RoomName         = booking.Session?.Room?.Name ?? string.Empty,
        CoachName        = booking.Session?.Coach?.FullName ?? string.Empty,
        MemberId         = booking.MemberId,
        MemberName       = booking.Member?.FullName ?? string.Empty,
        MemberPhone      = booking.Member?.Phone ?? string.Empty,
        SubscriptionId   = booking.SubscriptionId,
        BookedBy         = booking.BookedBy,
        Status           = booking.Status,
        BookedAt         = booking.BookedAt,
        CancelledAt      = booking.CancelledAt,
        CancelReason     = booking.CancelReason,
        CheckedInAt      = booking.CheckedInAt,
    };
}
