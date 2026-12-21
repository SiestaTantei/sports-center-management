namespace SportsCenterManagement.Domain.Entities;

public class Subscription
{
    public long Id { get; set; }
    public long MemberId { get; set; }
    public int PlanId { get; set; }
    public long? SourceSubscriptionId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public int? RemainingClasses { get; set; }
    public string Status { get; set; } = "PENDING_PAYMENT"; // PENDING_PAYMENT | ACTIVE | FROZEN | EXPIRED | CANCELLED
    public DateOnly? FrozenAt { get; set; }
    public DateOnly? FrozenUntil { get; set; }
    public string? FreezeReason { get; set; }
    /// <summary>Loại lần mua: NEW (gói đầu) | RENEW (gia hạn, xếp hàng sau gói hiện có) | UPGRADE (nâng cấp, thay gói đang dùng). Null với dữ liệu cũ.</summary>
    public string? PurchaseType { get; set; }
    /// <summary>Số buổi chưa dùng được chuyển sang từ gói trước khi gói trước hết hạn (đã nằm trong RemainingClasses).</summary>
    public int CarriedOverClasses { get; set; }
    public long? CreatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    // Navigation
    public User Member { get; set; } = default!;
    public MembershipPlan Plan { get; set; } = default!;
    public ICollection<ClassBooking> ClassBookings { get; set; } = [];
    public ICollection<Payment> Payments { get; set; } = [];
}
