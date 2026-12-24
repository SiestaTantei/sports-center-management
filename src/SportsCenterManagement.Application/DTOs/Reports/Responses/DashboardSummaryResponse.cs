namespace SportsCenterManagement.Application.DTOs.Reports.Responses;

/// <summary>Các ô KPI đầu trang Dashboard của Quản lý.</summary>
public sealed class DashboardSummaryResponse
{
    public DateOnly Today { get; init; }
    public decimal RevenueToday { get; init; }
    public decimal RevenueThisMonth { get; init; }
    /// <summary>Tiền hoàn trả trong ngày / tháng (theo ngày hoàn tiền).</summary>
    public decimal RefundsToday { get; init; }
    public decimal RefundsThisMonth { get; init; }
    /// <summary>Thực thu = doanh thu − hoàn tiền.</summary>
    public decimal NetRevenueToday { get; init; }
    public decimal NetRevenueThisMonth { get; init; }
    public int PaidTransactionsThisMonth { get; init; }
    /// <summary>Trong số giao dịch thu tháng này, bao nhiêu giao dịch sau đó đã được hoàn tiền.</summary>
    public int RefundedTransactionsThisMonth { get; init; }
    public int PendingPayments { get; init; }
    public int ActiveSubscriptions { get; init; }

    /// <summary>Gói hết hạn trong 7 ngày tới và CHƯA gia hạn — danh sách cần gọi nhắc.</summary>
    public int ExpiringIn7Days { get; init; }
    public int TotalMembers { get; init; }
    public int NewMembersThisMonth { get; init; }
}
