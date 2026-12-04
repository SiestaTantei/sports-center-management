namespace SportsCenterManagement.Application.Common;

/// <summary>Cấu hình section "Payment" trong appsettings.json.</summary>
public sealed class PaymentOptions
{
    public const string SectionName = "Payment";

    public const string GatewayMock   = "Mock";
    public const string GatewayVietQr = "VietQr";

    /// <summary>
    /// Cổng thanh toán đang dùng:
    ///   "Mock"   — QR mở trang cổng giả lập, bấm nút là PAID (demo, không có tiền thật).
    ///   "VietQr" — QR chuyển khoản ngân hàng THẬT (đã điền sẵn số tiền + nội dung);
    ///              lễ tân đối chiếu sao kê rồi xác nhận qua POST /payments/counter.
    /// </summary>
    public string Gateway { get; init; } = GatewayMock;

    /// <summary>Đơn online PENDING quá số phút này sẽ bị huỷ (áp dụng cho Mock).</summary>
    public int PendingTimeoutMinutes { get; init; } = 15;

    /// <summary>Chu kỳ chạy job dọn đơn quá hạn + hết hạn gói.</summary>
    public int MaintenanceIntervalSeconds { get; init; } = 60;

    public MockGatewayOptions MockGateway { get; init; } = new();

    public VietQrOptions VietQr { get; init; } = new();

    public bool IsVietQr => string.Equals(Gateway, GatewayVietQr, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Thời gian giữ đơn chờ thực tế. VietQR cần lâu hơn vì lễ tân phải đối chiếu sao kê
    /// mới xác nhận — nếu quá ngắn, đơn bị huỷ trước khi kịp xác nhận.
    /// </summary>
    public int EffectivePendingTimeoutMinutes => IsVietQr ? VietQr.PendingTimeoutMinutes : PendingTimeoutMinutes;
}

public sealed class MockGatewayOptions
{
    /// <summary>
    /// Địa chỉ gốc mà trình duyệt/điện thoại dùng để mở trang cổng thanh toán giả lập.
    /// Muốn quét QR bằng điện thoại: đổi thành IP LAN của máy, VD http://192.168.1.10:5158
    /// </summary>
    public string PublicBaseUrl { get; init; } = "http://localhost:5158";

    /// <summary>Khoá HMAC ký callback (IPN) — giống secret key của VNPay/MoMo.</summary>
    public string Secret { get; init; } = "mock-gateway-secret-change-me";
}

/// <summary>
/// Tài khoản nhận tiền cho VietQR. KHÔNG commit số tài khoản thật vào git —
/// đặt bằng dotnet user-secrets (xem docs/03-flow3-payment.md).
/// </summary>
public sealed class VietQrOptions
{
    /// <summary>Mã BIN ngân hàng 6 số (NAPAS). VD Vietcombank 970436, MB 970422, Techcombank 970407.</summary>
    public string BankBin { get; init; } = string.Empty;

    /// <summary>Tên ngân hàng để hiển thị cho người dùng.</summary>
    public string BankName { get; init; } = string.Empty;

    public string AccountNo { get; init; } = string.Empty;

    /// <summary>Tên chủ tài khoản (IN HOA, không dấu) — chỉ để hiển thị.</summary>
    public string AccountName { get; init; } = string.Empty;

    /// <summary>Giữ đơn chờ chuyển khoản bao lâu trước khi tự huỷ (mặc định 24 giờ).</summary>
    public int PendingTimeoutMinutes { get; init; } = 1440;
}
