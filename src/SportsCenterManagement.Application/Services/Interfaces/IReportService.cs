using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Reports.Responses;

namespace SportsCenterManagement.Application.Services.Interfaces;

public interface IReportService
{
    Task<ServiceResult<IReadOnlyList<DailyRevenueResponse>>> GetDailyRevenueAsync(DateOnly from, DateOnly to, CancellationToken ct = default);
    Task<ServiceResult<IReadOnlyList<ClassOccupancyResponse>>> GetClassOccupancyAsync(DateOnly from, DateOnly to, CancellationToken ct = default);
}
