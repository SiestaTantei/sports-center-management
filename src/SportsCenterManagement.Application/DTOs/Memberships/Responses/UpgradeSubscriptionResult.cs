namespace SportsCenterManagement.Application.DTOs.Memberships.Responses;

/// <summary>Kết quả tính toán nâng cấp gói: giá trị còn lại của gói cũ, chênh lệch phải trả thêm.</summary>
public sealed class UpgradeSubscriptionResult
{
    public long SubscriptionId { get; init; }
    public long MemberId { get; init; }
    public string MemberName { get; init; } = default!;

    // Gói cũ
    public int OldPlanId { get; init; }
    public string OldPlanName { get; init; } = default!;
    public int? OldMaxClasses { get; init; }
    public int? OldRemainingClasses { get; init; }
    public int OldUsedClasses { get; init; }
    public decimal OldPrice { get; init; }

    // Tiền được trừ từ gói cũ (công thức: giá gói cũ × buổi còn lại / tổng buổi)
    public decimal CreditAmount { get; init; }

    // Gói mới
    public int NewPlanId { get; init; }
    public string NewPlanName { get; init; } = default!;
    public int? NewMaxClasses { get; init; }
    public decimal NewPrice { get; init; }

    // Phải trả thêm
    public decimal AmountDue { get; init; }

    // Hạn sử dụng mới tính từ ngày nâng cấp
    public DateOnly StartDate { get; init; }
    public DateOnly EndDate { get; init; }
    public string Status { get; init; } = default!;

    /// <summary>Đơn thu phần chênh lệch (null khi không phải trả thêm — gói đã nâng cấp ngay).</summary>
    public long? PaymentId { get; init; }

    /// <summary>Mã QR / link thanh toán phần chênh lệch (chỉ khi hội viên tự nâng cấp và còn phải trả).</summary>
    public SportsCenterManagement.Application.DTOs.Payments.Responses.CheckoutResponse? Checkout { get; init; }
}
