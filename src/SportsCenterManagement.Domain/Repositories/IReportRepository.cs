using SportsCenterManagement.Domain.ReadModels;

namespace SportsCenterManagement.Domain.Repositories;

/// <summary>
/// Truy vấn báo cáo chỉ-đọc (dựa trên 3 SQL view trong schema.sql + vài truy vấn tổng hợp).
/// Không kế thừa IBaseRepository vì không có aggregate để CRUD.
/// Ngày tháng tính theo giờ Việt Nam (Asia/Ho_Chi_Minh).
/// </summary>
public interface IReportRepository
{
    Task<DashboardSummaryRow> GetDashboardSummaryAsync(DateOnly today, CancellationToken ct = default);
    Task<IReadOnlyList<DailyRevenueRow>> GetDailyRevenueAsync(DateOnly from, DateOnly to, CancellationToken ct = default);
    Task<IReadOnlyList<ClassOccupancyRow>> GetClassOccupancyAsync(DateOnly from, DateOnly to, CancellationToken ct = default);
    Task<IReadOnlyList<MembershipOverviewRow>> GetMembershipOverviewAsync(CancellationToken ct = default);
    Task<IReadOnlyList<MemberGrowthRow>> GetMemberGrowthAsync(DateOnly fromMonth, DateOnly toMonth, CancellationToken ct = default);
}
