using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Ai;
using SportsCenterManagement.Application.Services.Interfaces;

namespace SportsCenterManagement.API.Controllers;

/// <summary>
/// Flow 5 (gợi ý kế hoạch tập luyện) &amp; Flow 6 (trợ lý AI) — tính năng mở rộng (optional).
/// </summary>
[Authorize]
[Route("api/v1/ai")]
public sealed class AiController(
    IAiWorkoutService aiWorkoutService,
    IAiAssistantService aiAssistantService,
    ICoachService coachService) : BaseApiController
{
    // =========================================================================
    // FLOW 5 — GỢI Ý KẾ HOẠCH TẬP LUYỆN
    // =========================================================================

    /// <summary>HLV/quản lý yêu cầu AI gợi ý kế hoạch tập cho một hội viên (chỉ để xem, chưa lưu).</summary>
    [HttpPost("workout-recommendation")]
    [Authorize(Policy = "RequireStaffOrCoach")]
    [ProducesResponseType(typeof(AiWorkoutRecommendationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> RecommendForMember([FromBody] AiWorkoutRecommendationRequest request, CancellationToken ct)
    {
        if (request.MemberId is null or <= 0)
            return ServiceError(ErrorCodes.ValidationError, "Cần chọn hội viên để gợi ý kế hoạch.");

        // HLV chỉ được gợi ý cho học viên thuộc lớp mình phụ trách.
        if (CurrentRoleCode == RoleCodes.Coach)
        {
            var access = await coachService.GetMemberProfileForCoachAsync(request.MemberId.Value, CurrentUserId, ct);
            if (!access.IsSuccess) return ServiceError(access.ErrorCode!, access.ErrorMessage);
        }

        var result = await aiWorkoutService.RecommendForMemberAsync(request.MemberId.Value, request, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>HLV yêu cầu AI gợi ý giáo án cho CẢ LỚP (kèm thông tin từng học viên để cân nhắc).</summary>
    [HttpPost("class-workout-recommendation")]
    [Authorize(Policy = "RequireStaffOrCoach")]
    [ProducesResponseType(typeof(AiClassRecommendationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> RecommendForClass([FromBody] AiClassRecommendationRequest request, CancellationToken ct)
    {
        if (request.ClassId <= 0)
            return ServiceError(ErrorCodes.ValidationError, "Cần chọn lớp để gợi ý.");

        var result = await aiWorkoutService.RecommendForClassAsync(CurrentUserId, request.ClassId, request, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Hội viên tự xin AI gợi ý kế hoạch tập cho chính mình.</summary>
    [HttpGet("me/workout-recommendation")]
    [Authorize(Policy = "RequireMember")]
    [ProducesResponseType(typeof(AiWorkoutRecommendationResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> RecommendForSelf(
        [FromQuery] int daysPerWeek = 3,
        [FromQuery] string? focus = null,
        [FromQuery] string? goal = null,
        [FromQuery] string? level = null,
        CancellationToken ct = default)
    {
        var request = new AiWorkoutRecommendationRequest
        {
            DaysPerWeek = daysPerWeek,
            Focus = string.IsNullOrWhiteSpace(focus) ? null : focus.Trim().ToUpperInvariant(),
            Goal = string.IsNullOrWhiteSpace(goal) ? null : goal.Trim().ToUpperInvariant(),
            Level = string.IsNullOrWhiteSpace(level) ? null : level.Trim().ToUpperInvariant(),
        };
        var result = await aiWorkoutService.RecommendForSelfAsync(CurrentUserId, request, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // =========================================================================
    // FLOW 6 — TRỢ LÝ AI
    // =========================================================================

    /// <summary>Hỏi trợ lý AI về lịch tập, bài tập, gói tập hoặc dịch vụ của trung tâm.</summary>
    [HttpPost("assistant")]
    [Authorize]
    [ProducesResponseType(typeof(AiAssistantResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> AskAssistant([FromBody] AiAssistantRequest request, CancellationToken ct)
    {
        var result = await aiAssistantService.AskAsync(CurrentUserId, CurrentRoleCode, request, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }
}
