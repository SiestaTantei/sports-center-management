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
    /// <summary>Tổng số ngày đã bảo lưu của gói (cộng dồn mỗi lần mở lại) — giới hạn bởi SubscriptionRules.MaxFreezeDays.</summary>
    public int FrozenDaysUsed { get; set; }
    /// <summary>Loại lần mua: NEW (gói đầu) | RENEW (gia hạn, xếp hàng sau gói hiện có) | UPGRADE (nâng cấp, thay gói đang dùng). Null với dữ liệu cũ.</summary>
    public string? PurchaseType { get; set; }
    /// <summary>Số buổi chưa dùng được chuyển sang từ gói trước khi gói trước hết hạn (đã nằm trong RemainingClasses).</summary>
    public int CarriedOverClasses { get; set; }

    // Thông tin gói TẠI LÚC MUA (đổi giá / số buổi của gói sau này không ảnh hưởng gói đã bán).
    // PlanPrice null ⇒ dữ liệu cũ chưa có, dùng giá trị hiện tại của gói.
    /// <summary>Giá trị gói lúc mua (giá niêm yết; nâng cấp ⇒ giá đầy đủ của gói mới, phần trừ gói cũ là chiết khấu).</summary>
    public decimal? PlanPrice { get; set; }
    /// <summary>Số buổi của gói lúc mua (null = không giới hạn).</summary>
    public int? PlanMaxClasses { get; set; }
    /// <summary>Số ngày của gói lúc mua.</summary>
    public int? PlanDurationDays { get; set; }
    public long? CreatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    // Navigation
    public User Member { get; set; } = default!;
    public MembershipPlan Plan { get; set; } = default!;
    public ICollection<ClassBooking> ClassBookings { get; set; } = [];
    public ICollection<Payment> Payments { get; set; } = [];
}
