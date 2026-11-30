using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SportsCenterManagement.API.Controllers;

/// <summary>
/// Flow 3 — Ghi nhận thanh toán và xuất hoá đơn.
/// TODO: Inject IPaymentService khi sẵn sàng.
/// </summary>
[Authorize(Policy = "RequireStaff")]
public sealed class PaymentsController : BaseApiController
{
    // POST /api/v1/payments                     — Ghi nhận thanh toán (RECEPTIONIST / CENTER_MANAGER)
    // GET  /api/v1/payments                     — Danh sách giao dịch (phân trang, lọc)
    // GET  /api/v1/payments/{id}/invoice        — Xuất hoá đơn theo payment
}
