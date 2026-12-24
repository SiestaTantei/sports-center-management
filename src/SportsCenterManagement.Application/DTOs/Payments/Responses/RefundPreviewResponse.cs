namespace SportsCenterManagement.Application.DTOs.Payments.Responses;

/// <summary>Xem trước những gì sẽ thay đổi khi hoàn tiền một giao dịch (chưa ghi DB).</summary>
public sealed class RefundPreviewResponse
{
    public long PaymentId { get; init; }
    public string PaymentCode { get; init; } = default!;
    public decimal Amount { get; init; }

    public long SubscriptionId { get; init; }
    public string PlanName { get; init; } = default!;
    public string SubscriptionStatus { get; init; } = default!;
    /// <summary>Gói còn hiệu lực (ACTIVE / FROZEN / PENDING_PAYMENT) ⇒ sẽ bị huỷ.</summary>
    public bool WillCancelSubscription { get; init; }

    // ── Đề xuất số tiền hoàn theo phần gói chưa dùng ─────────────────────────
    /// <summary>Giá gói lúc mua (đơn nâng cấp: giá đầy đủ của gói mới, trước khi trừ phần quy đổi gói cũ).</summary>
    public decimal PlanPrice { get; init; }
    /// <summary>Tổng số buổi của gói (null = không giới hạn ⇒ tính theo ngày).</summary>
    public int? MaxClasses { get; init; }
    /// <summary>Số buổi chưa dùng (gồm buổi đã đặt sắp bị huỷ).</summary>
    public int? UnusedClasses { get; init; }
    public int DurationDays { get; init; }
    /// <summary>Số ngày còn lại (gói không giới hạn buổi).</summary>
    public int? RemainingDays { get; init; }
    /// <summary>Giá trị phần gói chưa dùng.</summary>
    public decimal UnusedValue { get; init; }
    /// <summary>Đơn nâng cấp: phần giá trị gói cũ đã trừ vào đơn — được trả lại bằng cách khôi phục gói cũ.</summary>
    public decimal RestoredCredit { get; init; }
    /// <summary>Số tiền đề xuất hoàn = giá trị chưa dùng − phần trả lại bằng gói cũ, trong khoảng [0, Amount].</summary>
    public decimal SuggestedRefundAmount { get; init; }

    /// <summary>Khác null ⇒ không được hoàn tiền giao dịch này (kèm lý do).</summary>
    public string? BlockedReason { get; init; }

    /// <summary>Các buổi đã đặt chưa diễn ra của gói sẽ bị huỷ.</summary>
    public IReadOnlyList<BookingItem> CancelledBookings { get; init; } = [];

    /// <summary>Hoàn tiền đơn nâng cấp ⇒ gói cũ được khôi phục.</summary>
    public string? RestoredPlanName { get; init; }
    public string? RestoredStatus { get; init; }
    public int? RestoredRemainingClasses { get; init; }
    public DateOnly? RestoredEndDate { get; init; }

    public sealed class BookingItem
    {
        public long BookingId { get; init; }
        public long SessionId { get; init; }
        public string ClassName { get; init; } = default!;
        public DateTimeOffset StartTime { get; init; }
    }
}
