using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Payments.Requests;

/// <summary>Lễ tân dùng để ghi nhận thanh toán tại quầy cho một subscription.</summary>
public sealed class CreatePaymentRequest
{
    [Required]
    [Range(1, long.MaxValue)]
    public long SubscriptionId { get; init; }

    [Required]
    [RegularExpression(@"CASH|BANK_TRANSFER|CARD_POS|ONLINE_GATEWAY",
        ErrorMessage = "paymentMethod phải là CASH, BANK_TRANSFER, CARD_POS hoặc ONLINE_GATEWAY.")]
    public string PaymentMethod { get; init; } = default!;

    [MaxLength(100)]
    public string? GatewayRef { get; init; }

    [MaxLength(500)]
    public string? Note { get; init; }
}
