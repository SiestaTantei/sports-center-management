using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.AdminUsers;
using SportsCenterManagement.Application.Services.Interfaces;

namespace SportsCenterManagement.API.Controllers;

/// <summary>
/// Quản trị tài khoản nội bộ (ADMIN, CENTER_MANAGER, COACH, RECEPTIONIST).
/// Phân quyền gắn trực tiếp với Role ADMIN ([Authorize(Roles = "ADMIN")]) ⇒ kế thừa đệ quy cho mọi Admin mới được tạo.
/// Hỗ trợ song song cả 2 route /api/v1/admin/users và /api/admin/users.
/// </summary>
[Route("api/v1/admin/users")]
[Authorize(Roles = RoleCodes.Admin)]
public sealed class AdminUsersController(IAdminUserService adminUserService) : BaseApiController
{
    /// <summary>Tạo tài khoản nội bộ mới (Admin / Manager / Coach / Receptionist). Nếu là Coach, lưu kèm CoachProfile trong 1 transaction.</summary>
    [HttpPost]
    [HttpPost("/api/admin/users")]
    [ProducesResponseType(typeof(ApiResponse<InternalUserResponse>), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
        [FromBody] CreateInternalUserRequest request,
        CancellationToken ct)
    {
        var result = await adminUserService.CreateInternalUserAsync(
            request, CurrentUserId, CurrentRoleCode, ct);

        return result.IsSuccess
            ? CreatedResult("GetInternalUserById", new { id = result.Data!.UserId }, result.Data!)
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Danh sách tài khoản nội bộ (hỗ trợ lọc theo Role, Status, Keyword, CreatedBy và hiển thị thông tin Admin khởi tạo).</summary>
    [HttpGet]
    [HttpGet("/api/admin/users")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<InternalUserResponse>>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetPaged(
        [FromQuery] InternalUserFilterQuery query,
        CancellationToken ct)
    {
        var result = await adminUserService.GetInternalUsersPagedAsync(
            query, CurrentRoleCode, ct);

        return result.IsSuccess
            ? OkResult(result.Data!)
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Chi tiết một tài khoản nội bộ kèm lịch sử người tạo và hồ sơ CoachProfile (nếu là HLV).</summary>
    [HttpGet("{id:long}", Name = "GetInternalUserById")]
    [HttpGet("/api/admin/users/{id:long}")]
    [ProducesResponseType(typeof(ApiResponse<InternalUserResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(long id, CancellationToken ct)
    {
        var result = await adminUserService.GetInternalUserByIdAsync(id, CurrentRoleCode, ct);
        return result.IsSuccess
            ? OkResult(result.Data!)
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Khóa (LOCKED), Vô hiệu hóa (INACTIVE) hoặc Mở khóa (ACTIVE) tài khoản nội bộ (chặn Admin tự khóa chính mình).</summary>
    [HttpPatch("{id:long}/status")]
    [HttpPatch("/api/admin/users/{id:long}/status")]
    [ProducesResponseType(typeof(ApiResponse<InternalUserResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> UpdateStatus(
        long id,
        [FromBody] UpdateInternalUserStatusRequest request,
        CancellationToken ct)
    {
        var result = await adminUserService.UpdateInternalUserStatusAsync(
            id, request, CurrentUserId, CurrentRoleCode, ct);

        return result.IsSuccess
            ? OkResult(result.Data!, "Đã cập nhật trạng thái tài khoản nội bộ.")
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }
}
