namespace SportsCenterManagement.Application.DTOs.Payments.Responses;

/// <summary>Kết quả thu tiền tại quầy — đủ dữ liệu để in hoá đơn ngay.</summary>
public sealed class CounterPaymentResponse
{
    public PaymentResponse Payment { get; init; } = default!;
    public InvoiceResponse Invoice { get; init; } = default!;

    /// <summary>Tiền khách đưa (CASH). Null nếu không nhập.</summary>
    public decimal? AmountReceived { get; init; }

    /// <summary>Tiền thối lại = AmountReceived − Amount.</summary>
    public decimal? ChangeAmount { get; init; }
}
