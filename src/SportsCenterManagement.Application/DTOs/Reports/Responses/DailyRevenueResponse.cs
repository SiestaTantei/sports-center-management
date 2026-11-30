namespace SportsCenterManagement.Application.DTOs.Reports.Responses;

public sealed class DailyRevenueResponse
{
    public DateOnly ReportDate { get; init; }
    public string PaymentMethod { get; init; } = default!;
    public int TransactionCount { get; init; }
    public decimal GrossRevenue { get; init; }
}
