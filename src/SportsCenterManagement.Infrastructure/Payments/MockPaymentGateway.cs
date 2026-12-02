using System.Security.Cryptography;
using System.Text;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.Services.Interfaces;

namespace SportsCenterManagement.Infrastructure.Payments;

/// <summary>
/// Cổng thanh toán GIẢ LẬP — mô phỏng luồng VNPay/MoMo:
///   1. Tạo link trang thanh toán + mã QR trỏ tới link đó.
///   2. Người dùng mở link (bấm hoặc quét QR) → bấm "Thanh toán thành công/Thất bại".
///   3. Cổng gửi IPN có chữ ký HMAC-SHA256 về backend.
/// </summary>
public sealed class MockPaymentGateway(PaymentOptions options) : IPaymentGateway
{
    private readonly MockGatewayOptions _mock = options.MockGateway;

    public string Name => PaymentOptions.GatewayMock;

    public bool SupportsSimulation => true;

    public GatewayCheckout CreateCheckout(string paymentCode, decimal amount, string description)
    {
        var payUrl = $"{_mock.PublicBaseUrl.TrimEnd('/')}/mock-gateway/pay.html?code={Uri.EscapeDataString(paymentCode)}";
        return new GatewayCheckout(payUrl, QrImage.ToPngDataUrl(payUrl));
    }

    public string Sign(string paymentCode, string result, string gatewayRef)
    {
        var data = Encoding.UTF8.GetBytes($"{paymentCode}|{result}|{gatewayRef}");
        var key  = Encoding.UTF8.GetBytes(_mock.Secret);
        return Convert.ToHexString(HMACSHA256.HashData(key, data)).ToLowerInvariant();
    }

    public bool VerifySignature(string paymentCode, string result, string gatewayRef, string signature)
    {
        var expected = Encoding.ASCII.GetBytes(Sign(paymentCode, result, gatewayRef));
        var actual   = Encoding.ASCII.GetBytes(signature.ToLowerInvariant());
        // So sánh thời gian hằng — chống dò chữ ký theo thời gian phản hồi.
        return CryptographicOperations.FixedTimeEquals(expected, actual);
    }
}
