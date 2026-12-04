using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Auth.Requests;
using SportsCenterManagement.Application.DTOs.Auth.Responses;
using SportsCenterManagement.Application.Services.Interfaces;
namespace SportsCenterManagement.API.Controllers;

/// <summary>
/// Auth module — module mẫu hoàn chỉnh minh hoạ luồng Controller → Service → Repository.
/// Route: POST /api/v1/auth/register | POST /api/v1/auth/login | POST /api/v1/auth/refresh | POST /api/v1/auth/logout
/// </summary>
[Route("api/v1/auth")]
public sealed class AuthController(IAuthService authService) : BaseApiController
{
    // ─────────────────────────────────────────────────────────────────────────
    // POST /api/v1/auth/register
    // ─────────────────────────────────────────────────────────────────────────
    /// <summary>Đăng ký tài khoản thành viên mới bằng email + mật khẩu.</summary>
    [HttpPost("register")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request, CancellationToken ct)
    {
        var result = await authService.RegisterAsync(request, ct);
        return result.IsSuccess
            ? StatusCode(StatusCodes.Status201Created, ApiResponse<AuthResponse>.Ok(result.Data!))
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // POST /api/v1/auth/login
    // ─────────────────────────────────────────────────────────────────────────
    /// <summary>Đăng nhập bằng email + mật khẩu.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        var result = await authService.LoginAsync(request, ct);
        return result.IsSuccess
            ? OkResult(result.Data!)
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // POST /api/v1/auth/refresh
    // ─────────────────────────────────────────────────────────────────────────
    /// <summary>Cấp lại access token bằng refresh token hợp lệ.</summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Refresh([FromBody] RefreshTokenRequest request, CancellationToken ct)
    {
        var result = await authService.RefreshAsync(request, ct);
        return result.IsSuccess
            ? OkResult(result.Data!)
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // POST /api/v1/auth/google
    // ─────────────────────────────────────────────────────────────────────────
    /// <summary>Đăng nhập / đăng ký bằng Google ID token từ Google Sign-In SDK.</summary>
    [HttpPost("google")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GoogleLogin([FromBody] GoogleLoginRequest request, CancellationToken ct)
    {
        var result = await authService.LoginWithGoogleAsync(request, ct);
        return result.IsSuccess
            ? OkResult(result.Data!)
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // POST /api/v1/auth/logout
    // ─────────────────────────────────────────────────────────────────────────
    /// <summary>Đăng xuất — revoke refresh token hiện tại.</summary>
    [HttpPost("logout")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout([FromBody] RefreshTokenRequest request, CancellationToken ct)
    {
        await authService.LogoutAsync(CurrentUserId, request.RefreshToken, ct);
        return NoContentResult();
    }
}
