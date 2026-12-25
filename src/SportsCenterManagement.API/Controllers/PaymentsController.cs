using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using SportsCenterManagement.Application.DTOs.Payments.Queries;
using SportsCenterManagement.Application.DTOs.Payments.Requests;
using SportsCenterManagement.Application.DTOs.Payments.Responses;
using SportsCenterManagement.Application.Services.Interfaces;

namespace SportsCenterManagement.API.Controllers;

/// <summary>
/// Flow 3 — Thanh toán & hoá đơn.
///   Member : checkout online (QR), xem giao dịch / hoá đơn của mình, huỷ đơn đang chờ.
///   Staff  : thu tiền tại quầy (1 bước, in hoá đơn ngay), tra cứu giao dịch.
///   Manager: hoàn tiền.
///   Gateway: IPN callback (có chữ ký).
/// </summary>
[Route("api/v1/payments")]
public sealed class PaymentsController(IPaymentService paymentService, ILogger<PaymentsController> logger) : BaseApiController
{
    // =========================================================================
    // MEMBER
    // =========================================================================

    // POST /api/v1/payments/checkout — tạo đơn mua/gia hạn gói, trả QR thanh toán
    [HttpPost("checkout")]
    [Authorize(Policy = "RequireMember")]
    [ProducesResponseType(typeof(CheckoutResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Checkout([FromBody] CreateCheckoutRequest request, CancellationToken ct)
    {
        var result = await paymentService.CheckoutAsync(request, CurrentUserId, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // GET /api/v1/payments/checkout/preview?planId= — báo giá gia hạn / nâng cấp (ngày & số tiền do backend tính)
    [HttpGet("checkout/preview")]
    [Authorize(Policy = "RequireMember")]
    [ProducesResponseType(typeof(CheckoutPreviewResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> PreviewCheckout([FromQuery] int planId, CancellationToken ct)
    {
        var result = await paymentService.PreviewCheckoutAsync(CurrentUserId, planId, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // GET /api/v1/payments/my — lịch sử mua hàng & giao dịch của hội viên (lọc mã đơn/trạng thái/phương thức/khoảng ngày)
    [HttpGet("my")]
    [Authorize(Policy = "RequireMember")]
    [ProducesResponseType(typeof(PaymentResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMine(
        [FromQuery] PaymentFilterQuery query, CancellationToken ct = default)
    {
        var result = await paymentService.GetMyPaymentsAsync(CurrentUserId, query, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // =========================================================================
    // STAFF (CENTER_MANAGER, RECEPTIONIST)
    // =========================================================================

    // POST /api/v1/payments/counter — thu tiền tại quầy: tạo đơn → PAID → hoá đơn (1 bước)
    [HttpPost("counter")]
    [Authorize(Policy = "RequireStaff")]
    [ProducesResponseType(typeof(CounterPaymentResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> RecordCounterPayment([FromBody] CreatePaymentRequest request, CancellationToken ct)
    {
        var result = await paymentService.RecordCounterPaymentAsync(request, CurrentUserId, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // GET /api/v1/payments — danh sách giao dịch (lọc mã đơn/member/status/method/ngày)
    [HttpGet]
    [Authorize(Policy = "RequireStaff")]
    [ProducesResponseType(typeof(PaymentResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPaged([FromQuery] PaymentFilterQuery query, CancellationToken ct)
    {
        var result = await paymentService.GetPagedAsync(query, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // =========================================================================
    // DÙNG CHUNG — Member chỉ truy cập được giao dịch của chính mình
    // =========================================================================

    // GET /api/v1/payments/{id} — chi tiết (FE poll endpoint này để biết đã thanh toán chưa)
    [HttpGet("{id:long}")]
    [Authorize]
    [ProducesResponseType(typeof(PaymentResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetById(long id, CancellationToken ct)
    {
        var result = await paymentService.GetByIdAsync(id, CurrentUserId, CurrentRoleCode, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // GET /api/v1/payments/{id}/timeline — lịch sử/hành trình của đơn
    [HttpGet("{id:long}/timeline")]
    [Authorize]
    [ProducesResponseType(typeof(PaymentTimelineResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTimeline(long id, CancellationToken ct)
    {
        var result = await paymentService.GetTimelineByIdAsync(id, CurrentUserId, CurrentRoleCode, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // GET /api/v1/payments/by-code/{code}/timeline — tra cứu lịch sử theo MÃ giao dịch (PAY-...)
    [HttpGet("by-code/{code}/timeline")]
    [Authorize]
    [ProducesResponseType(typeof(PaymentTimelineResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTimelineByCode(string code, CancellationToken ct)
    {
        var result = await paymentService.GetTimelineByCodeAsync(code, CurrentUserId, CurrentRoleCode, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // GET /api/v1/payments/{id}/invoice — hoá đơn để hiển thị / in
    [HttpGet("{id:long}/invoice")]
    [Authorize]
    [ProducesResponseType(typeof(InvoiceResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetInvoice(long id, CancellationToken ct)
    {
        var result = await paymentService.GetInvoiceByPaymentAsync(id, CurrentUserId, CurrentRoleCode, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // POST /api/v1/payments/{id}/cancel — huỷ đơn đang chờ thanh toán
    [HttpPost("{id:long}/cancel")]
    [Authorize]
    [ProducesResponseType(typeof(PaymentResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> CancelPending(long id, CancellationToken ct)
    {
        var result = await paymentService.CancelPendingAsync(id, CurrentUserId, CurrentRoleCode, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // =========================================================================
    // CENTER_MANAGER
    // =========================================================================

    // GET /api/v1/payments/{id}/refund-preview — xem trước: buổi đặt bị huỷ, gói cũ được khôi phục…
    [HttpGet("{id:long}/refund-preview")]
    [Authorize(Policy = "RequireCenterManager")]
    [ProducesResponseType(typeof(RefundPreviewResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> RefundPreview(long id, CancellationToken ct)
    {
        var result = await paymentService.PreviewRefundAsync(id, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // POST /api/v1/payments/{id}/refund — hoàn tiền (bắt buộc lý do), huỷ gói tương ứng
    [HttpPost("{id:long}/refund")]
    [Authorize(Policy = "RequireCenterManager")]
    [ProducesResponseType(typeof(PaymentResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Refund(long id, [FromBody] RefundPaymentRequest request, CancellationToken ct)
    {
        var result = await paymentService.RefundAsync(id, request, CurrentUserId, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // =========================================================================
    // PAYMENT GATEWAY
    // =========================================================================

    // POST /api/v1/payments/gateway/ipn — cổng thanh toán gọi về (xác thực bằng chữ ký HMAC, không dùng JWT)
    [HttpPost("gateway/ipn")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(PaymentResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GatewayIpn([FromBody] GatewayCallbackRequest request, CancellationToken ct)
    {
        var result = await paymentService.HandleGatewayCallbackAsync(request, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // POST /api/v1/payments/payos/webhook — payOS báo đã nhận tiền (xác thực bằng chữ ký checksum key).
    // Webhook hợp lệ luôn trả 200 (kể cả webhook thử khi đăng ký URL); sai chữ ký ⇒ 400.
    [HttpPost("payos/webhook")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> PayOsWebhook(CancellationToken ct)
    {
        // Đọc raw body — không dùng [FromBody] vì ASP.NET có thể reorder key khi parse,
        // khiến chữ ký không khớp với chuỗi gốc PayOS dùng để ký.
        Request.EnableBuffering();
        using var reader = new System.IO.StreamReader(Request.Body, System.Text.Encoding.UTF8, leaveOpen: true);
        var rawBody = await reader.ReadToEndAsync(ct);
        logger.LogInformation("PayOS webhook raw body: {Body}", rawBody);

        System.Text.Json.JsonElement body;
        try { body = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(rawBody); }
        catch { return BadRequest(new { error = "Invalid JSON" }); }

        var result = await paymentService.HandlePayOsWebhookAsync(body, ct);
        if (!result.IsSuccess)
            logger.LogWarning("PayOS webhook rejected: {Code} {Message}", result.ErrorCode, result.ErrorMessage);
        return result.IsSuccess
            ? OkResult(new { applied = result.Data })
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }
}
