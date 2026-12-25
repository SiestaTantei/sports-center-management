using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.Services.Interfaces;

namespace SportsCenterManagement.Infrastructure.Payments;

/// <summary>
/// payOS — QR chuyển khoản tiền thật, payOS báo về khi nhận được tiền ⇒ đơn tự PAID, không cần lễ tân.
///   • Tạo link : POST {BaseUrl}/v2/payment-requests (orderCode = <see cref="PayOsOrderCode"/>).
///   • Webhook  : POST /api/v1/payments/payos/webhook (kiểm chữ ký bằng checksum key).
///   • Dự phòng : GET  {BaseUrl}/v2/payment-requests/{orderCode} khi màn hình khách hỏi trạng thái —
///                chạy được cả trên localhost, nơi payOS không gọi webhook tới được.
/// </summary>
public sealed class PayOsPaymentGateway(HttpClient http, PaymentOptions options, ILogger<PayOsPaymentGateway> logger)
    : IPaymentGateway
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly PayOsOptions _opt = options.PayOs;

    /// <summary>Trả về true nếu tất cả các khoá PayOS đã được cấu hình.</summary>
    public static bool IsConfigured(PayOsOptions opt) =>
        !string.IsNullOrWhiteSpace(opt.ClientId)
        && !string.IsNullOrWhiteSpace(opt.ApiKey)
        && !string.IsNullOrWhiteSpace(opt.ChecksumKey);

    /// <summary>Gọi lúc đăng ký DI ⇒ thiếu khoá thì API dừng ngay khi khởi động.</summary>
    public static void EnsureConfigured(PayOsOptions opt)
    {
        if (!IsConfigured(opt))
            throw new InvalidOperationException(
                "Payment:PayOs:ClientId / ApiKey / ChecksumKey chưa cấu hình (đặt bằng dotnet user-secrets).");
    }

    public string Name => PaymentOptions.GatewayPayOs;

    public bool SupportsSimulation => false;

    public bool SupportsStatusQuery => true;

    public GatewayCheckout CreateCheckout(string paymentCode, decimal amount, string description) =>
        throw new NotSupportedException("payOS cần gọi API — dùng CreateCheckoutAsync.");

    public string Sign(string paymentCode, string result, string gatewayRef) =>
        throw new NotSupportedException("payOS tự ký webhook.");

    public bool VerifySignature(string paymentCode, string result, string gatewayRef, string signature) => false;

    public bool VerifyWebhook(JsonElement data, string signature) =>
        PayOsSignature.VerifyWebhookData(_opt.ChecksumKey, data, signature);

    public async Task<GatewayCheckout> CreateCheckoutAsync(GatewayCheckoutRequest request, CancellationToken ct = default)
    {
        var amount = (long)decimal.Round(request.Amount, 0);
        // Tài khoản chưa liên kết qua payOS chỉ cho mô tả tối đa 9 ký tự.
        var description = $"SCM{request.PaymentId}";
        if (description.Length > 9) description = description[..9];
        var expiredAt = Math.Max(request.ExpiresAt.ToUnixTimeSeconds(), DateTimeOffset.UtcNow.AddMinutes(2).ToUnixTimeSeconds());

        var orderCode = PayOsOrderCode.Create(request.PaymentId, DateTimeOffset.UtcNow);
        for (var attempt = 0; ; attempt++, orderCode++)
        {
            var body = new
            {
                orderCode,
                amount,
                description,
                cancelUrl = _opt.CancelUrl,
                returnUrl = _opt.ReturnUrl,
                expiredAt,
                signature = PayOsSignature.ForPaymentRequest(
                    _opt.ChecksumKey, amount, _opt.CancelUrl, description, orderCode, _opt.ReturnUrl),
            };

            var res = await SendAsync<CreateData>(HttpMethod.Post, "/v2/payment-requests", body, ct);
            if (res.Code == "00" && res.Data is { } d)
                return new GatewayCheckout(
                    PayUrl:        d.CheckoutUrl,
                    QrCodeDataUrl: QrImage.ToPngDataUrl(d.QrCode),
                    BankTransfer:  null,
                    GatewayRef:    PayOsOrderCode.ToGatewayRef(orderCode));

            // Trùng orderCode (mở lại đơn trong cùng 1 giây) ⇒ thử mã kế tiếp.
            if (attempt < 2 && res.Desc?.Contains("tồn tại", StringComparison.OrdinalIgnoreCase) == true) continue;
            throw new PaymentGatewayException($"payOS từ chối tạo link thanh toán: {res.Desc} (mã {res.Code}).");
        }
    }

    public async Task<GatewayPaymentStatus?> GetStatusAsync(string gatewayRef, CancellationToken ct = default)
    {
        if (!PayOsOrderCode.TryParseGatewayRef(gatewayRef, out var orderCode)) return null;
        try
        {
            var res = await SendAsync<InfoData>(HttpMethod.Get, $"/v2/payment-requests/{orderCode}", null, ct);
            if (res.Code != "00" || res.Data is not { } d) return null;
            var paid = string.Equals(d.Status, "PAID", StringComparison.OrdinalIgnoreCase)
                    || (d.Amount > 0 && d.AmountPaid >= d.Amount);
            return new GatewayPaymentStatus(paid, d.Status ?? string.Empty, d.AmountPaid);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or PaymentGatewayException)
        {
            logger.LogWarning(ex, "Không hỏi được trạng thái payOS cho {GatewayRef}", gatewayRef);
            return null;
        }
    }

    public async Task CancelAsync(string gatewayRef, string reason, CancellationToken ct = default)
    {
        if (!PayOsOrderCode.TryParseGatewayRef(gatewayRef, out var orderCode)) return;
        try
        {
            var res = await SendAsync<JsonElement>(HttpMethod.Post, $"/v2/payment-requests/{orderCode}/cancel",
                new { cancellationReason = reason.Length > 100 ? reason[..100] : reason }, ct);
            if (res.Code != "00")
                logger.LogInformation("payOS không huỷ được link {OrderCode}: {Desc}", orderCode, res.Desc);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or PaymentGatewayException)
        {
            logger.LogWarning(ex, "Không huỷ được link payOS {OrderCode}", orderCode);
        }
    }

    private async Task<Envelope<T>> SendAsync<T>(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(method, _opt.BaseUrl.TrimEnd('/') + path);
        req.Headers.Add("x-client-id", _opt.ClientId);
        req.Headers.Add("x-api-key", _opt.ApiKey);
        if (body is not null) req.Content = JsonContent.Create(body, options: Json);

        using var resp = await http.SendAsync(req, ct);
        var env = await resp.Content.ReadFromJsonAsync<Envelope<T>>(Json, ct);
        if (env is null)
            throw new PaymentGatewayException($"payOS trả về rỗng (HTTP {(int)resp.StatusCode}).");
        return env;
    }

    private sealed record Envelope<T>(string? Code, string? Desc, T? Data);

    private sealed record CreateData(string CheckoutUrl, string QrCode, string? PaymentLinkId);

    private sealed record InfoData(long OrderCode, decimal Amount, decimal AmountPaid, string? Status);
}
