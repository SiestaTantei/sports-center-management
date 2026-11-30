using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SportsCenterManagement.API.Controllers;

/// <summary>
/// Flow 1 — Quản lý người dùng (CENTER_MANAGER / RECEPTIONIST).
/// TODO: Inject IUserService và implement các action khi UserService sẵn sàng.
/// </summary>
[Authorize(Policy = "RequireStaff")]
public sealed class UsersController : BaseApiController
{
    // GET    /api/v1/users           — Danh sách users (phân trang, lọc theo role/status/keyword)
    // GET    /api/v1/users/{id}      — Chi tiết user
    // POST   /api/v1/users           — Tạo tài khoản mới
    // PUT    /api/v1/users/{id}      — Cập nhật thông tin
    // DELETE /api/v1/users/{id}      — Deactivate (không xoá)
    // GET    /api/v1/users/me        — Profile của người đang đăng nhập (Authorize only)
}
