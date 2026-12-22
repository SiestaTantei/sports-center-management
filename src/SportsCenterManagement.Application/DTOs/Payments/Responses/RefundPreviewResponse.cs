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
