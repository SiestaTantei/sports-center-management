using SportsCenterManagement.Application.DTOs.Reports.Responses;
using SportsCenterManagement.Domain.ReadModels;

namespace SportsCenterManagement.Application.Mappers;

public static class ReportMapper
{
    public static DashboardSummaryResponse ToResponse(DashboardSummaryRow r, DateOnly today) => new()
    {
        Today                     = today,
        RevenueToday              = r.RevenueToday,
        RevenueThisMonth          = r.RevenueThisMonth,
        RefundsToday              = r.RefundsToday,
        RefundsThisMonth          = r.RefundsThisMonth,
        NetRevenueToday           = r.RevenueToday - r.RefundsToday,
        NetRevenueThisMonth       = r.RevenueThisMonth - r.RefundsThisMonth,
        PaidTransactionsThisMonth = (int)r.PaidTransactionsThisMonth,
        RefundedTransactionsThisMonth = (int)r.RefundedTransactionsThisMonth,
        PendingPayments           = (int)r.PendingPayments,
        ActiveSubscriptions       = (int)r.ActiveSubscriptions,
        ExpiringIn7Days           = (int)r.ExpiringIn7Days,
        TotalMembers              = (int)r.TotalMembers,
        NewMembersThisMonth       = (int)r.NewMembersThisMonth,
    };

    public static DailyRevenueResponse ToResponse(DailyRevenueRow r) => new()
    {
        ReportDate       = r.ReportDate,
        PaymentMethod    = r.PaymentMethod,
        TransactionCount = (int)r.TransactionCount,
        GrossRevenue     = r.GrossRevenue,
        RefundCount      = (int)r.RefundCount,
        RefundAmount     = r.RefundAmount,
        NetRevenue       = r.GrossRevenue - r.RefundAmount,
    };

    public static ClassOccupancyResponse ToResponse(ClassOccupancyRow r) => new()
    {
        SessionId       = r.SessionId,
        ClassCode       = r.ClassCode,
        ClassName       = r.ClassName,
        SportName       = r.SportName,
        CoachName       = r.CoachName,
        RoomName        = r.RoomName,
        StartTime       = r.StartTime,
        EndTime         = r.EndTime,
        SessionStatus   = r.SessionStatus,
        EnrolledCount   = r.EnrolledCount,
        MaxCapacity     = r.MaxCapacity,
        FillRatePercent = r.FillRatePercent,
        AttendedCount   = r.AttendedCount,
        AttendanceRatePercent = r.AttendanceRatePercent,
    };

    public static MembershipOverviewResponse ToResponse(MembershipOverviewRow r) => new()
    {
        PlanCode             = r.PlanCode,
        PlanName             = r.PlanName,
        ActiveSubscriptions  = (int)r.ActiveSubscriptions,
        ExpiredSubscriptions = (int)r.ExpiredSubscriptions,
        PendingSubscriptions = (int)r.PendingSubscriptions,
        QueuedSubscriptions  = (int)r.QueuedSubscriptions,
        FrozenSubscriptions  = (int)r.FrozenSubscriptions,
    };

    public static MemberGrowthResponse ToResponse(MemberGrowthRow r) => new()
    {
        Month        = r.Month,
        NewMembers   = (int)r.NewMembers,
        TotalMembers = (int)r.TotalMembers,
    };
}
