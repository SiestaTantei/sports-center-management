namespace SportsCenterManagement.Application.DTOs.Reports.Responses;

public sealed class DailyRevenueResponse
{
    public DateOnly ReportDate { get; init; }
    public string PaymentMethod { get; init; } = default!;
    public int TransactionCount { get; init; }
    /// <summary>Tiền thu theo ngày thanh toán (gồm cả giao dịch sau này bị hoàn).</summary>
    public decimal GrossRevenue { get; init; }
    /// <summary>Tiền hoàn trả, ghi theo NGÀY HOÀN TIỀN.</summary>
    public int RefundCount { get; init; }
    public decimal RefundAmount { get; init; }
    /// <summary>Thực thu = GrossRevenue − RefundAmount.</summary>
    public decimal NetRevenue { get; init; }
}
