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

    // ── Cổng gọi API thật (payOS). Mock / VietQR dùng mặc định bên dưới. ──────────────────

    /// <summary>Tạo checkout có gọi mạng. Mặc định = <see cref="CreateCheckout"/>.</summary>
    Task<GatewayCheckout> CreateCheckoutAsync(GatewayCheckoutRequest request, CancellationToken ct = default) =>
        Task.FromResult(CreateCheckout(request.PaymentCode, request.Amount, request.Description));

    /// <summary>true nếu hỏi được trạng thái đơn từ cổng (<see cref="GetStatusAsync"/>).</summary>
    bool SupportsStatusQuery => false;

    /// <summary>Hỏi cổng trạng thái của link thanh toán (gatewayRef đã lưu). Null nếu không hỏi được.</summary>
    Task<GatewayPaymentStatus?> GetStatusAsync(string gatewayRef, CancellationToken ct = default) =>
        Task.FromResult<GatewayPaymentStatus?>(null);

    /// <summary>Huỷ link thanh toán phía cổng (best-effort, không ném lỗi).</summary>
    Task CancelAsync(string gatewayRef, string reason, CancellationToken ct = default) => Task.CompletedTask;

    /// <summary>Kiểm tra chữ ký webhook (object "data" + signature). Mặc định: không nhận webhook.</summary>
    bool VerifyWebhook(System.Text.Json.JsonElement data, string signature) => false;
}

/// <param name="ExpiresAt">Hạn giữ đơn — cổng thật khoá link sau thời điểm này.</param>
public sealed record GatewayCheckoutRequest(
    long PaymentId, string PaymentCode, decimal Amount, string Description, DateTimeOffset ExpiresAt);

/// <param name="IsPaid">Cổng xác nhận đã nhận đủ tiền.</param>
/// <param name="Status">Trạng thái thô của cổng (VD PENDING / PAID / CANCELLED / EXPIRED).</param>
public sealed record GatewayPaymentStatus(bool IsPaid, string Status, decimal AmountPaid);

/// <param name="PayUrl">Link trang thanh toán (Mock / payOS). Null với VietQR — người dùng quét bằng app ngân hàng.</param>
/// <param name="QrCodeDataUrl">Ảnh QR dạng data:image/png;base64,...</param>
/// <param name="BankTransfer">Thông tin chuyển khoản (chỉ VietQR) để hiển thị cạnh QR.</param>
/// <param name="GatewayRef">Mã tham chiếu phía cổng cần lưu vào payment (payOS: "PAYOS-{orderCode}").</param>
public sealed record GatewayCheckout(
    string? PayUrl, string QrCodeDataUrl, GatewayBankTransfer? BankTransfer = null, string? GatewayRef = null);

public sealed record GatewayBankTransfer(
    string BankBin, string BankName, string AccountNo, string AccountName,
    decimal Amount, string TransferContent);
