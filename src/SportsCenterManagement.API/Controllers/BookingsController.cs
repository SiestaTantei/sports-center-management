using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Bookings.Queries;
using SportsCenterManagement.Application.DTOs.Bookings.Requests;
using SportsCenterManagement.Application.DTOs.Bookings.Responses;
using SportsCenterManagement.Application.Services.Interfaces;

namespace SportsCenterManagement.API.Controllers;

/// <summary>
/// Flow 2 &amp; Receptionist — Đặt lớp học (Member tự đặt hoặc Lễ tân đặt hộ), hủy đặt lớp và điểm danh buổi học.
/// </summary>
[Route("api/v1/bookings")]
[Authorize]
public sealed class BookingsController(IBookingService bookingService) : BaseApiController
{
    /// <summary>Danh sách lượt đặt lớp (Member chỉ xem được của chính mình; Staff/Coach xem được theo bộ lọc).</summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<BookingResponse>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPaged([FromQuery] BookingFilterQuery query, CancellationToken ct)
    {
        var effectiveQuery = CurrentRoleCode == RoleCodes.Member
            ? new BookingFilterQuery
            {
                MemberId  = CurrentUserId,
                SessionId = query.SessionId,
                Status    = query.Status,
                FromDate  = query.FromDate,
                ToDate    = query.ToDate,
                Page      = query.Page,
                PageSize  = query.PageSize,
            }
            : query;

        var result = await bookingService.GetPagedAsync(effectiveQuery, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Đặt lớp học (Member tự đặt hoặc Lễ tân/Quản lý đặt hộ qua request.MemberId).</summary>
    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<BookingResponse>), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateBookingRequest request, CancellationToken ct)
    {
        long? memberOverride = null;
        if (CurrentRoleCode is RoleCodes.Receptionist or RoleCodes.CenterManager)
        {
            if (!request.MemberId.HasValue)
                return ServiceError(ErrorCodes.ValidationError, "Vui lòng chọn hội viên (memberId) khi đặt lớp hộ tại quầy.");
            memberOverride = request.MemberId.Value;
        }
        else if (CurrentRoleCode != RoleCodes.Member)
        {
            return ServiceError(ErrorCodes.Forbidden, "Vai trò hiện tại không được phép đặt lớp.");
        }

        var result = await bookingService.CreateBookingAsync(request, CurrentUserId, memberOverride, ct);
        return result.IsSuccess
            ? StatusCode(StatusCodes.Status201Created, ApiResponse<BookingResponse>.Ok(result.Data!, "Đặt lớp học thành công."))
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Hủy đặt lớp (Member hủy của mình hoặc Lễ tân/Quản lý hủy hộ).</summary>
    [HttpDelete("{id:long}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Cancel(
        long id, [FromQuery] string? reason = null, CancellationToken ct = default)
    {
        return await HandleCancelAsync(id, new CancelBookingRequest { CancelReason = reason }, ct);
    }

    /// <summary>Hủy đặt lớp kèm body lý do (thuận tiện cho Frontend Lễ tân).</summary>
    [HttpPost("{id:long}/cancel")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> CancelWithBody(
        long id, [FromBody] CancelBookingRequest? request, CancellationToken ct)
    {
        return await HandleCancelAsync(id, request ?? new CancelBookingRequest(), ct);
    }

    /// <summary>Điểm danh học viên vào lớp (COACH / RECEPTIONIST / CENTER_MANAGER).</summary>
    [HttpPut("{id:long}/checkin")]
    [Authorize(Policy = "RequireStaffOrCoach")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> CheckIn(long id, CancellationToken ct)
    {
        var result = await bookingService.CheckInAsync(id, CurrentUserId, ct);
        return result.IsSuccess
            ? OkResult(new { bookingId = id, status = BookingStatus.Attended }, "Điểm danh học viên vào lớp thành công.")
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    private async Task<IActionResult> HandleCancelAsync(long id, CancelBookingRequest request, CancellationToken ct)
    {
        if (CurrentRoleCode == RoleCodes.Member)
        {
            var mine = await bookingService.GetPagedAsync(
                new BookingFilterQuery { MemberId = CurrentUserId, Page = 1, PageSize = 100 }, ct);
            if (!mine.IsSuccess || mine.Data!.Items.All(b => b.BookingId != id))
                return ServiceError(ErrorCodes.Forbidden, "Bạn chỉ có thể hủy lượt đặt lớp của chính mình.");
        }
        else if (CurrentRoleCode is not (RoleCodes.Receptionist or RoleCodes.CenterManager))
        {
            return ServiceError(ErrorCodes.Forbidden, "Bạn không có quyền hủy lượt đặt lớp này.");
        }

        var result = await bookingService.CancelBookingAsync(id, request, CurrentUserId, ct);
        return result.IsSuccess
            ? OkResult(new { bookingId = id, status = BookingStatus.Cancelled }, "Đã hủy đặt lớp và cập nhật lại số chỗ trống.")
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }
}
