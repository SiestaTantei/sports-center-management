using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.SupportRequests;
using SportsCenterManagement.Application.Services.Interfaces;

namespace SportsCenterManagement.API.Controllers;

/// <summary>
/// Quản lý yêu cầu hỗ trợ từ thành viên tại quầy Lễ tân (Pending / In Progress / Resolved).
/// </summary>
[Route("api/v1/support-requests")]
[Authorize(Policy = "RequireStaff")]
public sealed class SupportRequestsController(ISupportRequestService supportService) : BaseApiController
{
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<SupportRequestResponse>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPaged([FromQuery] SupportRequestFilterQuery query, CancellationToken ct)
    {
        var result = await supportService.GetPagedAsync(query, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    [HttpGet("{id:long}", Name = "GetSupportRequestById")]
    [ProducesResponseType(typeof(ApiResponse<SupportRequestResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetById(long id, CancellationToken ct)
    {
        var result = await supportService.GetByIdAsync(id, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<SupportRequestResponse>), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateSupportRequestDto request, CancellationToken ct)
    {
        var result = await supportService.CreateAsync(request, CurrentUserId, ct);
        return result.IsSuccess
            ? CreatedResult("GetSupportRequestById", new { id = result.Data!.Id }, result.Data!)
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    [HttpPut("{id:long}")]
    [ProducesResponseType(typeof(ApiResponse<SupportRequestResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(long id, [FromBody] UpdateSupportRequestDto request, CancellationToken ct)
    {
        var result = await supportService.UpdateAsync(id, request, CurrentUserId, ct);
        return result.IsSuccess
            ? OkResult(result.Data!, "Cập nhật phiếu hỗ trợ thành công.")
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    [HttpPatch("{id:long}/status")]
    [ProducesResponseType(typeof(ApiResponse<SupportRequestResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateStatus(long id, [FromBody] UpdateSupportStatusRequest request, CancellationToken ct)
    {
        var result = await supportService.UpdateStatusAsync(id, request, CurrentUserId, ct);
        return result.IsSuccess
            ? OkResult(result.Data!, "Đã cập nhật trạng thái xử lý yêu cầu hỗ trợ.")
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }
}
