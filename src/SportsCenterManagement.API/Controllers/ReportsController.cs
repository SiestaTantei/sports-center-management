using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SportsCenterManagement.API.Controllers;

/// <summary>
/// Flow 3 — Dashboard báo cáo cho CENTER_MANAGER.
/// TODO: Inject IReportService khi sẵn sàng.
/// </summary>
[Authorize(Policy = "RequireCenterManager")]
public sealed class ReportsController : BaseApiController
{
    // GET /api/v1/reports/daily-revenue          — Doanh thu theo ngày và phương thức thanh toán
    // GET /api/v1/reports/class-occupancy        — Tỷ lệ lấp đầy lớp học
    // GET /api/v1/reports/membership-overview    — Tổng quan gói thành viên
}
