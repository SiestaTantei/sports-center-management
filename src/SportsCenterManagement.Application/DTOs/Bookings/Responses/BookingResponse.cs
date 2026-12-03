namespace SportsCenterManagement.Application.DTOs.Bookings.Responses;

public sealed class BookingResponse
{
    public long BookingId { get; init; }
    public long SessionId { get; init; }
    public string ClassName { get; init; } = default!;
    public DateTimeOffset SessionStartTime { get; init; }
    public long MemberId { get; init; }
    public string MemberName { get; init; } = default!;
    public string? MemberFitnessGoal { get; init; }
    public string Status { get; init; } = default!;    // BOOKED | CANCELLED | ATTENDED | NO_SHOW
    public DateTimeOffset BookedAt { get; init; }
    public DateTimeOffset? CancelledAt { get; init; }
    public string? CancelReason { get; init; }
    public DateTimeOffset? CheckedInAt { get; init; }
}
