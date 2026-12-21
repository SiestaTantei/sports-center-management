using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Bookings.Queries;
using SportsCenterManagement.Application.DTOs.Bookings.Requests;
using SportsCenterManagement.Application.DTOs.Bookings.Responses;
using SportsCenterManagement.Application.DTOs.Coach;
using SportsCenterManagement.Application.Services.Interfaces;

namespace SportsCenterManagement.API.Controllers;

/// <summary>
/// Flow 2 — Đặt chỗ buổi học và điểm danh.
/// <list type="bullet">
/// <item>MEMBER: tự đặt / huỷ / xem booking của mình.</item>
/// <item>RECEPTIONIST, CENTER_MANAGER: đặt hộ, huỷ, xem mọi booking (KHÔNG điểm danh học viên — chỉ điểm danh HLV).</item>
/// <item>COACH: xem danh sách và điểm danh học viên các buổi mình dạy.</item>
/// </list>
/// </summary>
[Authorize]
public sealed class BookingsController(IBookingService bookingService, INotificationService notificationService) : BaseApiController
{
    private const string BookerRoles = $"{RoleCodes.Member},{RoleCodes.Receptionist},{RoleCodes.CenterManager},{RoleCodes.Admin}";

    /// <summary>Đặt chỗ buổi học. MEMBER tự đặt; Lễ tân / Quản lý đặt hộ (truyền memberId).</summary>
    [HttpPost]
    [Authorize(Roles = BookerRoles)]
    [ProducesResponseType(typeof(ApiResponse<BookingResponse>), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create([FromBody] CreateBookingRequest request, CancellationToken ct)
    {
        var result = await bookingService.CreateBookingAsync(request, CurrentUserId, CurrentRoleCode, ct);
        if (!result.IsSuccess) return ServiceError(result.ErrorCode!, result.ErrorMessage);
        var booking = result.Data!;
        var start = booking.SessionStartTime.ToOffset(VietnamClock.Offset);
        await notificationService.SendAsync(new CreateNotificationRequest
        {
            RecipientUserId = booking.MemberId,
            Title = "Đặt lớp thành công",
            Message = $"Bạn đã đặt lớp {booking.ClassName} vào {start:dd/MM/yyyy HH:mm}.",
            Type = NotificationType.Reminder,
            RelatedUrl = ScheduleUrl(start),
        }, CurrentUserId, ct);
        return CreatedResult("GetBookingById", new { id = booking.BookingId }, booking);
    }

    /// <summary>
    /// Buổi học sẽ trừ vào gói nào nếu đặt. MEMBER xem cho mình; Lễ tân / Quản lý truyền memberId khi đặt hộ.
    /// </summary>
    [HttpGet("subscription-preview")]
    [Authorize(Roles = BookerRoles)]
    [ProducesResponseType(typeof(ApiResponse<BookingSubscriptionPreviewResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> PreviewSubscription(
        [FromQuery] long sessionId, [FromQuery] long? memberId, CancellationToken ct)
    {
        var target = CurrentRoleCode == RoleCodes.Member ? CurrentUserId : memberId;
        if (target is null) return ServiceError(ErrorCodes.ValidationError, "Thiếu memberId.");
        var result = await bookingService.PreviewSubscriptionAsync(target.Value, sessionId, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>
    /// Danh sách booking (lọc theo member / buổi học / HLV / trạng thái).
    /// MEMBER chỉ thấy booking của mình; COACH chỉ thấy booking các buổi mình dạy.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<BookingResponse>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPaged([FromQuery] BookingFilterQuery query, CancellationToken ct)
    {
        var role = CurrentRoleCode;
        var scoped = new BookingFilterQuery
        {
            MemberId  = role == RoleCodes.Member ? CurrentUserId : query.MemberId,
            CoachId   = role == RoleCodes.Coach  ? CurrentUserId : query.CoachId,
            SessionId = query.SessionId,
            Status    = query.Status,
            Page      = query.Page,
            PageSize  = query.PageSize,
        };

        var result = await bookingService.GetPagedAsync(scoped, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Lịch đã đặt của hội viên đang đăng nhập.</summary>
    [HttpGet("me")]
    [Authorize(Policy = "RequireMember")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<BookingResponse>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMine([FromQuery] BookingFilterQuery query, CancellationToken ct)
    {
        var result = await bookingService.GetPagedAsync(new BookingFilterQuery
        {
            MemberId = CurrentUserId,
            Status   = query.Status,
            Page     = query.Page,
            PageSize = query.PageSize,
        }, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Chi tiết một booking.</summary>
    [HttpGet("{id:long}", Name = "GetBookingById")]
    [ProducesResponseType(typeof(ApiResponse<BookingResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(long id, CancellationToken ct)
    {
        var result = await bookingService.GetByIdAsync(id, CurrentUserId, CurrentRoleCode, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Huỷ đặt chỗ trước giờ học — hoàn lại 1 lượt cho gói giới hạn buổi.</summary>
    [HttpDelete("{id:long}")]
    [Authorize(Roles = BookerRoles)]
    [ProducesResponseType(typeof(ApiResponse<BookingResponse>), StatusCodes.Status200OK)]
    public Task<IActionResult> Cancel(long id, [FromQuery] string? reason, CancellationToken ct) =>
        CancelCore(id, new CancelBookingRequest { CancelReason = reason }, ct);

    /// <summary>Huỷ đặt chỗ kèm body lý do (cho client không gửi được body với DELETE).</summary>
    [HttpPost("{id:long}/cancel")]
    [Authorize(Roles = BookerRoles)]
    [ProducesResponseType(typeof(ApiResponse<BookingResponse>), StatusCodes.Status200OK)]
    public Task<IActionResult> CancelWithBody(long id, [FromBody] CancelBookingRequest? request, CancellationToken ct) =>
        CancelCore(id, request ?? new CancelBookingRequest(), ct);

    /// <summary>Điểm danh CÓ MẶT — chỉ COACH buổi mình dạy.</summary>
    [HttpPut("{id:long}/checkin")]
    [Authorize(Policy = "RequireCoach")]
    [ProducesResponseType(typeof(ApiResponse<BookingResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> CheckIn(long id, CancellationToken ct)
    {
        var result = await bookingService.CheckInAsync(id, CurrentUserId, CurrentRoleCode, ct);
        return result.IsSuccess
            ? OkResult(result.Data!, "Đã điểm danh có mặt.")
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    /// <summary>Đánh dấu VẮNG MẶT sau khi buổi học bắt đầu — chỉ COACH buổi mình dạy.</summary>
    [HttpPut("{id:long}/no-show")]
    [Authorize(Policy = "RequireCoach")]
    [ProducesResponseType(typeof(ApiResponse<BookingResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> MarkNoShow(long id, CancellationToken ct)
    {
        var result = await bookingService.MarkNoShowAsync(id, CurrentUserId, CurrentRoleCode, ct);
        return result.IsSuccess
            ? OkResult(result.Data!, "Đã đánh dấu vắng mặt.")
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    private async Task<IActionResult> CancelCore(long id, CancelBookingRequest request, CancellationToken ct)
    {
        var result = await bookingService.CancelBookingAsync(id, request, CurrentUserId, CurrentRoleCode, ct);
        if (!result.IsSuccess) return ServiceError(result.ErrorCode!, result.ErrorMessage);
        var booking = result.Data!;
        var start = booking.SessionStartTime.ToOffset(VietnamClock.Offset);
        await notificationService.SendAsync(new CreateNotificationRequest
        {
            RecipientUserId = booking.MemberId,
            Title = "Đã huỷ đặt lớp",
            Message = $"Lượt đặt lớp {booking.ClassName} vào {start:dd/MM/yyyy HH:mm} đã được huỷ.",
            Type = NotificationType.Reminder,
            RelatedUrl = ScheduleUrl(start),
        }, CurrentUserId, ct);
        return OkResult(booking, "Đã huỷ đặt chỗ.");
    }

    /// <summary>Link "Xem" của thông báo: trang Lịch lớp, mở đúng ngày học (giờ VN).</summary>
    private static string ScheduleUrl(DateTimeOffset vnStart) => $"/app/schedule?date={vnStart:yyyy-MM-dd}";
}
