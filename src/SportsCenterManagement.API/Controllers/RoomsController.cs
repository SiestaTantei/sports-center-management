using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Rooms.Queries;
using SportsCenterManagement.Application.DTOs.Rooms.Requests;
using SportsCenterManagement.Application.DTOs.Rooms.Responses;
using SportsCenterManagement.Application.Services.Interfaces;

namespace SportsCenterManagement.API.Controllers;

/// <summary>
/// Flow 2 — Quản lý danh mục Phòng tập &amp; Khu vực tập luyện.
/// </summary>
[Route("api/v1/rooms")]
public sealed class RoomsController(IRoomService roomService) : BaseApiController
{
    /// <summary>Danh sách phòng tập (lọc theo status ACTIVE/MAINTENANCE/INACTIVE &amp; từ khóa).</summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<RoomResponse>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll([FromQuery] RoomFilterQuery query, CancellationToken ct)
    {
        var result = await roomService.GetAllAsync(query, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Chi tiết phòng tập.</summary>
    [HttpGet("{id:int}", Name = "GetRoomById")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<RoomResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
    {
        var result = await roomService.GetByIdAsync(id, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Tạo phòng tập mới (CENTER_MANAGER).</summary>
    [HttpPost]
    [Authorize(Policy = "RequireCenterManager")]
    [ProducesResponseType(typeof(ApiResponse<RoomResponse>), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateRoomRequest request, CancellationToken ct)
    {
        var result = await roomService.CreateAsync(request, CurrentUserId, ct);
        return result.IsSuccess
            ? CreatedResult("GetRoomById", new { id = result.Data!.RoomId }, result.Data!)
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Cập nhật thông tin phòng tập (CENTER_MANAGER).</summary>
    [HttpPut("{id:int}")]
    [Authorize(Policy = "RequireCenterManager")]
    [ProducesResponseType(typeof(ApiResponse<RoomResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateRoomRequest request, CancellationToken ct)
    {
        var result = await roomService.UpdateAsync(id, request, CurrentUserId, ct);
        return result.IsSuccess
            ? OkResult(result.Data!, "Cập nhật phòng tập thành công.")
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Đổi nhanh trạng thái phòng tập ACTIVE / MAINTENANCE / INACTIVE (CENTER_MANAGER).</summary>
    [HttpPatch("{id:int}/status")]
    [Authorize(Policy = "RequireCenterManager")]
    [ProducesResponseType(typeof(ApiResponse<RoomResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdateRoomStatusRequest request, CancellationToken ct)
    {
        var result = await roomService.UpdateStatusAsync(id, request, CurrentUserId, ct);
        return result.IsSuccess
            ? OkResult(result.Data!, "Đã cập nhật trạng thái phòng tập.")
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }
}
