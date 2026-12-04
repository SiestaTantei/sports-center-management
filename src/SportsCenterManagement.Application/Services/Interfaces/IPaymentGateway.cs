namespace SportsCenterManagement.Application.Services.Interfaces;

/// <summary>
/// Cổng thanh toán online. Có 2 implementation (chọn bằng cấu hình Payment:Gateway):
///   MockPaymentGateway   — QR mở trang cổng giả lập.
///   VietQrPaymentGateway — QR chuyển khoản ngân hàng thật (chuẩn NAPAS VietQR).
/// PaymentService không phụ thuộc cổng cụ thể nào.
/// </summary>
public interface IPaymentGateway
{
    /// <summary>"Mock" | "VietQr".</summary>
    string Name { get; }

    /// <summary>true nếu cho phép trang cổng giả lập tự bấm "đã thanh toán" (chỉ Mock).</summary>
    bool SupportsSimulation { get; }

    /// <summary>Tạo QR (data URL PNG) + thông tin thanh toán cho 1 payment.</summary>
    GatewayCheckout CreateCheckout(string paymentCode, decimal amount, string description);

    /// <summary>Ký dữ liệu callback — cổng thật tự ký, bản giả lập dùng hàm này để "đóng vai" cổng.</summary>
    string Sign(string paymentCode, string result, string gatewayRef);

    /// <summary>Kiểm tra chữ ký callback có hợp lệ (chống giả mạo IPN).</summary>
    bool VerifySignature(string paymentCode, string result, string gatewayRef, string signature);
}

/// <param name="PayUrl">Link trang thanh toán (Mock). Null với VietQR — người dùng quét bằng app ngân hàng.</param>
/// <param name="QrCodeDataUrl">Ảnh QR dạng data:image/png;base64,...</param>
/// <param name="BankTransfer">Thông tin chuyển khoản (chỉ VietQR) để hiển thị cạnh QR.</param>
public sealed record GatewayCheckout(string? PayUrl, string QrCodeDataUrl, GatewayBankTransfer? BankTransfer = null);

public sealed record GatewayBankTransfer(
    string BankBin, string BankName, string AccountNo, string AccountName,
    decimal Amount, string TransferContent);
