using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Checkins;
using SportsCenterManagement.Application.Services.Interfaces;

namespace SportsCenterManagement.API.Controllers;

/// <summary>
/// Check-in thẻ hội viên ra/vào cổng trung tâm tại quầy Lễ tân (tra cứu hiệu lực gói tập; không điểm danh lớp học).
/// </summary>
[Route("api/v1/checkins")]
[Authorize(Policy = "RequireStaff")]
public sealed class CheckinsController(ICheckinService checkinService) : BaseApiController
{
    /// <summary>Tra cứu nhanh hội viên theo mã thẻ (memberCode), SĐT hoặc email trước khi check-in.</summary>
    [HttpGet("lookup")]
    [ProducesResponseType(typeof(ApiResponse<CheckinLookupResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Lookup([FromQuery] string identifier, CancellationToken ct)
    {
        var result = await checkinService.LookupMemberAsync(identifier, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Thực hiện check-in cho hội viên (tự động chặn gói hết hạn/đóng băng, cảnh báo sắp hết hạn).</summary>
    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<CheckinResponse>), StatusCodes.Status201Created)]
    public async Task<IActionResult> Checkin([FromBody] CreateCheckinRequest request, CancellationToken ct)
    {
        var result = await checkinService.CreateCheckinAsync(request, CurrentUserId, ct);
        return result.IsSuccess
            ? StatusCode(StatusCodes.Status201Created, ApiResponse<CheckinResponse>.Ok(
                result.Data!, result.Data!.WarningMessage ?? "Check-in hội viên vào cổng thành công."))
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Ghi nhận giờ ra về (check-out) cho lượt check-in.</summary>
    [HttpPost("{id:long}/checkout")]
    [ProducesResponseType(typeof(ApiResponse<CheckinResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Checkout(long id, CancellationToken ct)
    {
        var result = await checkinService.CheckoutAsync(id, CurrentUserId, ct);
        return result.IsSuccess
            ? OkResult(result.Data!, "Đã ghi nhận giờ ra về.")
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Danh sách thành viên đã check-in trong ngày (mặc định hôm nay theo giờ VN).</summary>
    [HttpGet("today")]
    [ProducesResponseType(typeof(ApiResponse<TodayCheckinListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetToday([FromQuery] CheckinFilterQuery query, CancellationToken ct)
    {
        var result = await checkinService.GetCheckinsByDateAsync(query, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }
}
