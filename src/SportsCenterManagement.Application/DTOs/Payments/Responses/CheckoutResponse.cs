namespace SportsCenterManagement.Application.DTOs.Payments.Responses;

/// <summary>Kết quả tạo đơn thanh toán online — FE hiển thị QR + đếm ngược, rồi poll trạng thái.</summary>
public sealed class CheckoutResponse
{
    public long PaymentId { get; init; }
    public string PaymentCode { get; init; } = default!;
    public long SubscriptionId { get; init; }
    public string PlanName { get; init; } = default!;
    public decimal Amount { get; init; }
    public string Status { get; init; } = default!;

    /// <summary>NEW | RENEW | UPGRADE.</summary>
    public string? PurchaseType { get; init; }
    /// <summary>Nâng cấp: giá trị còn lại của gói cũ đã trừ vào giá gói mới.</summary>
    public decimal CreditAmount { get; init; }
    /// <summary>Nâng cấp không phải trả thêm ⇒ đã áp dụng ngay, không có QR.</summary>
    public bool NoPaymentRequired { get; init; }

    /// <summary>Ngày dự kiến (được tính lại chính xác lúc thanh toán thành công).</summary>
    public DateOnly ExpectedStartDate { get; init; }
    public DateOnly ExpectedEndDate { get; init; }

    /// <summary>"Mock" (QR mở trang cổng giả lập) | "VietQr" (QR chuyển khoản ngân hàng).</summary>
    public string Gateway { get; init; } = default!;

    /// <summary>Link trang cổng giả lập — chỉ có khi Gateway = "Mock".</summary>
    public string? PayUrl { get; init; }

    /// <summary>Ảnh QR dạng <c>data:image/png;base64,...</c> — gán thẳng vào &lt;img src&gt;.</summary>
    public string QrCodeDataUrl { get; init; } = default!;

    /// <summary>Thông tin chuyển khoản — chỉ có khi Gateway = "VietQr".</summary>
    public BankTransferResponse? BankTransfer { get; init; }

    public DateTimeOffset ExpiresAt { get; init; }

    /// <summary>true nếu trả lại đơn đang chờ đã có (không tạo đơn mới).</summary>
    public bool IsExistingOrder { get; init; }
}

/// <summary>Hiển thị cạnh mã QR để người dùng có thể chuyển khoản thủ công nếu không quét được.</summary>
public sealed class BankTransferResponse
{
    public string BankName { get; init; } = default!;
    public string BankBin { get; init; } = default!;
    public string AccountNo { get; init; } = default!;
    public string AccountName { get; init; } = default!;
    public decimal Amount { get; init; }

    /// <summary>Nội dung chuyển khoản BẮT BUỘC giữ nguyên — dùng để đối chiếu sao kê.</summary>
    public string TransferContent { get; init; } = default!;
}
