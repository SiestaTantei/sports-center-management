using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SportsCenterManagement.API.Controllers;

/// <summary>
/// Flow 1 — Gói thành viên và đăng ký gói.
/// TODO: Inject IMembershipService khi sẵn sàng.
/// </summary>
[Authorize]
public sealed class MembershipsController : BaseApiController
{
    // GET  /api/v1/memberships/plans               — Danh sách gói (public)
    // POST /api/v1/memberships/plans               — Tạo gói mới (CENTER_MANAGER only)
    // POST /api/v1/memberships/subscriptions       — Đăng ký gói cho hội viên (STAFF)
    // GET  /api/v1/memberships/subscriptions/{id}  — Chi tiết subscription
    // GET  /api/v1/memberships/active-subscription — Subscription đang active của member hiện tại
}
