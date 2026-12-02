using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Reports.Responses;
using SportsCenterManagement.Application.Mappers;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Application.Services.Implementations;

public sealed class ReportService(IReportRepository reportRepo) : IReportService
{
    /// <summary>Giới hạn khoảng ngày để tránh truy vấn quá nặng.</summary>
    private const int MaxRangeDays = 366;

    public async Task<ServiceResult<DashboardSummaryResponse>> GetSummaryAsync(CancellationToken ct = default)
    {
        var today = VietnamClock.Today;
        var row   = await reportRepo.GetDashboardSummaryAsync(today, ct);
        return ServiceResult<DashboardSummaryResponse>.Success(ReportMapper.ToResponse(row, today));
    }

    public async Task<ServiceResult<IReadOnlyList<DailyRevenueResponse>>> GetDailyRevenueAsync(
        DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        if (ValidateRange(from, to) is { } error)
            return ServiceResult<IReadOnlyList<DailyRevenueResponse>>.Failure(ErrorCodes.ValidationError, error);

        var rows = await reportRepo.GetDailyRevenueAsync(from, to, ct);
        return ServiceResult<IReadOnlyList<DailyRevenueResponse>>.Success(rows.Select(ReportMapper.ToResponse).ToList());
    }

    public async Task<ServiceResult<IReadOnlyList<ClassOccupancyResponse>>> GetClassOccupancyAsync(
        DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        if (ValidateRange(from, to) is { } error)
            return ServiceResult<IReadOnlyList<ClassOccupancyResponse>>.Failure(ErrorCodes.ValidationError, error);

        var rows = await reportRepo.GetClassOccupancyAsync(from, to, ct);
        return ServiceResult<IReadOnlyList<ClassOccupancyResponse>>.Success(rows.Select(ReportMapper.ToResponse).ToList());
    }

    public async Task<ServiceResult<IReadOnlyList<MembershipOverviewResponse>>> GetMembershipOverviewAsync(
        CancellationToken ct = default)
    {
        var rows = await reportRepo.GetMembershipOverviewAsync(ct);
        return ServiceResult<IReadOnlyList<MembershipOverviewResponse>>.Success(rows.Select(ReportMapper.ToResponse).ToList());
    }

    public async Task<ServiceResult<IReadOnlyList<MemberGrowthResponse>>> GetMemberGrowthAsync(
        DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        var fromMonth = new DateOnly(from.Year, from.Month, 1);
        var toMonth   = new DateOnly(to.Year, to.Month, 1);
        if (fromMonth > toMonth)
            return ServiceResult<IReadOnlyList<MemberGrowthResponse>>.Failure(ErrorCodes.ValidationError, "from phải trước hoặc bằng to.");
        if (fromMonth.AddMonths(36) < toMonth)
            return ServiceResult<IReadOnlyList<MemberGrowthResponse>>.Failure(ErrorCodes.ValidationError, "Tối đa 36 tháng.");

        var rows = await reportRepo.GetMemberGrowthAsync(fromMonth, toMonth, ct);
        return ServiceResult<IReadOnlyList<MemberGrowthResponse>>.Success(rows.Select(ReportMapper.ToResponse).ToList());
    }

    private static string? ValidateRange(DateOnly from, DateOnly to) =>
        from > to                                  ? "from phải trước hoặc bằng to."
        : to.DayNumber - from.DayNumber > MaxRangeDays ? $"Khoảng ngày tối đa {MaxRangeDays} ngày."
        : null;
}
