using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Classes.Queries;
using SportsCenterManagement.Application.DTOs.Classes.Requests;
using SportsCenterManagement.Application.DTOs.Classes.Responses;
using SportsCenterManagement.Application.Services.Interfaces;

namespace SportsCenterManagement.API.Controllers;

/// <summary>
/// Flow 2 — Quản lý Lớp học mẫu (Class Templates) và Lịch buổi học (Class Sessions).
/// Hỗ trợ song song cả route /api/v1/classes/sessions và /api/v1/class-sessions.
/// </summary>
[Route("api/v1/classes")]
public sealed class ClassesController(IClassService classService) : BaseApiController
{
    // =========================================================================
    // CLASS TEMPLATES (LỚP HỌC MẪU)
    // =========================================================================

    /// <summary>Danh sách lớp học mẫu (phân trang, lọc theo bộ môn, HLV, trình độ, trạng thái).</summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<ClassResponse>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetClasses([FromQuery] ClassFilterQuery query, CancellationToken ct)
    {
        var result = await classService.GetClassesPagedAsync(query, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Danh sách rút gọn toàn bộ lớp mẫu đang ACTIVE (phục vụ dropdown xếp lịch).</summary>
    [HttpGet("active")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<ClassResponse>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetActiveClasses(CancellationToken ct)
    {
        var result = await classService.GetAllActiveClassesAsync(ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Chi tiết một lớp học mẫu.</summary>
    [HttpGet("{id:int}", Name = "GetClassById")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<ClassResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetClassById(int id, CancellationToken ct)
    {
        var result = await classService.GetClassByIdAsync(id, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Tạo lớp học mẫu mới và gán HLV / phòng mặc định (CENTER_MANAGER).</summary>
    [HttpPost]
    [Authorize(Policy = "RequireCenterManager")]
    [ProducesResponseType(typeof(ApiResponse<ClassResponse>), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateClass([FromBody] CreateClassRequest request, CancellationToken ct)
    {
        var result = await classService.CreateClassAsync(request, CurrentUserId, ct);
        return result.IsSuccess
            ? CreatedResult("GetClassById", new { id = result.Data!.ClassId }, result.Data!)
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Cập nhật lớp học mẫu / phân công lại HLV mặc định (CENTER_MANAGER).</summary>
    [HttpPut("{id:int}")]
    [Authorize(Policy = "RequireCenterManager")]
    [ProducesResponseType(typeof(ApiResponse<ClassResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateClass(int id, [FromBody] UpdateClassRequest request, CancellationToken ct)
    {
        var result = await classService.UpdateClassAsync(id, request, CurrentUserId, ct);
        return result.IsSuccess
            ? OkResult(result.Data!, "Cập nhật lớp học mẫu thành công.")
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Xem trước: đổi phòng mặc định của lớp thì những buổi sắp tới nào chuyển được (CENTER_MANAGER).</summary>
    [HttpGet("{id:int}/room-move-preview")]
    [Authorize(Policy = "RequireCenterManager")]
    [ProducesResponseType(typeof(ApiResponse<RoomMoveResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> PreviewRoomMove(
        int id, [FromQuery] int roomId, [FromQuery] DateOnly? fromDate, CancellationToken ct)
    {
        var result = await classService.PreviewRoomMoveAsync(id, roomId, fromDate, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Ngừng hoạt động lớp học mẫu (CENTER_MANAGER).</summary>
    [HttpDelete("{id:int}")]
    [Authorize(Policy = "RequireCenterManager")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> DeactivateClass(int id, [FromQuery] bool cancelUpcomingSessions, CancellationToken ct)
    {
        var result = await classService.DeactivateClassAsync(id, CurrentUserId, ct, cancelUpcomingSessions);
        return result.IsSuccess
            ? OkResult(new { classId = id, status = ClassStatus.Inactive }, "Đã ngừng hoạt động lớp học mẫu.")
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>
    /// Xoá hẳn lớp học mẫu (CENTER_MANAGER) — chỉ khi lớp đang tạm dừng và chưa có buổi học nào.
    /// </summary>
    [HttpDelete("{id:int}/permanent")]
    [Authorize(Policy = "RequireCenterManager")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteClassPermanently(int id, CancellationToken ct)
    {
        var result = await classService.DeleteClassPermanentlyAsync(id, CurrentUserId, ct);
        return result.IsSuccess
            ? OkResult(new { classId = id }, "Đã xoá hẳn lớp học mẫu.")
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // =========================================================================
    // CLASS SESSIONS (XẾP LỊCH & LỊCH HỌC)
    // =========================================================================

    /// <summary>Danh sách buổi học (phân trang, lọc theo ngày, bộ môn, phòng, HLV, trạng thái).</summary>
    [HttpGet("sessions")]
    [HttpGet("/api/v1/class-sessions")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<ClassSessionResponse>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSessions([FromQuery] SessionFilterQuery query, CancellationToken ct)
    {
        var result = await classService.GetSessionsAsync(query, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Lịch dạy cá nhân của Huấn luyện viên đang đăng nhập (COACH).</summary>
    [HttpGet("my-schedule")]
    [HttpGet("/api/v1/class-sessions/my-schedule")]
    [Authorize(Policy = "RequireCoach")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<ClassSessionResponse>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyCoachSchedule([FromQuery] SessionFilterQuery query, CancellationToken ct)
    {
        var coachQuery = new SessionFilterQuery
        {
            ClassId  = query.ClassId,
            SportId  = query.SportId,
            RoomId   = query.RoomId,
            CoachId  = CurrentUserId,
            Status   = query.Status,
            From     = query.From,
            To       = query.To,
            FromDate = query.FromDate,
            ToDate   = query.ToDate,
            Page     = query.Page,
            PageSize = query.PageSize,
        };

        var result = await classService.GetSessionsAsync(coachQuery, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Chi tiết buổi học cụ thể.</summary>
    [HttpGet("sessions/{id:long}", Name = "GetSessionById")]
    [HttpGet("/api/v1/class-sessions/{id:long}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<ClassSessionResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetSessionById(long id, CancellationToken ct)
    {
        var result = await classService.GetSessionByIdAsync(id, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Lên lịch buổi học mới (CENTER_MANAGER / RECEPTIONIST).</summary>
    [HttpPost("sessions")]
    [HttpPost("/api/v1/class-sessions")]
    [Authorize(Policy = "RequireStaff")]
    [ProducesResponseType(typeof(ApiResponse<ClassSessionResponse>), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateSession([FromBody] CreateSessionRequest request, CancellationToken ct)
    {
        var result = await classService.CreateSessionAsync(request, CurrentUserId, ct);
        return result.IsSuccess
            ? CreatedResult("GetSessionById", new { id = result.Data!.SessionId }, result.Data!)
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>
    /// Xếp lịch lặp lại theo tuần cho một lớp (CENTER_MANAGER).
    /// dryRun = true ⇒ chỉ xem trước buổi nào hợp lệ / bị trùng, không ghi DB.
    /// Buổi bị trùng phòng/HLV hoặc đã qua sẽ được bỏ qua, không chặn cả đợt.
    /// </summary>
    [HttpPost("sessions/bulk")]
    [HttpPost("/api/v1/class-sessions/bulk")]
    [Authorize(Policy = "RequireCenterManager")]
    [ProducesResponseType(typeof(ApiResponse<BulkCreateSessionsResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkCreateSessions([FromBody] BulkCreateSessionsRequest request, CancellationToken ct)
    {
        var result = await classService.BulkCreateSessionsAsync(request, CurrentUserId, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Cập nhật buổi học (CENTER_MANAGER).</summary>
    [HttpPut("sessions/{id:long}")]
    [HttpPut("/api/v1/class-sessions/{id:long}")]
    [Authorize(Policy = "RequireCenterManager")]
    [ProducesResponseType(typeof(ApiResponse<ClassSessionResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateSession(long id, [FromBody] UpdateSessionRequest request, CancellationToken ct)
    {
        var result = await classService.UpdateSessionAsync(id, request, CurrentUserId, ct);
        return result.IsSuccess
            ? OkResult(result.Data!, "Cập nhật lịch buổi học thành công.")
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Hủy buổi học và hoàn lượt cho học viên đã đặt (CENTER_MANAGER).</summary>
    [HttpDelete("sessions/{id:long}")]
    [HttpDelete("/api/v1/class-sessions/{id:long}")]
    [Authorize(Policy = "RequireCenterManager")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> CancelSession(
        long id,
        [FromQuery] string? reason = null,
        CancellationToken ct = default)
    {
        var result = await classService.CancelSessionAsync(id, CurrentUserId, reason, ct);
        return result.IsSuccess
            ? OkResult(new { sessionId = id, status = SessionStatus.Cancelled }, "Đã hủy buổi học và hoàn lượt đăng ký liên quan.")
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Hủy buổi học kèm body lý do (CENTER_MANAGER).</summary>
    [HttpPost("sessions/{id:long}/cancel")]
    [HttpPost("/api/v1/class-sessions/{id:long}/cancel")]
    [Authorize(Policy = "RequireCenterManager")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> CancelSessionWithBody(
        long id,
        [FromBody] CancelSessionRequest? request,
        CancellationToken ct)
    {
        var result = await classService.CancelSessionAsync(id, CurrentUserId, request?.Reason, ct);
        return result.IsSuccess
            ? OkResult(new { sessionId = id, status = SessionStatus.Cancelled }, "Đã hủy buổi học và hoàn lượt đăng ký liên quan.")
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }
}
