using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Reports.Responses;
using SportsCenterManagement.Application.Services.Interfaces;

namespace SportsCenterManagement.API.Controllers;

/// <summary>
/// Flow 3 — Dashboard báo cáo cho CENTER_MANAGER.
/// Bỏ trống from/to ⇒ mặc định 30 ngày gần nhất (member-growth: 12 tháng gần nhất).
/// </summary>
[Route("api/v1/reports")]
[Authorize(Policy = "RequireCenterManager")]
public sealed class ReportsController(IReportService reportService) : BaseApiController
{
    // GET /api/v1/reports/summary — các ô KPI đầu dashboard
    [HttpGet("summary")]
    [ProducesResponseType(typeof(DashboardSummaryResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSummary(CancellationToken ct)
    {
        var result = await reportService.GetSummaryAsync(ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // GET /api/v1/reports/daily-revenue?from=2026-11-01&to=2026-11-30 — doanh thu theo ngày & kênh thu
    [HttpGet("daily-revenue")]
    [ProducesResponseType(typeof(IReadOnlyList<DailyRevenueResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDailyRevenue(
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct)
    {
        var (f, t) = DefaultRange(from, to, days: 30);
        var result = await reportService.GetDailyRevenueAsync(f, t, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // GET /api/v1/reports/class-occupancy?from&to — tỷ lệ lấp đầy lớp học
    [HttpGet("class-occupancy")]
    [ProducesResponseType(typeof(IReadOnlyList<ClassOccupancyResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetClassOccupancy(
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct)
    {
        var (f, t) = DefaultRange(from, to, days: 30);
        var result = await reportService.GetClassOccupancyAsync(f, t, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // GET /api/v1/reports/membership-overview — số gói ACTIVE/EXPIRED/PENDING theo từng gói
    [HttpGet("membership-overview")]
    [ProducesResponseType(typeof(IReadOnlyList<MembershipOverviewResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMembershipOverview(CancellationToken ct)
    {
        var result = await reportService.GetMembershipOverviewAsync(ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // GET /api/v1/reports/member-growth?from=2026-01-01&to=2026-12-01 — tăng trưởng hội viên theo tháng
    [HttpGet("member-growth")]
    [ProducesResponseType(typeof(IReadOnlyList<MemberGrowthResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMemberGrowth(
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct)
    {
        var today  = VietnamClock.Today;
        var result = await reportService.GetMemberGrowthAsync(from ?? today.AddMonths(-11), to ?? today, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    private static (DateOnly From, DateOnly To) DefaultRange(DateOnly? from, DateOnly? to, int days)
    {
        var t = to ?? VietnamClock.Today;
        return (from ?? t.AddDays(-(days - 1)), t);
    }
}
