namespace SportsCenterManagement.Domain.Entities;

public class ClassBooking
{
    public long Id { get; set; }
    public long SessionId { get; set; }
    public long MemberId { get; set; }
    public long SubscriptionId { get; set; }
    public long BookedBy { get; set; }
    public string Status { get; set; } = "BOOKED";      // BOOKED | CANCELLED | ATTENDED | NO_SHOW
    public DateTimeOffset BookedAt { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public string? CancelReason { get; set; }
    public DateTimeOffset? CheckedInAt { get; set; }

    // Navigation
    public ClassSession Session { get; set; } = default!;
    public User Member { get; set; } = default!;
    public Subscription Subscription { get; set; } = default!;
}
