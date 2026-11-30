namespace SportsCenterManagement.Application.DTOs.Payments.Responses;

public sealed class PaymentResponse
{
    public long PaymentId { get; init; }
    public string PaymentCode { get; init; } = default!;
    public long SubscriptionId { get; init; }
    public long MemberId { get; init; }
    public string MemberName { get; init; } = default!;
    public decimal Amount { get; init; }
    public string PaymentMethod { get; init; } = default!;
    public string Status { get; init; } = default!;
    public string? GatewayRef { get; init; }
    public DateTimeOffset? PaidAt { get; init; }
    public string? Note { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}
