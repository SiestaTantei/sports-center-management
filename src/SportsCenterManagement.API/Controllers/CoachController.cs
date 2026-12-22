using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Bookings.Responses;
using SportsCenterManagement.Application.DTOs.Coach;
using SportsCenterManagement.Application.DTOs.Users.Responses;
using SportsCenterManagement.Application.Services.Interfaces;

namespace SportsCenterManagement.API.Controllers;

/// <summary>Năng lực của Huấn luyện viên: roster buổi học, hồ sơ học viên,
/// kế hoạch tập luyện, kết quả & đánh giá buổi tập, thông báo.</summary>
[Authorize]
[Route("api/v1/coach")]
public sealed class CoachController(
    ICoachService coachService,
    IWorkoutPlanService workoutPlanService,
    IWorkoutScheduleService workoutScheduleService,
    ISessionResultService sessionResultService,
    INotificationService notificationService) : BaseApiController
{
    /// <summary>Danh bạ HLV đang hoạt động để hội viên xem hồ sơ chuyên môn.</summary>
    [HttpGet("directory")]
    [Authorize]
    [ProducesResponseType(typeof(IReadOnlyList<UserResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDirectory(CancellationToken ct)
    {
        var result = await coachService.GetDirectoryAsync(ct);
        return OkResult(result.Data!);
    }

    /// <summary>HLV chỉ xem kế hoạch/đánh giá của học viên thuộc lớp mình phụ trách.</summary>
    private async Task<IActionResult?> ForbidIfNotCoachMemberAsync(long memberId, CancellationToken ct)
    {
        if (CurrentRoleCode != RoleCodes.Coach) return null;
        var access = await coachService.GetMemberProfileForCoachAsync(memberId, CurrentUserId, ct);
        return access.IsSuccess ? null : ServiceError(access.ErrorCode!, access.ErrorMessage);
    }

    // =========================================================================
    // ROSTER & HỒ SỐ HỌC VIÊN (đã có từ trước)
    // =========================================================================

    [HttpGet("sessions/{sessionId:long}/roster")]
    [Authorize(Policy = "RequireStaffOrCoach")]
    [ProducesResponseType(typeof(SessionRosterResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetSessionRoster(long sessionId, CancellationToken ct)
    {
        var result = await coachService.GetSessionRosterAsync(sessionId, CurrentUserId, CurrentRoleCode, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    [HttpGet("members/{memberId:long}/profile")]
    [Authorize(Policy = "RequireCoach")]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetMemberProfile(long memberId, CancellationToken ct)
    {
        var result = await coachService.GetMemberProfileForCoachAsync(memberId, CurrentUserId, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Danh sách học viên HLV phụ trách (để chọn người nhận thông báo). Lọc theo từ khóa tên/SĐT/email.</summary>
    [HttpGet("members")]
    [Authorize(Policy = "RequireCoach")]
    [ProducesResponseType(typeof(IReadOnlyList<UserResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyMembers([FromQuery] string? keyword, CancellationToken ct)
    {
        var result = await coachService.GetMyMembersAsync(CurrentUserId, keyword, ct);
        return OkResult(result.Data!);
    }

    /// <summary>Các lớp HLV đang dạy kèm số học viên mỗi lớp (để chọn gửi theo lớp).</summary>
    [HttpGet("classes")]
    [Authorize(Policy = "RequireCoach")]
    [ProducesResponseType(typeof(IReadOnlyList<CoachClassResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyClasses(CancellationToken ct)
    {
        var result = await coachService.GetMyClassesAsync(CurrentUserId, ct);
        return OkResult(result.Data!);
    }

    /// <summary>Danh sách học viên của một lớp do HLV phụ trách.</summary>
    [HttpGet("classes/{classId:int}/members")]
    [Authorize(Policy = "RequireCoach")]
    [ProducesResponseType(typeof(IReadOnlyList<UserResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetClassMembers(int classId, CancellationToken ct)
    {
        var result = await coachService.GetClassMembersAsync(CurrentUserId, classId, ct);
        return OkResult(result.Data!);
    }

    // =========================================================================
    // KẾ HOẠCH TẬP LUYỆN
    // =========================================================================

    /// <summary>
    /// Tạo kế hoạch tập: không chọn học viên => 1 kế hoạch cho cả lớp;
    /// chọn 1 hay nhiều học viên => mỗi người 1 kế hoạch riêng. Trả về các kế hoạch đã tạo.
    /// </summary>
    [HttpPost("workout-plans")]
    [Authorize(Policy = "RequireCoach")]
    [ProducesResponseType(typeof(IReadOnlyList<WorkoutPlanResponse>), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> CreateWorkoutPlan([FromBody] CreateWorkoutPlanRequest request, CancellationToken ct)
    {
        var result = await workoutPlanService.CreateAsync(request, CurrentUserId, ct);
        return result.IsSuccess
            ? StatusCode(StatusCodes.Status201Created, ApiResponse<IReadOnlyList<WorkoutPlanResponse>>.Ok(result.Data!))
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    [HttpGet("workout-plans")]
    [Authorize(Policy = "RequireCoach")]
    [ProducesResponseType(typeof(IReadOnlyList<WorkoutPlanResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyWorkoutPlans(CancellationToken ct)
    {
        var result = await workoutPlanService.GetMineAsync(CurrentUserId, ct);
        return OkResult(result.Data!);
    }

    [HttpGet("workout-plans/{id:long}", Name = "GetWorkoutPlanById")]
    [Authorize(Policy = "RequireCoach")]
    [ProducesResponseType(typeof(WorkoutPlanResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetWorkoutPlan(long id, CancellationToken ct)
    {
        var result = await workoutPlanService.GetByIdAsync(id, CurrentUserId, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    [HttpPut("workout-plans/{id:long}")]
    [Authorize(Policy = "RequireCoach")]
    [ProducesResponseType(typeof(WorkoutPlanResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateWorkoutPlan(long id, [FromBody] UpdateWorkoutPlanRequest request, CancellationToken ct)
    {
        var result = await workoutPlanService.UpdateAsync(id, request, CurrentUserId, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Xoá hẳn kế hoạch tập của mình. Chỉ cho kế hoạch đã lưu trữ.</summary>
    [HttpDelete("workout-plans/{id:long}")]
    [Authorize(Policy = "RequireCoach")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteWorkoutPlan(long id, CancellationToken ct)
    {
        var result = await workoutPlanService.DeleteAsync(id, CurrentUserId, ct);
        return result.IsSuccess ? NoContentResult() : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    [HttpGet("members/{memberId:long}/workout-plans")]
    [Authorize(Policy = "RequireStaffOrCoach")]
    [ProducesResponseType(typeof(IReadOnlyList<WorkoutPlanResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMemberWorkoutPlans(long memberId, CancellationToken ct)
    {
        if (await ForbidIfNotCoachMemberAsync(memberId, ct) is { } accessError) return accessError;
        var result = await workoutPlanService.GetByMemberAsync(memberId, ct);
        return OkResult(result.Data!);
    }

    /// <summary>Lịch tập (giáo án trải theo ngày) của một học viên — HLV xem khi mở hồ sơ học viên.</summary>
    [HttpGet("members/{memberId:long}/workout-schedule")]
    [Authorize(Policy = "RequireCoach")]
    [ProducesResponseType(typeof(IReadOnlyList<WorkoutScheduleDayResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetMemberWorkoutSchedule(
        long memberId, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct)
    {
        if (await ForbidIfNotCoachMemberAsync(memberId, ct) is { } accessError) return accessError;
        var start = from ?? VietnamClock.Today;
        var end = to ?? start.AddDays(20);
        var result = await workoutScheduleService.GetForMemberAsync(memberId, start, end, ct);
        return OkResult(result.Data!);
    }

    /// <summary>Lịch tập của chính người dùng đang đăng nhập (học viên xem giáo án của mình).</summary>
    [HttpGet("me/workout-schedule")]
    [Authorize]
    [ProducesResponseType(typeof(IReadOnlyList<WorkoutScheduleDayResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyWorkoutSchedule(
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct)
    {
        var start = from ?? VietnamClock.Today;
        var end = to ?? start.AddDays(20);
        var result = await workoutScheduleService.GetForMemberAsync(CurrentUserId, start, end, ct);
        return OkResult(result.Data!);
    }

    // =========================================================================
    // KẾT QUẢ & ĐÁNH GIÁ BUỔI TẬP
    // =========================================================================

    [HttpPost("sessions/{sessionId:long}/results")]
    [Authorize(Policy = "RequireCoach")]
    [ProducesResponseType(typeof(SessionResultResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RecordSessionResult(long sessionId, [FromBody] CreateSessionResultRequest request, CancellationToken ct)
    {
        var result = await sessionResultService.RecordAsync(sessionId, request, CurrentUserId, ct);
        return result.IsSuccess ? OkResult(result.Data!, "Đã ghi nhận kết quả buổi tập.")
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    [HttpGet("sessions/{sessionId:long}/results")]
    [Authorize(Policy = "RequireStaffOrCoach")]
    [ProducesResponseType(typeof(IReadOnlyList<SessionResultResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetSessionResults(long sessionId, CancellationToken ct)
    {
        var result = await sessionResultService.GetBySessionAsync(sessionId, CurrentUserId, ct, CurrentRoleCode);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    [HttpGet("members/{memberId:long}/results")]
    [Authorize(Policy = "RequireStaffOrCoach")]
    [ProducesResponseType(typeof(IReadOnlyList<SessionResultResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMemberResults(long memberId, CancellationToken ct)
    {
        if (await ForbidIfNotCoachMemberAsync(memberId, ct) is { } accessError) return accessError;
        var result = await sessionResultService.GetByMemberAsync(memberId, ct);
        return OkResult(result.Data!);
    }

    // =========================================================================
    // THÔNG BÁO
    // =========================================================================

    [HttpPost("notifications")]
    [Authorize(Policy = "RequireCoach")]
    [ProducesResponseType(typeof(NotificationResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SendNotification([FromBody] CreateNotificationRequest request, CancellationToken ct)
    {
        var result = await notificationService.SendAsync(request, CurrentUserId, ct);
        return result.IsSuccess ? OkResult(result.Data!, "Đã gửi thông báo.")
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    [HttpGet("notifications/sent")]
    [Authorize(Policy = "RequireCoach")]
    [ProducesResponseType(typeof(IReadOnlyList<NotificationResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSentNotifications([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        var result = await notificationService.GetSentAsync(CurrentUserId, page, pageSize, ct);
        return OkResult(result.Data!);
    }

    /// <summary>Gửi thông báo đến TẤT CẢ học viên do HLV phụ trách. Trả về số học viên đã gửi.</summary>
    [HttpPost("notifications/broadcast")]
    [Authorize(Policy = "RequireCoach")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> BroadcastNotification([FromBody] BroadcastNotificationRequest request, CancellationToken ct)
    {
        var result = await notificationService.SendToCoachMembersAsync(request, CurrentUserId, ct);
        return result.IsSuccess
            ? OkResult(result.Data, $"Đã gửi thông báo tới {result.Data} học viên.")
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Gửi thông báo đến một danh sách học viên đã chọn (thuộc lớp HLV phụ trách).</summary>
    [HttpPost("notifications/bulk")]
    [Authorize(Policy = "RequireCoach")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SendBulkNotification([FromBody] BulkNotificationRequest request, CancellationToken ct)
    {
        var result = await notificationService.SendBulkAsync(request, CurrentUserId, ct);
        return result.IsSuccess
            ? OkResult(result.Data, $"Đã gửi thông báo tới {result.Data} học viên.")
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // =========================================================================
    // THÔNG BÁO CỦA BẠN (self — học viên / coach / nhân viên xem của chính mình)
    // =========================================================================

    [HttpGet("me/workout-plans")]
    [Authorize]
    [ProducesResponseType(typeof(IReadOnlyList<WorkoutPlanResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyAssignedWorkoutPlans(CancellationToken ct)
    {
        // Học viên chỉ thấy kế hoạch đang áp dụng / đã hoàn thành; nháp và đã lưu trữ bị ẩn.
        var result = await workoutPlanService.GetVisibleToMemberAsync(CurrentUserId, ct);
        return OkResult(result.Data!);
    }

    [HttpGet("me/results")]
    [Authorize]
    [ProducesResponseType(typeof(IReadOnlyList<SessionResultResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyResults(CancellationToken ct)
    {
        var result = await sessionResultService.GetByMemberAsync(CurrentUserId, ct);
        return OkResult(result.Data!);
    }

    [HttpGet("me/notifications")]
    [Authorize]
    [ProducesResponseType(typeof(IReadOnlyList<NotificationResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyNotifications([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        var result = await notificationService.GetByUserAsync(CurrentUserId, page, pageSize, ct);
        return OkResult(result.Data!);
    }

    [HttpGet("me/notifications/unread-count")]
    [Authorize]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyUnreadCount(CancellationToken ct)
    {
        var result = await notificationService.GetUnreadCountAsync(CurrentUserId, ct);
        return OkResult(result.Data);
    }

    [HttpPut("me/notifications/read-all")]
    [Authorize]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> MarkAllMyNotificationsRead(CancellationToken ct)
    {
        var result = await notificationService.MarkAllReadAsync(CurrentUserId, ct);
        return OkResult(result.Data);
    }

    [HttpPut("me/notifications/{id:long}/read")]
    [Authorize]
    [ProducesResponseType(typeof(NotificationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> MarkMyNotificationRead(long id, CancellationToken ct)
    {
        var result = await notificationService.MarkReadAsync(id, CurrentUserId, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }
}
