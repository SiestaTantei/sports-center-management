using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Application.DTOs.Payments.Requests;
using SportsCenterManagement.Application.DTOs.Payments.Responses;
using SportsCenterManagement.Application.Services.Interfaces;

namespace SportsCenterManagement.API.Controllers;

/// <summary>
/// API cho trang cổng thanh toán GIẢ LẬP (wwwroot/mock-gateway/pay.html).
/// Đóng vai "server của cổng thanh toán": public, không cần JWT — giống trang VNPay/MoMo.
/// Khi chuyển sang cổng thật thì xoá controller này + thư mục wwwroot/mock-gateway.
/// </summary>
[Route("api/v1/mock-gateway")]
[AllowAnonymous]
public sealed class MockGatewayController(IPaymentService paymentService) : BaseApiController
{
    // GET /api/v1/mock-gateway/payments/{code} — thông tin hiển thị trên trang cổng
    [HttpGet("payments/{code}")]
    [ProducesResponseType(typeof(GatewayPaymentResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPayment(string code, CancellationToken ct)
    {
        var result = await paymentService.GetGatewayPaymentAsync(code, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // POST /api/v1/mock-gateway/payments/{code}/simulate — khách bấm "Thanh toán" / "Huỷ" trên trang cổng
    [HttpPost("payments/{code}/simulate")]
    [ProducesResponseType(typeof(PaymentResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Simulate(
        string code, [FromBody] SimulateGatewayPaymentRequest request, CancellationToken ct)
    {
        var result = await paymentService.SimulateGatewayPaymentAsync(code, request, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }
}
