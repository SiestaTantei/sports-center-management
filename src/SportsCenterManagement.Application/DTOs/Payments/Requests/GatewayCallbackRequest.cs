using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Payments.Requests;

/// <summary>
/// IPN (Instant Payment Notification) — cổng thanh toán gọi về backend báo kết quả.
/// Có chữ ký HMAC để chống giả mạo.
/// </summary>
public sealed class GatewayCallbackRequest
{
    [Required]
    [MaxLength(40)]
    public string PaymentCode { get; init; } = default!;

    [Required]
    [RegularExpression(@"^(SUCCESS|FAILED)$", ErrorMessage = "result phải là SUCCESS hoặc FAILED.")]
    public string Result { get; init; } = default!;

    [Required]
    [MaxLength(100)]
    public string GatewayRef { get; init; } = default!;

    [Required]
    [MaxLength(128)]
    public string Signature { get; init; } = default!;
}
