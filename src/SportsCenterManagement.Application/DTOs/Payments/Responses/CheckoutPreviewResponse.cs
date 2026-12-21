namespace SportsCenterManagement.Application.DTOs.Payments.Responses;

/// <summary>
/// Báo giá trước khi mua một gói: backend là nguồn DUY NHẤT tính ngày & số tiền,
/// frontend chỉ hiển thị (không tự tính lại ⇒ không lệch với lúc thanh toán thật).
/// </summary>
public sealed class CheckoutPreviewResponse
{
    public int PlanId { get; init; }
    public string PlanName { get; init; } = default!;
    public decimal Price { get; init; }

    /// <summary>Mua thường: gói đầu tiên (NEW) hoặc gia hạn nối tiếp (RENEW).</summary>
    public RenewQuote Renew { get; init; } = default!;

    /// <summary>Nâng cấp thay gói đang dùng (chỉ khi gói mới giá cao hơn).</summary>
    public UpgradeQuote Upgrade { get; init; } = default!;

    public sealed class RenewQuote
    {
        /// <summary>NEW | RENEW.</summary>
        public string PurchaseType { get; init; } = default!;
        public DateOnly StartDate { get; init; }
        public DateOnly EndDate { get; init; }
        public decimal Amount { get; init; }
        /// <summary>Gói đứng ngay trước trong hàng đợi (gói mới bắt đầu sau gói này).</summary>
        public string? AfterPlanName { get; init; }
    }

    public sealed class UpgradeQuote
    {
        public bool Allowed { get; init; }
        /// <summary>Lý do không được nâng cấp (khi Allowed = false).</summary>
        public string? Reason { get; init; }
        public long? CurrentSubscriptionId { get; init; }
        public string? CurrentPlanName { get; init; }
        public int? CurrentRemainingClasses { get; init; }
        public int? CurrentMaxClasses { get; init; }
        public decimal CreditAmount { get; init; }
        public decimal AmountDue { get; init; }
        public DateOnly? StartDate { get; init; }
        public DateOnly? EndDate { get; init; }

        /// <summary>
        /// Các gói đã gia hạn trước (đang chờ tới lượt): vẫn giữ nguyên, chỉ xếp lại ngày nối sau gói nâng cấp.
        /// </summary>
        public IReadOnlyList<QueuedPackageShift> QueuedPackages { get; init; } = [];
    }

    public sealed class QueuedPackageShift
    {
        public long SubscriptionId { get; init; }
        public string PlanName { get; init; } = default!;
        /// <summary>null = không giới hạn buổi.</summary>
        public int? RemainingClasses { get; init; }
        public DateOnly StartDate { get; init; }
        public DateOnly EndDate { get; init; }
        /// <summary>Ngày sau khi nâng cấp (bằng ngày cũ nếu không phải dời).</summary>
        public DateOnly NewStartDate { get; init; }
        public DateOnly NewEndDate { get; init; }
        public bool Shifted => NewStartDate != StartDate;
    }
}
