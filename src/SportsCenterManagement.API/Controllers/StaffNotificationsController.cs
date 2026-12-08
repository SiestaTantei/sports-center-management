using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Application.DTOs.Coach;
using SportsCenterManagement.Application.Services.Interfaces;

namespace SportsCenterManagement.API.Controllers;

/// <summary>
/// Lễ tân & quản lý gửi thông báo: lễ tân gửi cho học viên + HLV,
/// quản lý gửi được cho tất cả mọi người (học viên, HLV, nhân viên).
/// </summary>
[Authorize(Policy = "RequireStaff")]
[Route("api/v1/staff-notifications")]
public sealed class StaffNotificationsController(INotificationService notificationService) : BaseApiController
{
    /// <summary>Tìm người nhận theo nhóm: MEMBERS | COACHES | STAFF | EVERYONE.</summary>
    [HttpGet("recipients")]
    [ProducesResponseType(typeof(IReadOnlyList<NotificationRecipientResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRecipients(
        [FromQuery] string audience = "MEMBERS",
        [FromQuery] string? keyword = null,
        CancellationToken ct = default)
    {
        var result = await notificationService.GetRecipientsAsync(audience, keyword, CurrentRoleCode, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    [HttpPost("send")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> Send([FromBody] StaffSendNotificationRequest request, CancellationToken ct)
    {
        var result = await notificationService.SendToRecipientsAsync(request, CurrentUserId, CurrentRoleCode, ct);
        return result.IsSuccess ? OkResult(result.Data) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    [HttpGet("sent")]
    [ProducesResponseType(typeof(IReadOnlyList<NotificationResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSent(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default)
    {
        var result = await notificationService.GetSentAsync(CurrentUserId, page, pageSize, ct);
        return OkResult(result.Data!);
    }
}
