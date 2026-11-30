using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SportsCenterManagement.API.Controllers;

/// <summary>
/// Flow 2 — Đặt lớp học và điểm danh.
/// TODO: Inject IBookingService khi sẵn sàng.
/// </summary>
[Authorize]
public sealed class BookingsController : BaseApiController
{
    // POST   /api/v1/bookings             — Đặt lớp (MEMBER tự đặt hoặc RECEPTIONIST đặt hộ)
    // DELETE /api/v1/bookings/{id}        — Huỷ lịch đặt
    // GET    /api/v1/bookings             — Danh sách booking (lọc theo member/session/status)
    // PUT    /api/v1/bookings/{id}/checkin — Điểm danh vào lớp (COACH / RECEPTIONIST)
}
