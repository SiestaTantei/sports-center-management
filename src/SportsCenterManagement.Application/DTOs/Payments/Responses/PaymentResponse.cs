namespace SportsCenterManagement.Application.DTOs.Payments.Responses;

public sealed class PaymentResponse
{
    public long PaymentId { get; init; }
    public string PaymentCode { get; init; } = default!;
    public long SubscriptionId { get; init; }
    public string SubscriptionStatus { get; init; } = default!;
    public DateOnly? SubscriptionStartDate { get; init; }
    public DateOnly? SubscriptionEndDate { get; init; }
    public long MemberId { get; init; }
    public string MemberName { get; init; } = default!;
    public int PlanId { get; init; }
    public string PlanName { get; init; } = default!;
    /// <summary>NEW | RENEW | UPGRADE (null với đơn cũ).</summary>
    public string? PurchaseType { get; init; }
    public decimal Amount { get; init; }
    /// <summary>Số tiền thực hoàn (chỉ có khi Status = REFUNDED).</summary>
    public decimal? RefundedAmount { get; init; }
    public string PaymentMethod { get; init; } = default!;
    public string Status { get; init; } = default!;
    public string? GatewayRef { get; init; }
    public long? RecordedBy { get; init; }
    public string? RecordedByName { get; init; }
    public DateTimeOffset? PaidAt { get; init; }
    public string? Note { get; init; }
    public long? InvoiceId { get; init; }
    public string? InvoiceNumber { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}
