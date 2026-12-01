namespace SportsCenterManagement.Application.DTOs.Reports.Responses;

/// <summary>Các ô KPI đầu trang Dashboard của Quản lý.</summary>
public sealed class DashboardSummaryResponse
{
    public DateOnly Today { get; init; }
    public decimal RevenueToday { get; init; }
    public decimal RevenueThisMonth { get; init; }
    public int PaidTransactionsThisMonth { get; init; }
    public int PendingPayments { get; init; }
    public int ActiveSubscriptions { get; init; }

    /// <summary>Gói hết hạn trong 7 ngày tới và CHƯA gia hạn — danh sách cần gọi nhắc.</summary>
    public int ExpiringIn7Days { get; init; }
    public int TotalMembers { get; init; }
    public int NewMembersThisMonth { get; init; }
}
