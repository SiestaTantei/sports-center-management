using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Memberships.Responses;
using SportsCenterManagement.Application.DTOs.Payments.Queries;
using SportsCenterManagement.Application.DTOs.Payments.Requests;
using SportsCenterManagement.Application.DTOs.Payments.Responses;

namespace SportsCenterManagement.Application.Services.Interfaces;

/// <summary>
/// Flow 3 — Thanh toán & hoá đơn.
/// Hai kênh (online giả lập / tại quầy) cùng đi qua 1 hàm xác nhận chung
/// ⇒ PAID → subscription ACTIVE (tính lại ngày) → xuất invoice → audit log, trong 1 transaction.
/// </summary>
public interface IPaymentService
{
    // ── Member: mua / gia hạn online (QR) ────────────────────────────────────
    Task<ServiceResult<CheckoutResponse>> CheckoutAsync(
        CreateCheckoutRequest request, long memberId, CancellationToken ct = default);

    /// <summary>Báo giá trước khi mua: ngày bắt đầu/kết thúc & số tiền cho Gia hạn và Nâng cấp (nguồn duy nhất cho UI).</summary>
    Task<ServiceResult<CheckoutPreviewResponse>> PreviewCheckoutAsync(
        long memberId, int planId, CancellationToken ct = default);

    /// <summary>
    /// Nâng cấp từ gói đang dùng lên <paramref name="newPlanId"/>: tạo đơn thu phần chênh lệch
    /// (gói cũ chỉ bị huỷ khi đơn được thanh toán). <paramref name="buildCheckout"/> = trả kèm QR (hội viên tự mua).
    /// </summary>
    Task<ServiceResult<UpgradeSubscriptionResult>> CreateUpgradeOrderAsync(
        long memberId, int newPlanId, long actorId, bool buildCheckout, CancellationToken ct = default);

    Task<ServiceResult<PagedResult<PaymentResponse>>> GetMyPaymentsAsync(
        long memberId, PaymentFilterQuery query, CancellationToken ct = default);

    // ── Lễ tân / Quản lý: thu tiền tại quầy ──────────────────────────────────
    Task<ServiceResult<CounterPaymentResponse>> RecordCounterPaymentAsync(
        CreatePaymentRequest request, long recordedBy, CancellationToken ct = default);

    Task<ServiceResult<PagedResult<PaymentResponse>>> GetPagedAsync(
        PaymentFilterQuery query, CancellationToken ct = default);

    // ── Dùng chung (có kiểm tra quyền sở hữu: Member chỉ xem đơn của mình) ──
    Task<ServiceResult<PaymentResponse>> GetByIdAsync(
        long paymentId, long actorId, string actorRole, CancellationToken ct = default);

    /// <summary>Tra cứu lịch sử (timeline) một đơn theo Id (Member chỉ xem được đơn của mình).</summary>
    Task<ServiceResult<PaymentTimelineResponse>> GetTimelineByIdAsync(
        long paymentId, long actorId, string actorRole, CancellationToken ct = default);

    /// <summary>Tra cứu lịch sử (timeline) một đơn theo MÃ giao dịch (PAY-...) (Member chỉ xem được đơn của mình).</summary>
    Task<ServiceResult<PaymentTimelineResponse>> GetTimelineByCodeAsync(
        string paymentCode, long actorId, string actorRole, CancellationToken ct = default);

    Task<ServiceResult<InvoiceResponse>> GetInvoiceByPaymentAsync(
        long paymentId, long actorId, string actorRole, CancellationToken ct = default);

    /// <summary>Huỷ đơn đang chờ thanh toán (Member huỷ đơn của mình, hoặc Staff).</summary>
    Task<ServiceResult<PaymentResponse>> CancelPendingAsync(
        long paymentId, long actorId, string actorRole, CancellationToken ct = default);

    // ── Quản lý: hoàn tiền ───────────────────────────────────────────────────
    Task<ServiceResult<RefundPreviewResponse>> PreviewRefundAsync(long paymentId, CancellationToken ct = default);

    Task<ServiceResult<PaymentResponse>> RefundAsync(
        long paymentId, RefundPaymentRequest request, long actorId, CancellationToken ct = default);

    // ── Cổng thanh toán ──────────────────────────────────────────────────────
    /// <summary>IPN: cổng báo kết quả (có chữ ký). Idempotent — gọi lặp lại không sinh 2 hoá đơn.</summary>
    Task<ServiceResult<PaymentResponse>> HandleGatewayCallbackAsync(
        GatewayCallbackRequest request, CancellationToken ct = default);

    /// <summary>Webhook payOS (body JSON nguyên bản). Success(true) = đã kích hoạt đơn.</summary>
    Task<ServiceResult<bool>> HandlePayOsWebhookAsync(System.Text.Json.JsonElement body, CancellationToken ct = default);

    /// <summary>Dữ liệu public cho trang cổng giả lập.</summary>
    Task<ServiceResult<GatewayPaymentResponse>> GetGatewayPaymentAsync(
        string paymentCode, CancellationToken ct = default);

    /// <summary>Trang cổng giả lập: "khách bấm Thanh toán" ⇒ cổng ký và gửi IPN.</summary>
    Task<ServiceResult<PaymentResponse>> SimulateGatewayPaymentAsync(
        string paymentCode, SimulateGatewayPaymentRequest request, CancellationToken ct = default);

    // ── Background job ───────────────────────────────────────────────────────
    /// <summary>Đơn online PENDING quá hạn ⇒ payment FAILED, subscription CANCELLED.</summary>
    Task<int> ExpireStalePendingPaymentsAsync(CancellationToken ct = default);

    /// <summary>Gói ACTIVE đã qua end_date ⇒ EXPIRED.</summary>
    Task<int> ExpireEndedSubscriptionsAsync(CancellationToken ct = default);
    Task<int> SendMembershipExpiryRemindersAsync(CancellationToken ct = default);
}
