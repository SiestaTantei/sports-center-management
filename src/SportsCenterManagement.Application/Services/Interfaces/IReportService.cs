using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Reports.Responses;

namespace SportsCenterManagement.Application.Services.Interfaces;

/// <summary>Flow 3 — Dashboard báo cáo cho CENTER_MANAGER. Ngày theo giờ Việt Nam.</summary>
public interface IReportService
{
    Task<ServiceResult<DashboardSummaryResponse>> GetSummaryAsync(CancellationToken ct = default);
    Task<ServiceResult<IReadOnlyList<DailyRevenueResponse>>> GetDailyRevenueAsync(DateOnly from, DateOnly to, CancellationToken ct = default);
    Task<ServiceResult<IReadOnlyList<ClassOccupancyResponse>>> GetClassOccupancyAsync(DateOnly from, DateOnly to, CancellationToken ct = default);
    Task<ServiceResult<IReadOnlyList<MembershipOverviewResponse>>> GetMembershipOverviewAsync(CancellationToken ct = default);
    Task<ServiceResult<IReadOnlyList<MemberGrowthResponse>>> GetMemberGrowthAsync(DateOnly from, DateOnly to, CancellationToken ct = default);
}
