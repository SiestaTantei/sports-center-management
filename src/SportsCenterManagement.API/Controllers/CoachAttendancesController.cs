using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.CoachAttendances;
using SportsCenterManagement.Application.Services.Interfaces;

namespace SportsCenterManagement.API.Controllers;

/// <summary>Điểm danh HLV theo từng buổi dạy (Lễ tân / Quản lý).</summary>
[Route("api/v1/coach-attendances")]
[Authorize(Policy = "RequireStaff")]
public sealed class CoachAttendancesController(ICoachAttendanceService service) : BaseApiController
{
    /// <summary>Các buổi dạy trong ngày (mặc định hôm nay, giờ VN) kèm trạng thái điểm danh HLV; tìm theo tên HLV / lớp.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<CoachAttendanceListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetByDate([FromQuery] CoachAttendanceQuery query, CancellationToken ct)
    {
        var result = await service.GetByDateAsync(query, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Điểm danh HLV có mặt (tự xác định đúng giờ / đi muộn &gt; 5 phút).</summary>
    [HttpPost("{sessionId:long}/present")]
    [ProducesResponseType(typeof(ApiResponse<CoachAttendanceItem>), StatusCodes.Status200OK)]
    public async Task<IActionResult> MarkPresent(long sessionId, [FromBody] MarkCoachAttendanceRequest? request, CancellationToken ct)
    {
        var result = await service.MarkPresentAsync(sessionId, request?.Note, CurrentUserId, ct, request?.ArrivedAt);
        return result.IsSuccess
            ? OkResult(result.Data!, result.Data!.Status == CoachAttendanceStatus.Late
                ? $"Đã điểm danh HLV (đi muộn {result.Data.LateMinutes} phút)."
                : "Đã điểm danh HLV có mặt.")
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Đánh dấu HLV vắng (sau khi buổi dạy đã bắt đầu).</summary>
    [HttpPost("{sessionId:long}/absent")]
    [ProducesResponseType(typeof(ApiResponse<CoachAttendanceItem>), StatusCodes.Status200OK)]
    public async Task<IActionResult> MarkAbsent(long sessionId, [FromBody] MarkCoachAttendanceRequest? request, CancellationToken ct)
    {
        var cancel = request?.CancelSession == true;
        var result = await service.MarkAbsentAsync(sessionId, request?.Note, CurrentUserId, ct, cancel);
        return result.IsSuccess
            ? OkResult(result.Data!, cancel
                ? "Đã đánh dấu HLV vắng, huỷ buổi và hoàn lượt cho hội viên."
                : "Đã đánh dấu HLV vắng.")
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }
}
