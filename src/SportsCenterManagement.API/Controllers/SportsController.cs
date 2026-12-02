using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Sports.Queries;
using SportsCenterManagement.Application.DTOs.Sports.Requests;
using SportsCenterManagement.Application.DTOs.Sports.Responses;
using SportsCenterManagement.Application.Services.Interfaces;

namespace SportsCenterManagement.API.Controllers;

/// <summary>
/// Flow 2 — Quản lý danh mục Bộ môn thể thao.
/// </summary>
[Route("api/v1/sports")]
public sealed class SportsController(ISportService sportService) : BaseApiController
{
    /// <summary>Danh sách bộ môn (hỗ trợ lọc theo trạng thái active &amp; từ khóa).</summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<SportResponse>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll([FromQuery] SportFilterQuery query, CancellationToken ct)
    {
        var result = await sportService.GetAllAsync(query, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Chi tiết một bộ môn.</summary>
    [HttpGet("{id:int}", Name = "GetSportById")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<SportResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
    {
        var result = await sportService.GetByIdAsync(id, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Thêm bộ môn mới (CENTER_MANAGER).</summary>
    [HttpPost]
    [Authorize(Policy = "RequireCenterManager")]
    [ProducesResponseType(typeof(ApiResponse<SportResponse>), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateSportRequest request, CancellationToken ct)
    {
        var result = await sportService.CreateAsync(request, CurrentUserId, ct);
        return result.IsSuccess
            ? CreatedResult("GetSportById", new { id = result.Data!.SportId }, result.Data!)
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Cập nhật thông tin bộ môn (CENTER_MANAGER).</summary>
    [HttpPut("{id:int}")]
    [Authorize(Policy = "RequireCenterManager")]
    [ProducesResponseType(typeof(ApiResponse<SportResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateSportRequest request, CancellationToken ct)
    {
        var result = await sportService.UpdateAsync(id, request, CurrentUserId, ct);
        return result.IsSuccess
            ? OkResult(result.Data!, "Cập nhật bộ môn thành công.")
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Ngừng hoạt động / ẩn bộ môn (CENTER_MANAGER).</summary>
    [HttpDelete("{id:int}")]
    [Authorize(Policy = "RequireCenterManager")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Deactivate(int id, CancellationToken ct)
    {
        var result = await sportService.DeactivateAsync(id, CurrentUserId, ct);
        return result.IsSuccess
            ? OkResult(new { sportId = id, isActive = false }, "Đã ngừng hoạt động bộ môn.")
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }
}
