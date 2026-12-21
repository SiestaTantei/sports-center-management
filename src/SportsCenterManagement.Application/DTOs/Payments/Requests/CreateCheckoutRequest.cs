using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Payments.Requests;

/// <summary>Hội viên tự mua / gia hạn gói và thanh toán online (quét QR).</summary>
public sealed class CreateCheckoutRequest
{
    [Required]
    [Range(1, int.MaxValue)]
    public int PlanId { get; init; }

    /// <summary>
    /// RENEW (mặc định) = mua mới / gia hạn, xếp sau các gói đã có.
    /// UPGRADE = nâng cấp gói đang dùng lên gói giá cao hơn, chỉ trả phần chênh lệch.
    /// </summary>
    [RegularExpression("^(RENEW|UPGRADE)$", ErrorMessage = "mode phải là RENEW hoặc UPGRADE.")]
    public string? Mode { get; init; }
}
