using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Payments.Requests;

/// <summary>Hội viên tự mua / gia hạn gói và thanh toán online (quét QR).</summary>
public sealed class CreateCheckoutRequest
{
    [Required]
    [Range(1, int.MaxValue)]
    public int PlanId { get; init; }
}
