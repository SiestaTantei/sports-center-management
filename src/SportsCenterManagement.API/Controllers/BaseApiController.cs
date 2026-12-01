using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Application.Common;

namespace SportsCenterManagement.API.Controllers;

/// <summary>
/// Base controller — tái dùng claim parsing và response helper.
/// Mọi controller trong dự án đều kế thừa class này.
/// </summary>
[ApiController]
[Route("api/v1/[controller]")]
[Produces("application/json")]
public abstract class BaseApiController : ControllerBase
{
    /// <summary>UserId của người đang đăng nhập, từ JWT claim "sub".</summary>
    protected long CurrentUserId =>
        long.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("UserId claim missing.");

    /// <summary>RoleCode của người đang đăng nhập, từ JWT claim role.</summary>
    protected string CurrentRoleCode =>
        User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;

    // ── Response helpers ──────────────────────────────────────────────────────

    protected IActionResult OkResult<T>(T data, string? message = null) =>
        Ok(ApiResponse<T>.Ok(data, message));

    protected IActionResult CreatedResult<T>(string routeName, object routeValues, T data) =>
        CreatedAtRoute(routeName, routeValues, ApiResponse<T>.Ok(data));

    protected IActionResult NoContentResult() => NoContent();

    /// <summary>
    /// Chuyển ServiceResult lỗi → HTTP status code tương ứng + ApiResponse envelope.
    /// Convention: code bắt đầu bằng "NOT_FOUND" → 404, "CONFLICT" → 409,
    /// "FORBIDDEN" → 403, còn lại → 400.
    /// </summary>
    protected IActionResult ServiceError(string errorCode, string? message)
    {
        var body = ApiResponse.Fail(errorCode, message ?? errorCode);

        return errorCode switch
        {
            var c when c.Contains("NOT_FOUND")           => NotFound(body),
            var c when c.Contains("INVALID_CREDENTIALS") => Unauthorized(body),
            var c when c.Contains("UNAUTHORIZED")        => Unauthorized(body),
            var c when c.Contains("FORBIDDEN") ||
                       c.Contains("ACCOUNT_LOCKED") ||
                       c.Contains("ACCOUNT_INACTIVE")     => StatusCode(403, body),
            var c when c.Contains("CONFLICT") ||
                       c.Contains("TAKEN") ||
                       c.Contains("ALREADY")             => Conflict(body),
            _                                            => BadRequest(body),
        };
    }
}
