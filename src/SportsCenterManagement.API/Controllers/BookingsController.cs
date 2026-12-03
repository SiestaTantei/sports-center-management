using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Bookings.Queries;
using SportsCenterManagement.Application.DTOs.Bookings.Requests;
using SportsCenterManagement.Application.DTOs.Bookings.Responses;
using SportsCenterManagement.Application.Services.Interfaces;

namespace SportsCenterManagement.API.Controllers;

/// <summary>Flow 2 — Đặt lớp, hủy lớp, lịch cá nhân và điểm danh.</summary>
[Authorize]
public sealed class BookingsController(IBookingService bookingService) : BaseApiController
{
    [HttpPost]
    [Authorize(Policy = "RequireMember")]
    public async Task<IActionResult> CreateBooking(CreateBookingRequest request, CancellationToken ct)
    {
        var result = await bookingService.CreateBookingAsync(request, CurrentUserId, null, ct);
        if (!result.IsSuccess) return ServiceError(result.ErrorCode!, result.ErrorMessage);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<BookingResponse>.Ok(result.Data!, "Đặt lớp thành công."));
    }

    [HttpPost("counter")]
    [Authorize(Policy = "RequireReceptionist")]
    public async Task<IActionResult> CreateCounterBooking(CreateBookingRequest request, CancellationToken ct)
    {
        if (request.MemberId is null or <= 0)
            return ServiceError(ErrorCodes.ValidationError, "MemberId là bắt buộc khi lễ tân đặt hộ.");
        var result = await bookingService.CreateBookingAsync(request, CurrentUserId, request.MemberId, ct);
        if (!result.IsSuccess) return ServiceError(result.ErrorCode!, result.ErrorMessage);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<BookingResponse>.Ok(result.Data!, "Đặt lớp hộ hội viên thành công."));
    }

    [HttpPost("{id:long}/cancel")]
    public async Task<IActionResult> CancelBooking(long id, CancelBookingRequest request, CancellationToken ct)
    {
        var result = await bookingService.CancelBookingAsync(id, request, CurrentUserId, CurrentRoleCode, ct);
        return result.IsSuccess ? OkResult(new { }, "Hủy lớp thành công.") : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    [HttpGet]
    public async Task<IActionResult> GetBookings([FromQuery] BookingFilterQuery query, CancellationToken ct)
    {
        var scopedQuery = CurrentRoleCode switch
        {
            RoleCodes.Member => new BookingFilterQuery
            {
                MemberId = CurrentUserId, SessionId = query.SessionId, Status = query.Status,
                Page = query.Page, PageSize = query.PageSize,
            },
            RoleCodes.Coach => new BookingFilterQuery
            {
                SessionId = query.SessionId, CoachId = CurrentUserId, Status = query.Status,
                Page = query.Page, PageSize = query.PageSize,
            },
            RoleCodes.Receptionist or RoleCodes.CenterManager => query,
            _ => null,
        };
        if (scopedQuery is null)
            return ServiceError(ErrorCodes.Forbidden, "Vai trò hiện tại không được xem danh sách đặt lớp.");

        var result = await bookingService.GetPagedAsync(scopedQuery, ct);
        return result.IsSuccess ? OkResult(result.Data) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    [HttpPut("{id:long}/checkin")]
    [Authorize(Policy = "RequireStaffOrCoach")]
    public async Task<IActionResult> CheckIn(long id, CancellationToken ct)
    {
        var result = await bookingService.CheckInAsync(id, CurrentUserId, CurrentRoleCode, ct);
        return result.IsSuccess ? OkResult(new { }, "Điểm danh thành công.") : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }
}
