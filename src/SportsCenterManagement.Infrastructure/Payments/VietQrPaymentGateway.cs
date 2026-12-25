using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.Services.Interfaces;

namespace SportsCenterManagement.Infrastructure.Payments;

/// <summary>
/// VietQR — QR chuyển khoản ngân hàng THẬT, đã điền sẵn số tiền và nội dung = mã giao dịch.
///
/// Ngân hàng KHÔNG gọi ngược về hệ thống ⇒ không có IPN:
///   - Đơn được giữ ở PENDING (mặc định 24 giờ — Payment:VietQr:PendingTimeoutMinutes).
///   - Lễ tân mở sao kê, thấy khoản tiền có nội dung "PAY202612xxxx" ⇒ xác nhận bằng
///     POST /api/v1/payments/counter { subscriptionId, paymentMethod: "BANK_TRANSFER", gatewayRef: mã GD ngân hàng }.
/// Muốn tự động xác nhận: tích hợp SePay/Casso webhook → gọi cùng luồng ConfirmPaid.
/// </summary>
public sealed class VietQrPaymentGateway : IPaymentGateway
{
    private readonly VietQrOptions _opt;

    public VietQrPaymentGateway(PaymentOptions options)
    {
        _opt = options.VietQr;
    }

    /// <summary>Trả về true nếu VietQR đã được cấu hình đủ.</summary>
    public static bool IsConfigured(VietQrOptions opt) =>
        opt.BankBin.Length == 6 && opt.BankBin.All(char.IsDigit)
        && !string.IsNullOrWhiteSpace(opt.AccountNo) && opt.AccountNo.All(char.IsLetterOrDigit);

    /// <summary>Gọi lúc đăng ký DI ⇒ cấu hình sai thì API dừng ngay khi khởi động, không đợi tới lúc khách thanh toán.</summary>
    public static void EnsureConfigured(VietQrOptions opt)
    {
        if (opt.BankBin.Length != 6 || !opt.BankBin.All(char.IsDigit))
            throw new InvalidOperationException("Payment:VietQr:BankBin phải là mã BIN 6 chữ số (VD Vietcombank 970436).");
        if (string.IsNullOrWhiteSpace(opt.AccountNo) || !opt.AccountNo.All(char.IsLetterOrDigit))
            throw new InvalidOperationException("Payment:VietQr:AccountNo chưa cấu hình hoặc chứa ký tự không hợp lệ.");
    }

    public string Name => PaymentOptions.GatewayVietQr;

    public bool SupportsSimulation => false;

    public GatewayCheckout CreateCheckout(string paymentCode, decimal amount, string description)
    {
        var content = ToTransferContent(paymentCode);
        var payload = VietQrPayload.Build(_opt.BankBin, _opt.AccountNo, amount, content);

        return new GatewayCheckout(
            PayUrl:        null,
            QrCodeDataUrl: QrImage.ToPngDataUrl(payload),
            BankTransfer:  new GatewayBankTransfer(
                _opt.BankBin, _opt.BankName, _opt.AccountNo, _opt.AccountName, amount, content));
    }

    // Không có IPN từ ngân hàng ⇒ không ký / không chấp nhận callback nào.
    public string Sign(string paymentCode, string result, string gatewayRef) =>
        throw new NotSupportedException("VietQR không có callback để ký.");

    public bool VerifySignature(string paymentCode, string result, string gatewayRef, string signature) => false;

    /// <summary>
    /// "PAY-202612-0006" → "PAY2026120006".
    /// Bỏ dấu gạch vì nhiều ngân hàng tự xoá ký tự đặc biệt trong nội dung ⇒ đối chiếu sao kê sẽ lệch.
    /// </summary>
    public static string ToTransferContent(string paymentCode) =>
        new(paymentCode.Where(char.IsLetterOrDigit).ToArray());
}
