using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SportsCenterManagement.API.Controllers;

/// <summary>
/// Flow 2 — Lịch học và quản lý buổi tập.
/// TODO: Inject IClassService khi sẵn sàng.
/// </summary>
[Authorize]
public sealed class ClassesController : BaseApiController
{
    // GET    /api/v1/classes/sessions          — Danh sách buổi học (lịch, phân trang, lọc)
    // GET    /api/v1/classes/sessions/{id}     — Chi tiết buổi học
    // POST   /api/v1/classes/sessions          — Tạo buổi học mới (CENTER_MANAGER / RECEPTIONIST)
    // PUT    /api/v1/classes/sessions/{id}     — Cập nhật buổi học (CENTER_MANAGER)
    // DELETE /api/v1/classes/sessions/{id}     — Huỷ buổi học (CENTER_MANAGER)
}
