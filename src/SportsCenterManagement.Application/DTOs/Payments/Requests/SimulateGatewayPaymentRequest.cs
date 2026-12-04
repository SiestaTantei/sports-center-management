using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Payments.Requests;

/// <summary>Trang cổng giả lập gửi lên khi người dùng bấm "Thanh toán thành công" / "Thất bại".</summary>
public sealed class SimulateGatewayPaymentRequest
{
    [Required]
    [RegularExpression(@"^(SUCCESS|FAILED)$", ErrorMessage = "result phải là SUCCESS hoặc FAILED.")]
    public string Result { get; init; } = default!;
}
