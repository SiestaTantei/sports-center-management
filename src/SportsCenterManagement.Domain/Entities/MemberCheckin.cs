namespace SportsCenterManagement.Domain.Entities;

public class MemberCheckin
{
    public long Id { get; set; }
    public long MemberId { get; set; }
    public long? SubscriptionId { get; set; }
    public long? ClassBookingId { get; set; }
    public long CheckedInBy { get; set; }
    public string CheckinStatus { get; set; } = "ALLOWED"; // ALLOWED | WARNING | DENIED
    public string? WarningMessage { get; set; }
    public DateTimeOffset CheckedInAt { get; set; }
    public DateTimeOffset? CheckedOutAt { get; set; }
    public string? Note { get; set; }

    // Navigation
    public User Member { get; set; } = default!;
    public Subscription? Subscription { get; set; }
    public ClassBooking? ClassBooking { get; set; }
    public User CheckedInByStaff { get; set; } = default!;
}
