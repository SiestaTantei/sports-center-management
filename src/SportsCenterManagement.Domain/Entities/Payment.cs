namespace SportsCenterManagement.Domain.Entities;

public class Payment
{
    public long Id { get; set; }
    public string PaymentCode { get; set; } = default!;
    public long SubscriptionId { get; set; }
    public long MemberId { get; set; }
    public long? RecordedBy { get; set; }
    public decimal Amount { get; set; }
    public string PaymentMethod { get; set; } = default!; // CASH | BANK_TRANSFER | CARD_POS | ONLINE_GATEWAY
    public string Status { get; set; } = "PENDING";      // PENDING | PAID | FAILED | REFUNDED
    /// <summary>Số tiền thực hoàn cho khách (≤ Amount); chỉ có khi Status = REFUNDED.</summary>
    public decimal? RefundedAmount { get; set; }
    public string? GatewayRef { get; set; }
    public DateTimeOffset? PaidAt { get; set; }
    public string? Note { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    // Navigation
    public Subscription Subscription { get; set; } = default!;
    public User Member { get; set; } = default!;
    public Invoice? Invoice { get; set; }
}
