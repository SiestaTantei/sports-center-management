using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Payments.Requests;

/// <summary>
/// Lễ tân / Quản lý thu tiền TẠI QUẦY — 1 bước: tạo (hoặc dùng) đơn → PAID → xuất hoá đơn.
/// Chọn 1 trong 2 cách:
///   (a) Đơn mới:           memberId + planId
///   (b) Đơn đã có sẵn:     subscriptionId (subscription đang PENDING_PAYMENT,
///                          VD hội viên đặt online nhưng ra quầy trả tiền)
/// </summary>
public sealed class CreatePaymentRequest : IValidatableObject
{
    [Range(1, long.MaxValue)]
    public long? SubscriptionId { get; init; }

    [Range(1, long.MaxValue)]
    public long? MemberId { get; init; }

    [Range(1, int.MaxValue)]
    public int? PlanId { get; init; }

    [Required]
    [RegularExpression(@"^(CASH|BANK_TRANSFER|CARD_POS)$",
        ErrorMessage = "paymentMethod tại quầy phải là CASH, BANK_TRANSFER hoặc CARD_POS.")]
    public string PaymentMethod { get; init; } = default!;

    /// <summary>Tiền khách đưa (chỉ dùng cho CASH) — hệ thống tính tiền thối lại.</summary>
    [Range(0, 1_000_000_000)]
    public decimal? AmountReceived { get; init; }

    /// <summary>Mã giao dịch POS / mã chuyển khoản ngân hàng (nếu có).</summary>
    [MaxLength(100)]
    public string? GatewayRef { get; init; }

    [MaxLength(500)]
    public string? Note { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var bySubscription = SubscriptionId.HasValue;
        var byPlan         = MemberId.HasValue || PlanId.HasValue;

        if (bySubscription == byPlan)
            yield return new ValidationResult(
                "Truyền subscriptionId (đơn có sẵn) HOẶC memberId + planId (đơn mới), không truyền cả hai.",
                [nameof(SubscriptionId), nameof(MemberId), nameof(PlanId)]);
        else if (byPlan && (!MemberId.HasValue || !PlanId.HasValue))
            yield return new ValidationResult(
                "Đơn mới cần đủ memberId và planId.", [nameof(MemberId), nameof(PlanId)]);
    }
}
