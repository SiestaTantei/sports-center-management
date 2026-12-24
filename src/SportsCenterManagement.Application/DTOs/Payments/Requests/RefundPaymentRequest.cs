using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Payments.Requests;

public sealed class RefundPaymentRequest
{
    [Required]
    [MinLength(5)]
    [MaxLength(500)]
    public string Reason { get; init; } = default!;

    /// <summary>
    /// Số tiền thực hoàn (0 ≤ Amount ≤ số đã thanh toán). Bỏ trống ⇒ dùng số tiền hệ thống đề xuất
    /// (giá trị phần gói chưa dùng).
    /// </summary>
    [Range(0, 99_999_999)]
    public decimal? Amount { get; init; }
}
