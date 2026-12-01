namespace SportsCenterManagement.Application.DTOs.Payments.Responses;

/// <summary>
/// Dữ liệu cho trang cổng thanh toán giả lập (public, không cần đăng nhập)
/// ⇒ chỉ chứa thông tin tối thiểu, tên khách được che bớt.
/// </summary>
public sealed class GatewayPaymentResponse
{
    public string PaymentCode { get; init; } = default!;
    public string MerchantName { get; init; } = "Nexus Sports Center";
    public string Description { get; init; } = default!;
    public string MaskedCustomerName { get; init; } = default!;
    public decimal Amount { get; init; }
    public string Status { get; init; } = default!;
    public DateTimeOffset ExpiresAt { get; init; }
    public string QrCodeDataUrl { get; init; } = default!;
}
