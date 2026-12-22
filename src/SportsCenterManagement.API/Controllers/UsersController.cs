using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Application.DTOs.Users.Queries;
using SportsCenterManagement.Application.DTOs.Users.Requests;
using SportsCenterManagement.Application.DTOs.Users.Responses;
using SportsCenterManagement.Application.Services.Interfaces;

namespace SportsCenterManagement.API.Controllers;

/// <summary>
/// Flow 1 — Quản lý người dùng.
/// </summary>
[Route("api/v1/users")]
public sealed class UsersController(IUserService userService) : BaseApiController
{
    // ─────────────────────────────────────────────────────────────────────────
    // GET /api/v1/users/me  — profile người đang đăng nhập
    // ─────────────────────────────────────────────────────────────────────────
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMe(CancellationToken ct)
    {
        var result = await userService.GetByIdAsync(CurrentUserId, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // PUT /api/v1/users/me  — cập nhật thông tin cá nhân
    // ─────────────────────────────────────────────────────────────────────────
    [HttpPut("me")]
    [Authorize]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateMe([FromBody] UpdateUserRequest request, CancellationToken ct)
    {
        var result = await userService.UpdateAsync(CurrentUserId, request, ct: ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // PUT /api/v1/users/me/member-profile  — cập nhật hồ sơ học viên
    // ─────────────────────────────────────────────────────────────────────────
    [HttpPut("me/member-profile")]
    [Authorize(Policy = "RequireMember")]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateMemberProfile(
        [FromBody] UpdateMemberProfileRequest request, CancellationToken ct)
    {
        var result = await userService.UpdateMemberProfileAsync(CurrentUserId, request, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // POST /api/v1/users/me/change-password
    // ─────────────────────────────────────────────────────────────────────────
    [HttpPost("me/change-password")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request, CancellationToken ct)
    {
        var result = await userService.ChangePasswordAsync(CurrentUserId, request, ct);
        return result.IsSuccess ? NoContentResult() : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // POST /api/v1/users/register  — tự đăng ký (MEMBER)
    // ─────────────────────────────────────────────────────────────────────────
    [HttpPost("register")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> Register([FromBody] RegisterMemberRequest request, CancellationToken ct)
    {
        var result = await userService.RegisterMemberAsync(request, ct);
        if (!result.IsSuccess) return ServiceError(result.ErrorCode!, result.ErrorMessage);

        return CreatedResult("GetUserById", new { id = result.Data!.UserId }, result.Data!);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // GET /api/v1/users  — danh sách (STAFF)
    // ─────────────────────────────────────────────────────────────────────────
    [HttpGet]
    [Authorize(Policy = "RequireStaff")]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPaged([FromQuery] UserFilterQuery query, CancellationToken ct)
    {
        var result = await userService.GetPagedAsync(query, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // GET /api/v1/users/{id}  — chi tiết (STAFF)
    // ─────────────────────────────────────────────────────────────────────────
    [HttpGet("{id:long}", Name = "GetUserById")]
    [Authorize(Policy = "RequireStaff")]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(long id, CancellationToken ct)
    {
        var result = await userService.GetByIdAsync(id, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // POST /api/v1/users  — tạo tài khoản mới (STAFF; lễ tân chỉ tạo MEMBER)
    // ─────────────────────────────────────────────────────────────────────────
    [HttpPost]
    [Authorize(Policy = "RequireStaff")]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateUserRequest request, CancellationToken ct)
    {
        var result = await userService.CreateAsync(request, CurrentUserId, CurrentRoleCode, ct);
        if (!result.IsSuccess) return ServiceError(result.ErrorCode!, result.ErrorMessage);

        return CreatedAtRoute("GetUserById", new { id = result.Data!.UserId }, result.Data);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // POST /api/v1/users/walk-in  — đăng ký nhanh hội viên tại quầy (STAFF)
    // ─────────────────────────────────────────────────────────────────────────
    [HttpPost("walk-in")]
    [Authorize(Policy = "RequireStaff")]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateWalkIn(
        [FromBody] CreateWalkInMemberRequest request, CancellationToken ct)
    {
        var result = await userService.CreateWalkInMemberAsync(request, CurrentUserId, ct);
        if (!result.IsSuccess) return ServiceError(result.ErrorCode!, result.ErrorMessage);

        return CreatedResult("GetUserById", new { id = result.Data!.UserId }, result.Data);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // PUT /api/v1/users/{id}  — cập nhật (STAFF; lễ tân chỉ sửa MEMBER)
    // ─────────────────────────────────────────────────────────────────────────
    [HttpPut("{id:long}")]
    [Authorize(Policy = "RequireStaff")]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(long id, [FromBody] UpdateUserRequest request, CancellationToken ct)
    {
        var result = await userService.UpdateAsync(id, request, CurrentRoleCode, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // PUT /api/v1/users/{id}/member-profile  — cập nhật hồ sơ hội viên hộ tại quầy (STAFF)
    // ─────────────────────────────────────────────────────────────────────────
    [HttpPut("{id:long}/member-profile")]
    [Authorize(Policy = "RequireStaff")]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateMemberProfileByStaff(
        long id, [FromBody] UpdateMemberProfileRequest request, CancellationToken ct)
    {
        var result = await userService.UpdateMemberProfileAsync(id, request, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // DELETE /api/v1/users/{id}  — deactivate (CENTER_MANAGER only)
    // ─────────────────────────────────────────────────────────────────────────
    [HttpDelete("{id:long}")]
    [Authorize(Policy = "RequireCenterManager")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Deactivate(long id, [FromQuery] bool confirmUpcomingSessions = false, CancellationToken ct = default)
    {
        var result = await userService.DeactivateAsync(id, CurrentUserId, confirmUpcomingSessions, ct);
        return result.IsSuccess ? NoContentResult() : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // PATCH /api/v1/users/{id}/status  — kích hoạt lại / vô hiệu hoá / khoá (CENTER_MANAGER)
    // ─────────────────────────────────────────────────────────────────────────
    [HttpPatch("{id:long}/status")]
    [Authorize(Policy = "RequireCenterManager")]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateStatus(long id, [FromBody] UpdateUserStatusRequest request, CancellationToken ct)
    {
        var result = await userService.UpdateStatusAsync(id, request, CurrentUserId, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // PUT /api/v1/users/{id}/coach-profile  — cập nhật hồ sơ HLV (CENTER_MANAGER)
    // ─────────────────────────────────────────────────────────────────────────
    [HttpPut("{id:long}/coach-profile")]
    [Authorize(Policy = "RequireCenterManager")]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateCoachProfile(
        long id, [FromBody] UpdateCoachProfileRequest request, CancellationToken ct)
    {
        var result = await userService.UpdateCoachProfileAsync(id, request, CurrentUserId, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }
}
