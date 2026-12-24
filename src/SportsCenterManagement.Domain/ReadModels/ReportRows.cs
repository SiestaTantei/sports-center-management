namespace SportsCenterManagement.Domain.ReadModels;

// Read model chỉ-đọc cho báo cáo (map thẳng từ SQL view / raw SQL).
// Tên property phải trùng alias cột trong câu SQL của ReportRepository.

public sealed class DailyRevenueRow
{
    public DateOnly ReportDate { get; init; }
    public string PaymentMethod { get; init; } = default!;
    public long TransactionCount { get; init; }
    public decimal GrossRevenue { get; init; }
    public long RefundCount { get; init; }
    public decimal RefundAmount { get; init; }
}

public sealed class ClassOccupancyRow
{
    public long SessionId { get; init; }
    public string ClassCode { get; init; } = default!;
    public string ClassName { get; init; } = default!;
    public string SportName { get; init; } = default!;
    public string CoachName { get; init; } = default!;
    public string RoomName { get; init; } = default!;
    public DateTimeOffset StartTime { get; init; }
    public DateTimeOffset EndTime { get; init; }
    public string SessionStatus { get; init; } = default!;
    public int EnrolledCount { get; init; }
    public int MaxCapacity { get; init; }
    public decimal FillRatePercent { get; init; }
    public int AttendedCount { get; init; }
    public decimal AttendanceRatePercent { get; init; }
}

public sealed class MembershipOverviewRow
{
    public string PlanCode { get; init; } = default!;
    public string PlanName { get; init; } = default!;
    public long ActiveSubscriptions { get; init; }
    public long ExpiredSubscriptions { get; init; }
    public long PendingSubscriptions { get; init; }
    public long QueuedSubscriptions { get; init; }
    public long FrozenSubscriptions { get; init; }
}

public sealed class MemberGrowthRow
{
    public DateOnly Month { get; init; }
    public long NewMembers { get; init; }
    public long TotalMembers { get; init; }
}

public sealed class DashboardSummaryRow
{
    public decimal RevenueToday { get; init; }
    public decimal RevenueThisMonth { get; init; }
    public decimal RefundsToday { get; init; }
    public decimal RefundsThisMonth { get; init; }
    public long PaidTransactionsThisMonth { get; init; }
    public long RefundedTransactionsThisMonth { get; init; }
    public long PendingPayments { get; init; }
    public long ActiveSubscriptions { get; init; }
    public long ExpiringIn7Days { get; init; }
    public long TotalMembers { get; init; }
    public long NewMembersThisMonth { get; init; }
}
