using System.Security.Cryptography;
using System.Text.Json;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Payments.Queries;
using SportsCenterManagement.Application.DTOs.Payments.Requests;
using SportsCenterManagement.Application.DTOs.Payments.Responses;
using SportsCenterManagement.Application.Mappers;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Application.Services.Implementations;

/// <summary>
/// Flow 3 — Thanh toán & hoá đơn.
///
/// QUY TẮC KHOÁ (chống deadlock): luôn khoá theo thứ tự
///     users (member)  →  payments  →  subscriptions
/// Khoá member trước giúp mọi thao tác tiền nong của CÙNG 1 hội viên chạy tuần tự
/// (bấm 2 lần, 2 tab, lễ tân + online cùng lúc...), trong khi hội viên khác vẫn chạy song song.
/// </summary>
public sealed class PaymentService(
    IUnitOfWork               unitOfWork,
    IPaymentRepository        paymentRepo,
    IPaymentEventRepository   paymentEventRepo,
    IInvoiceRepository        invoiceRepo,
    ISubscriptionRepository   subRepo,
    IMembershipPlanRepository planRepo,
    IUserRepository           userRepo,
    IAuditLogRepository       auditLogRepo,
    IPaymentGateway           gateway,
    INotificationRepository   notificationRepo,
    PaymentOptions            options) : IPaymentService
{
    private static readonly System.Globalization.CultureInfo ViCulture = new("vi-VN");

    private TimeSpan PendingTimeout => TimeSpan.FromMinutes(options.EffectivePendingTimeoutMinutes);

    public async Task<int> SendMembershipExpiryRemindersAsync(CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(VietnamClock.Offset).DateTime);
        var reminders = 0;
        foreach (var daysLeft in new[] { 7, 1 })
        {
            var endDate = today.AddDays(daysLeft);
            var relatedUrl = $"/app/plans?expiry-reminder={endDate:yyyyMMdd}";
            var ending = await subRepo.GetActiveEndingOnAsync(endDate, ct);
            foreach (var subscription in ending)
            {
                if (await notificationRepo.ExistsByUserAndRelatedUrlAsync(subscription.MemberId, relatedUrl, ct)) continue;
                await notificationRepo.AddAsync(new Notification
                {
                    UserId = subscription.MemberId,
                    Title = daysLeft == 1 ? "Gói tập sắp hết hạn ngày mai" : "Gói tập sắp hết hạn trong 7 ngày",
                    Message = $"Gói {subscription.Plan.Name} của bạn hết hạn ngày {endDate:dd/MM/yyyy}. Hãy gia hạn để tiếp tục đặt lớp.",
                    Type = NotificationType.Reminder,
                    RelatedUrl = relatedUrl,
                    IsRead = false,
                    CreatedAt = DateTimeOffset.UtcNow,
                }, ct);
                reminders++;
            }
        }
        if (reminders > 0) await notificationRepo.SaveChangesAsync(ct);
        return reminders;
    }

    // =========================================================================
    // MEMBER — CHECKOUT ONLINE (QR)
    // =========================================================================

    public async Task<ServiceResult<CheckoutResponse>> CheckoutAsync(
        CreateCheckoutRequest request, long memberId, CancellationToken ct = default)
    {
        var plan = await planRepo.GetByIdAsync(request.PlanId, ct);
        if (plan is null)
            return ServiceResult<CheckoutResponse>.Failure(ErrorCodes.PlanNotFound, "Không tìm thấy gói thành viên.");
        if (!plan.IsActive)
            return ServiceResult<CheckoutResponse>.Failure(ErrorCodes.PlanInactive, "Gói thành viên đã ngừng bán.");

        await using var tx = await unitOfWork.BeginTransactionAsync(ct);

        // Khoá hội viên ⇒ bấm "Thanh toán" 2 lần liên tiếp cũng chỉ tạo 1 đơn.
        var member = await userRepo.GetByIdForUpdateAsync(memberId, ct);
        var memberCheck = await ValidateMemberAsync(member, ct);
        if (memberCheck is not null)
            return ServiceResult<CheckoutResponse>.Failure(memberCheck.Value.Code, memberCheck.Value.Message);

        var now     = DateTimeOffset.UtcNow;
        var pending = await paymentRepo.GetPendingOnlineByMemberIdAsync(memberId, ct);

        // Đã có đơn chờ cho đúng gói này và còn hạn ⇒ trả lại đơn cũ (hiện lại QR), không tạo đơn mới.
        var reusable = pending.FirstOrDefault(p => p.Subscription.PlanId == plan.Id && p.CreatedAt + PendingTimeout > now);
        if (reusable is not null)
        {
            await tx.CommitAsync(ct);
            return await BuildCheckoutAsync(reusable, reusable.Subscription, plan, isExisting: true, ct);
        }

        // Các đơn chờ khác (đổi ý chọn gói khác / đơn đã quá hạn) ⇒ huỷ để không treo.
        foreach (var old in pending)
        {
            var locked = await paymentRepo.GetByIdForUpdateAsync(old.Id, ct);
            if (locked?.Status == PaymentStatus.Pending)
                await MarkFailedAsync(locked, "Thay thế bởi đơn thanh toán mới.", memberId, "ONLINE_PAYMENT_REPLACED", ct);
        }

        var (payment, subscription) = await CreatePendingOrderAsync(
            member!.Id, plan, PaymentMethod.OnlineGateway, createdBy: memberId,
            note: gateway.SupportsSimulation ? "Thanh toán online qua cổng (giả lập)."
                : gateway.SupportsStatusQuery ? $"Thanh toán qua {gateway.Name} — tự xác nhận khi nhận được tiền."
                : "Chuyển khoản VietQR — chờ lễ tân đối chiếu sao kê.",
            ct);

        await auditLogRepo.LogAsync(memberId, "CHECKOUT_CREATED", nameof(Payment), payment.Id.ToString(),
            newValues: JsonSerializer.Serialize(new { payment.PaymentCode, payment.Amount, PlanCode = plan.Code, subscription.Id }),
            ct: ct);

        await tx.CommitAsync(ct);
        return await BuildCheckoutAsync(payment, subscription, plan, isExisting: false, ct);
    }

    public async Task<ServiceResult<PagedResult<PaymentResponse>>> GetMyPaymentsAsync(
        long memberId, PaymentFilterQuery query, CancellationToken ct = default)
    {
        var page     = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var from     = query.From.HasValue ? VietnamClock.StartOfDay(query.From.Value) : (DateTimeOffset?)null;
        var to       = query.To.HasValue   ? VietnamClock.StartOfDay(query.To.Value.AddDays(1)) : (DateTimeOffset?)null;

        var (items, total) = await paymentRepo.GetPagedAsync(
            memberId, query.Code, query.Status, query.PaymentMethod, from, to, page, pageSize, ct);
        return ServiceResult<PagedResult<PaymentResponse>>.Success(
            PagedResult<PaymentResponse>.From(items.Select(payment => PaymentMapper.ToResponse(payment)).ToList(), total, page, pageSize));
    }

    // =========================================================================
    // LỄ TÂN — THU TIỀN TẠI QUẦY (1 BƯỚC)
    // =========================================================================

    public async Task<ServiceResult<CounterPaymentResponse>> RecordCounterPaymentAsync(
        CreatePaymentRequest request, long recordedBy, CancellationToken ct = default)
    {
        // Xác định hội viên trước (chưa khoá) để giữ đúng thứ tự khoá users → payments → subscriptions.
        long memberId;
        if (request.SubscriptionId.HasValue)
        {
            var existing = await subRepo.GetByIdAsync(request.SubscriptionId.Value, ct);
            if (existing is null)
                return Fail<CounterPaymentResponse>(ErrorCodes.SubscriptionNotFound, "Không tìm thấy đơn đăng ký gói.");
            memberId = existing.MemberId;
        }
        else
        {
            memberId = request.MemberId!.Value;
        }

        await using var tx = await unitOfWork.BeginTransactionAsync(ct);

        var member = await userRepo.GetByIdForUpdateAsync(memberId, ct);
        var memberCheck = await ValidateMemberAsync(member, ct);
        if (memberCheck is not null)
            return Fail<CounterPaymentResponse>(memberCheck.Value.Code, memberCheck.Value.Message);

        Payment payment;
        if (request.SubscriptionId.HasValue)
        {
            // (b) Đơn có sẵn: lấy payment PENDING của subscription, hoặc tạo mới nếu đơn được tạo từ Flow 1.
            var pending = await paymentRepo.GetPendingBySubscriptionIdAsync(request.SubscriptionId.Value, ct);
            if (pending is not null)
            {
                payment = (await paymentRepo.GetByIdForUpdateAsync(pending.Id, ct))!;
                if (payment.Status != PaymentStatus.Pending)
                    return Fail<CounterPaymentResponse>(ErrorCodes.PaymentStatusConflict,
                        $"Giao dịch {payment.PaymentCode} đang ở trạng thái {payment.Status}.");
            }
            else
            {
                var sub = await subRepo.GetByIdForUpdateAsync(request.SubscriptionId.Value, ct);
                if (sub!.Status != SubscriptionStatus.PendingPayment)
                    return Fail<CounterPaymentResponse>(ErrorCodes.SubscriptionStatusConflict,
                        $"Đơn đăng ký đang ở trạng thái {sub.Status}, không thể thu tiền.");

                var subPlan = (await planRepo.GetByIdAsync(sub.PlanId, ct))!;
                payment = await AddPaymentAsync(sub, subPlan.Price, request.PaymentMethod, null, ct);
            }
        }
        else
        {
            // (a) Đơn mới tại quầy.
            var plan = await planRepo.GetByIdAsync(request.PlanId!.Value, ct);
            if (plan is null)
                return Fail<CounterPaymentResponse>(ErrorCodes.PlanNotFound, "Không tìm thấy gói thành viên.");
            if (!plan.IsActive)
                return Fail<CounterPaymentResponse>(ErrorCodes.PlanInactive, "Gói thành viên đã ngừng bán.");

            (payment, _) = await CreatePendingOrderAsync(
                memberId, plan, request.PaymentMethod, createdBy: recordedBy, note: null, ct);
        }

        // Tiền mặt: kiểm tra khách đưa đủ tiền.
        decimal? change = null;
        if (request.PaymentMethod == PaymentMethod.Cash && request.AmountReceived.HasValue)
        {
            if (request.AmountReceived.Value < payment.Amount)
                return Fail<CounterPaymentResponse>(ErrorCodes.AmountReceivedInsufficient,
                    $"Khách đưa {request.AmountReceived.Value:N0}đ, thiếu {payment.Amount - request.AmountReceived.Value:N0}đ.");
            change = request.AmountReceived.Value - payment.Amount;
        }

        payment.Note = request.Note ?? $"Thu tại quầy ({request.PaymentMethod}).";

        var confirm = await ConfirmPaidAsync(payment, request.PaymentMethod, request.GatewayRef,
            recordedBy, "COUNTER_PAYMENT_CONFIRMED", ct);
        if (!confirm.IsSuccess)
            return Fail<CounterPaymentResponse>(confirm.ErrorCode!, confirm.ErrorMessage!);

        await tx.CommitAsync(ct);

        var saved = (await paymentRepo.GetByIdWithDetailsAsync(payment.Id, ct))!;
        return ServiceResult<CounterPaymentResponse>.Success(new CounterPaymentResponse
        {
            Payment        = PaymentMapper.ToResponse(saved),
            Invoice        = PaymentMapper.ToInvoiceResponse(confirm.Data!),
            AmountReceived = request.AmountReceived,
            ChangeAmount   = change,
        });
    }

    public async Task<ServiceResult<PagedResult<PaymentResponse>>> GetPagedAsync(
        PaymentFilterQuery query, CancellationToken ct = default)
    {
        var from = query.From.HasValue ? VietnamClock.StartOfDay(query.From.Value) : (DateTimeOffset?)null;
        var to   = query.To.HasValue   ? VietnamClock.StartOfDay(query.To.Value.AddDays(1)) : (DateTimeOffset?)null;

        var (items, total) = await paymentRepo.GetPagedAsync(
            query.MemberId, query.Code, query.Status, query.PaymentMethod, from, to, query.Page, query.PageSize, ct);

        var recorderIds = items
            .Where(payment => payment.RecordedBy.HasValue)
            .Select(payment => payment.RecordedBy!.Value)
            .Distinct()
            .ToArray();
        var recorderNames = recorderIds.Length == 0
            ? new Dictionary<long, string>()
            : (await userRepo.GetByIdsAsync(recorderIds, ct)).ToDictionary(user => user.Id, user => user.FullName);

        var responses = items.Select(payment =>
        {
            string? recorderName = null;
            if (payment.RecordedBy.HasValue)
                recorderNames.TryGetValue(payment.RecordedBy.Value, out recorderName);
            return PaymentMapper.ToResponse(payment, recorderName);
        }).ToList();

        return ServiceResult<PagedResult<PaymentResponse>>.Success(
            PagedResult<PaymentResponse>.From(responses, total, query.Page, query.PageSize));
    }

    // =========================================================================
    // DÙNG CHUNG
    // =========================================================================

    public async Task<ServiceResult<PaymentResponse>> GetByIdAsync(
        long paymentId, long actorId, string actorRole, CancellationToken ct = default)
    {
        var payment = await paymentRepo.GetByIdWithDetailsAsync(paymentId, ct);
        if (payment is null)
            return Fail<PaymentResponse>(ErrorCodes.PaymentNotFound, "Không tìm thấy giao dịch.");
        if (!CanAccess(payment, actorId, actorRole))
            return Fail<PaymentResponse>(ErrorCodes.Forbidden, "Bạn không có quyền xem giao dịch này.");

        // Màn hình QR hỏi trạng thái mỗi 2 giây ⇒ tranh thủ hỏi cổng (payOS) xem đã nhận tiền chưa.
        if (await TrySyncWithGatewayAsync(payment, ct))
            payment = (await paymentRepo.GetByIdWithDetailsAsync(paymentId, ct))!;

        return ServiceResult<PaymentResponse>.Success(PaymentMapper.ToResponse(payment));
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, DateTimeOffset> LastGatewaySync = new();

    /// <summary>
    /// Dự phòng cho webhook: hỏi cổng trạng thái đơn PENDING, đã nhận tiền thì xác nhận ngay.
    /// Nhờ vậy vẫn tự xác nhận khi backend chạy localhost (payOS không gọi webhook tới được).
    /// Mỗi đơn hỏi tối đa 1 lần / 4 giây để không dội API của cổng.
    /// </summary>
    private async Task<bool> TrySyncWithGatewayAsync(Payment payment, CancellationToken ct)
    {
        if (!gateway.SupportsStatusQuery || payment.Status != PaymentStatus.Pending
            || payment.PaymentMethod != PaymentMethod.OnlineGateway || string.IsNullOrEmpty(payment.GatewayRef))
        {
            if (payment.GatewayRef is not null) LastGatewaySync.TryRemove(payment.GatewayRef, out _);
            return false;
        }

        var now = DateTimeOffset.UtcNow;
        if (LastGatewaySync.TryGetValue(payment.GatewayRef, out var last) && now - last < TimeSpan.FromSeconds(4)) return false;
        LastGatewaySync[payment.GatewayRef] = now;

        var status = await gateway.GetStatusAsync(payment.GatewayRef, ct);
        // Link do chính hệ thống tạo với đúng số tiền của đơn ⇒ cổng báo PAID là đã đủ tiền.
        if (status is not { IsPaid: true }) return false;

        var result = await ProcessGatewayResultAsync(payment.Id, payment.MemberId, success: true, payment.GatewayRef,
            $"{gateway.Name}: xác nhận qua tra cứu trạng thái.", ct);
        return result.IsSuccess;
    }

    public async Task<ServiceResult<InvoiceResponse>> GetInvoiceByPaymentAsync(
        long paymentId, long actorId, string actorRole, CancellationToken ct = default)
    {
        var invoice = await invoiceRepo.GetByPaymentIdAsync(paymentId, ct);
        if (invoice is null)
            return Fail<InvoiceResponse>(ErrorCodes.InvoiceNotFound, "Giao dịch chưa có hoá đơn (chưa thanh toán thành công).");
        if (!IsStaff(actorRole) && invoice.MemberId != actorId)
            return Fail<InvoiceResponse>(ErrorCodes.Forbidden, "Bạn không có quyền xem hoá đơn này.");

        return ServiceResult<InvoiceResponse>.Success(PaymentMapper.ToInvoiceResponse(invoice));
    }

    public async Task<ServiceResult<PaymentResponse>> CancelPendingAsync(
        long paymentId, long actorId, string actorRole, CancellationToken ct = default)
    {
        var found = await paymentRepo.GetByIdAsync(paymentId, ct);
        if (found is null)
            return Fail<PaymentResponse>(ErrorCodes.PaymentNotFound, "Không tìm thấy giao dịch.");
        if (!CanAccess(found, actorId, actorRole))
            return Fail<PaymentResponse>(ErrorCodes.Forbidden, "Bạn không có quyền huỷ giao dịch này.");

        await using var tx = await unitOfWork.BeginTransactionAsync(ct);
        await userRepo.GetByIdForUpdateAsync(found.MemberId, ct);
        var payment = (await paymentRepo.GetByIdForUpdateAsync(paymentId, ct))!;

        if (payment.Status != PaymentStatus.Pending)
            return Fail<PaymentResponse>(ErrorCodes.PaymentStatusConflict,
                $"Chỉ huỷ được đơn đang chờ thanh toán (hiện tại: {payment.Status}).");

        await MarkFailedAsync(payment, "Người dùng huỷ đơn.", actorId, "PAYMENT_CANCELLED", ct);
        await tx.CommitAsync(ct);

        return ServiceResult<PaymentResponse>.Success(
            PaymentMapper.ToResponse((await paymentRepo.GetByIdWithDetailsAsync(paymentId, ct))!));
    }

    // =========================================================================
    // QUẢN LÝ — HOÀN TIỀN
    // =========================================================================

    public async Task<ServiceResult<PaymentResponse>> RefundAsync(
        long paymentId, RefundPaymentRequest request, long actorId, CancellationToken ct = default)
    {
        var found = await paymentRepo.GetByIdAsync(paymentId, ct);
        if (found is null)
            return Fail<PaymentResponse>(ErrorCodes.PaymentNotFound, "Không tìm thấy giao dịch.");

        await using var tx = await unitOfWork.BeginTransactionAsync(ct);
        await userRepo.GetByIdForUpdateAsync(found.MemberId, ct);
        var payment = (await paymentRepo.GetByIdForUpdateAsync(paymentId, ct))!;

        if (payment.Status != PaymentStatus.Paid)
            return Fail<PaymentResponse>(ErrorCodes.PaymentStatusConflict,
                $"Chỉ hoàn tiền được giao dịch đã thanh toán (hiện tại: {payment.Status}).");

        var sub = (await subRepo.GetByIdForUpdateAsync(payment.SubscriptionId, ct))!;
        var oldSubStatus = sub.Status;
        var now = DateTimeOffset.UtcNow;

        payment.Status    = PaymentStatus.Refunded;
        payment.Note      = AppendNote(payment.Note, $"Hoàn tiền: {request.Reason.Trim()}");
        payment.UpdatedAt = now;

        if (sub.Status is SubscriptionStatus.Active or SubscriptionStatus.PendingPayment)
        {
            sub.Status    = SubscriptionStatus.Cancelled;
            sub.UpdatedAt = now;
        }

        await RecordEventAsync(payment, PaymentStatus.Paid, "REFUNDED", request.Reason, actorId, ct);
        await unitOfWork.SaveChangesAsync(ct);
        await auditLogRepo.LogAsync(actorId, "PAYMENT_REFUNDED", nameof(Payment), payment.Id.ToString(),
            oldValues: JsonSerializer.Serialize(new { Status = PaymentStatus.Paid, SubscriptionStatus = oldSubStatus }),
            newValues: JsonSerializer.Serialize(new { payment.Status, SubscriptionStatus = sub.Status, request.Reason }),
            ct: ct);

        await tx.CommitAsync(ct);
        return ServiceResult<PaymentResponse>.Success(
            PaymentMapper.ToResponse((await paymentRepo.GetByIdWithDetailsAsync(paymentId, ct))!));
    }

    // =========================================================================
    // CỔNG THANH TOÁN (IPN + TRANG GIẢ LẬP)
    // =========================================================================

    public async Task<ServiceResult<PaymentResponse>> HandleGatewayCallbackAsync(
        GatewayCallbackRequest request, CancellationToken ct = default)
    {
        if (!gateway.VerifySignature(request.PaymentCode, request.Result, request.GatewayRef, request.Signature))
            return Fail<PaymentResponse>(ErrorCodes.GatewaySignatureInvalid, "Chữ ký callback không hợp lệ.");

        var found = await paymentRepo.GetByCodeAsync(request.PaymentCode, ct);
        if (found is null)
            return Fail<PaymentResponse>(ErrorCodes.PaymentNotFound, "Không tìm thấy giao dịch.");

        return await ProcessGatewayResultAsync(found.Id, found.MemberId, request.Result == "SUCCESS",
            request.GatewayRef, extraNote: null, ct);
    }

    /// <summary>
    /// Webhook payOS: kiểm chữ ký object "data", tìm đơn theo orderCode, đủ tiền ⇒ PAID.
    /// Trả Success(false) cho webhook hợp lệ nhưng không áp dụng được (VD webhook thử orderCode 123)
    /// để controller vẫn trả 2xx — payOS cần 2xx khi xác nhận URL webhook.
    /// </summary>
    public async Task<ServiceResult<bool>> HandlePayOsWebhookAsync(JsonElement body, CancellationToken ct = default)
    {
        if (body.ValueKind != JsonValueKind.Object
            || !body.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object
            || !body.TryGetProperty("signature", out var sig) || sig.ValueKind != JsonValueKind.String
            || !gateway.VerifyWebhook(data, sig.GetString()!))
            return Fail<bool>(ErrorCodes.GatewaySignatureInvalid, "Chữ ký webhook không hợp lệ.");

        if (Str(data, "code") != "00"
            || !data.TryGetProperty("orderCode", out var oc) || !oc.TryGetInt64(out var orderCode))
            return ServiceResult<bool>.Success(false);

        var gatewayRef = PayOsOrderCode.ToGatewayRef(orderCode);
        var found = await paymentRepo.GetByIdAsync(PayOsOrderCode.ToPaymentId(orderCode), ct);

        // Link phải do CHÍNH database này tạo: payments.gateway_ref đã lưu đúng orderCode này.
        // Dùng chung 1 kênh payOS nhưng khác database (máy khác / Docker riêng) thì cùng Id payment
        // có thể là đơn khác hẳn ⇒ bỏ qua, không kích hoạt nhầm và không ghi gì vào DB này.
        if (found is null || found.PaymentMethod != PaymentMethod.OnlineGateway || found.GatewayRef != gatewayRef)
            return ServiceResult<bool>.Success(false);

        var amount    = data.TryGetProperty("amount", out var a) && a.TryGetDecimal(out var v) ? v : 0m;
        var reference = Str(data, "reference");

        ServiceResult<PaymentResponse>? result = null;
        if (amount >= found.Amount)
            result = await ProcessGatewayResultAsync(found.Id, found.MemberId, success: true, gatewayRef,
                $"payOS: mã GD ngân hàng {reference}.", ct);

        // Tiền đã vào tài khoản nhưng không kích hoạt được (thiếu tiền / đơn đã huỷ / quá hạn)
        // ⇒ ghi audit để quản lý xử lý tay (kích hoạt hoặc hoàn tiền).
        if (result is not { IsSuccess: true })
            await auditLogRepo.LogAsync(null, "PAYOS_PAID_NOT_APPLIED", nameof(Payment), found.Id.ToString(),
                newValues: JsonSerializer.Serialize(new
                {
                    orderCode, amount, expected = found.Amount, reference,
                    reason = result?.ErrorMessage ?? "Số tiền nhận được nhỏ hơn số tiền đơn.",
                }),
                ct: ct);

        return ServiceResult<bool>.Success(result?.IsSuccess == true);
    }

    private static string? Str(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;

    /// <summary>
    /// Lõi xử lý kết quả từ cổng (IPN giả lập / webhook payOS / tra cứu trạng thái).
    /// Khoá member → payment, idempotent: đơn đã PAID thì trả kết quả hiện tại.
    /// </summary>
    private async Task<ServiceResult<PaymentResponse>> ProcessGatewayResultAsync(
        long paymentId, long memberId, bool success, string gatewayRef, string? extraNote, CancellationToken ct)
    {
        await using var tx = await unitOfWork.BeginTransactionAsync(ct);
        await userRepo.GetByIdForUpdateAsync(memberId, ct);
        var payment = (await paymentRepo.GetByIdForUpdateAsync(paymentId, ct))!;

        // Idempotent: cổng gửi IPN lặp lại ⇒ không xử lý lại, trả kết quả hiện tại.
        if (payment.Status == PaymentStatus.Paid)
        {
            await tx.CommitAsync(ct);
            return ServiceResult<PaymentResponse>.Success(
                PaymentMapper.ToResponse((await paymentRepo.GetByIdWithDetailsAsync(payment.Id, ct))!));
        }

        if (payment.Status != PaymentStatus.Pending)
            return Fail<PaymentResponse>(ErrorCodes.PaymentStatusConflict,
                $"Giao dịch đã ở trạng thái {payment.Status}.");

        if (!success)
        {
            await MarkFailedAsync(payment, $"Cổng báo thất bại ({gatewayRef}).", null, "ONLINE_PAYMENT_FAILED", ct);
            await tx.CommitAsync(ct);
            return ServiceResult<PaymentResponse>.Success(
                PaymentMapper.ToResponse((await paymentRepo.GetByIdWithDetailsAsync(payment.Id, ct))!));
        }

        // Cổng giả lập: quá hạn thì không nhận. Cổng thật (payOS) đã thu tiền thật của khách
        // và chính cổng khoá link khi hết hạn ⇒ còn PENDING thì vẫn kích hoạt.
        if (gateway.SupportsSimulation && payment.CreatedAt + PendingTimeout < DateTimeOffset.UtcNow)
        {
            await MarkFailedAsync(payment, "Quá hạn thanh toán.", null, "ONLINE_PAYMENT_EXPIRED", ct);
            await tx.CommitAsync(ct);
            return Fail<PaymentResponse>(ErrorCodes.PaymentExpired,
                "Đơn đã quá hạn thanh toán, vui lòng tạo đơn mới.");
        }

        if (extraNote is not null) payment.Note = AppendNote(payment.Note, extraNote);

        var confirm = await ConfirmPaidAsync(payment, PaymentMethod.OnlineGateway, gatewayRef,
            recordedBy: null, "ONLINE_PAYMENT_CONFIRMED", ct);
        if (!confirm.IsSuccess)
            return Fail<PaymentResponse>(confirm.ErrorCode!, confirm.ErrorMessage!);

        await tx.CommitAsync(ct);
        return ServiceResult<PaymentResponse>.Success(
            PaymentMapper.ToResponse((await paymentRepo.GetByIdWithDetailsAsync(payment.Id, ct))!));
    }

    public async Task<ServiceResult<GatewayPaymentResponse>> GetGatewayPaymentAsync(
        string paymentCode, CancellationToken ct = default)
    {
        if (!gateway.SupportsSimulation)
            return Fail<GatewayPaymentResponse>(ErrorCodes.GatewaySimulationDisabled,
                "Hệ thống đang dùng VietQR — không có trang cổng giả lập.");

        var payment = await paymentRepo.GetByCodeAsync(paymentCode, ct);
        if (payment is null || payment.PaymentMethod != PaymentMethod.OnlineGateway)
            return Fail<GatewayPaymentResponse>(ErrorCodes.PaymentNotFound, "Không tìm thấy giao dịch.");

        var description = $"Thanh toan {payment.Subscription.Plan.Code} - {payment.PaymentCode}";
        return ServiceResult<GatewayPaymentResponse>.Success(new GatewayPaymentResponse
        {
            PaymentCode        = payment.PaymentCode,
            Description        = description,
            MaskedCustomerName = MaskName(payment.Member.FullName),
            Amount             = payment.Amount,
            Status             = payment.Status,
            ExpiresAt          = payment.CreatedAt + PendingTimeout,
            QrCodeDataUrl      = gateway.CreateCheckout(payment.PaymentCode, payment.Amount, description).QrCodeDataUrl,
        });
    }

    public Task<ServiceResult<PaymentResponse>> SimulateGatewayPaymentAsync(
        string paymentCode, SimulateGatewayPaymentRequest request, CancellationToken ct = default)
    {
        // VietQR là tiền thật ⇒ tuyệt đối không cho tự bấm "đã thanh toán".
        if (!gateway.SupportsSimulation)
            return Task.FromResult(Fail<PaymentResponse>(ErrorCodes.GatewaySimulationDisabled,
                "Hệ thống đang dùng VietQR — đơn chỉ được xác nhận bởi lễ tân sau khi đối chiếu sao kê."));

        // Đóng vai cổng thanh toán: sinh mã giao dịch phía cổng + ký, rồi gửi IPN về hệ thống.
        var gatewayRef = $"MOCK-{VietnamClock.Now:yyyyMMddHHmmss}-{RandomNumberGenerator.GetInt32(1000, 9999)}";
        return HandleGatewayCallbackAsync(new GatewayCallbackRequest
        {
            PaymentCode = paymentCode,
            Result      = request.Result,
            GatewayRef  = gatewayRef,
            Signature   = gateway.Sign(paymentCode, request.Result, gatewayRef),
        }, ct);
    }

    // =========================================================================
    // BACKGROUND JOB
    // =========================================================================

    public async Task<int> ExpireStalePendingPaymentsAsync(CancellationToken ct = default)
    {
        var cutoff = DateTimeOffset.UtcNow - PendingTimeout;
        var ids    = await paymentRepo.GetStalePendingOnlineIdsAsync(cutoff, take: 100, ct);
        var count  = 0;

        foreach (var id in ids)
        {
            var found = await paymentRepo.GetByIdAsync(id, ct);
            if (found is null) continue;

            // Cổng thật (payOS): hỏi lần cuối trước khi huỷ — webhook có thể bị lỡ.
            if (gateway.SupportsStatusQuery && found.GatewayRef is { } gref
                && (await gateway.GetStatusAsync(gref, ct))?.IsPaid == true)
            {
                await ProcessGatewayResultAsync(found.Id, found.MemberId, success: true, gref,
                    $"{gateway.Name}: xác nhận khi dọn đơn quá hạn.", ct);
                continue;
            }

            await using var tx = await unitOfWork.BeginTransactionAsync(ct);
            await userRepo.GetByIdForUpdateAsync(found.MemberId, ct);
            var payment = await paymentRepo.GetByIdForUpdateAsync(id, ct);

            // Kiểm tra lại sau khi khoá: có thể vừa được thanh toán ngay trước đó.
            if (payment is null || payment.Status != PaymentStatus.Pending || payment.CreatedAt >= cutoff)
                continue;

            await MarkFailedAsync(payment, "Quá hạn thanh toán — hệ thống tự huỷ.", null, "ONLINE_PAYMENT_EXPIRED", ct);
            await tx.CommitAsync(ct);
            count++;
        }

        return count;
    }

    public Task<int> ExpireEndedSubscriptionsAsync(CancellationToken ct = default) =>
        subRepo.ExpireEndedAsync(VietnamClock.Today, ct);

    // =========================================================================
    // PRIVATE — LÕI XÁC NHẬN THANH TOÁN (DÙNG CHUNG CHO MỌI KÊNH)
    // =========================================================================

    /// <summary>
    /// PENDING → PAID, subscription → ACTIVE (tính lại ngày), xuất hoá đơn, ghi audit.
    /// Yêu cầu: đang trong transaction, member và payment ĐÃ được khoá.
    /// </summary>
    private async Task<ServiceResult<Invoice>> ConfirmPaidAsync(
        Payment payment, string paymentMethod, string? gatewayRef, long? recordedBy,
        string auditAction, CancellationToken ct)
    {
        var sub = (await subRepo.GetByIdForUpdateAsync(payment.SubscriptionId, ct))!;
        if (sub.Status != SubscriptionStatus.PendingPayment)
            return ServiceResult<Invoice>.Failure(ErrorCodes.SubscriptionStatusConflict,
                $"Đơn đăng ký đang ở trạng thái {sub.Status}, không thể kích hoạt.");

        var plan   = (await planRepo.GetByIdAsync(sub.PlanId, ct))!;
        var member = (await userRepo.GetByIdWithProfileAsync(payment.MemberId, ct))!;
        var now    = DateTimeOffset.UtcNow;

        // Tính ngày TẠI THỜI ĐIỂM THANH TOÁN: gia hạn sớm thì nối tiếp gói đang chạy, không mất ngày.
        var (start, end, sourceId) = await CalculatePeriodAsync(payment.MemberId, plan, sub.Id, ct);
        sub.StartDate            = start;
        sub.EndDate              = end;
        sub.SourceSubscriptionId = sub.SourceSubscriptionId ?? sourceId;
        sub.RemainingClasses     = plan.MaxClasses;
        sub.Status               = SubscriptionStatus.Active;
        sub.UpdatedAt            = now;

        payment.Status        = PaymentStatus.Paid;
        payment.PaymentMethod = paymentMethod;
        payment.GatewayRef    = gatewayRef ?? payment.GatewayRef;
        payment.RecordedBy    = recordedBy;
        payment.PaidAt        = now;
        payment.UpdatedAt     = now;

        // Hoá đơn "đóng băng" thông tin khách + gói tại thời điểm mua (đổi giá gói sau này vẫn in đúng).
        var invoice = new Invoice
        {
            InvoiceNumber    = $"INV-{VietnamClock.Now:yyyyMM}-{payment.Id:D4}",
            PaymentId        = payment.Id,
            MemberId         = payment.MemberId,
            IssuedBy         = recordedBy,
            CustomerSnapshot = PaymentMapper.ToSnapshotJson(new InvoiceCustomerSnapshot
            {
                FullName   = member.FullName,
                Phone      = member.Phone,
                Email      = member.Email,
                MemberCode = member.MemberProfile?.MemberCode,
            }),
            LineItems = PaymentMapper.ToSnapshotJson(new[]
            {
                new InvoiceLineItem
                {
                    PlanCode     = plan.Code,
                    PlanName     = plan.Name,
                    DurationDays = plan.DurationDays,
                    MaxClasses   = plan.MaxClasses,
                    StartDate    = start,
                    EndDate      = end,
                    UnitPrice    = payment.Amount,
                    Qty          = 1,
                },
            }),
            Subtotal       = payment.Amount,
            DiscountAmount = 0,
            TotalAmount    = payment.Amount,
            IssuedAt       = now,
        };
        await invoiceRepo.AddAsync(invoice, ct);

        // Báo hội viên gói đã kích hoạt — lưu cùng SaveChanges/transaction với thanh toán,
        // rollback thì thông báo cũng không được tạo. (Dùng GENERAL: CHECK constraint của bảng chỉ có 3 loại.)
        await notificationRepo.AddAsync(new Notification
        {
            UserId     = payment.MemberId,
            Title      = "Thanh toán thành công",
            Message    = $"Gói {plan.Name} đã được kích hoạt, hiệu lực từ {start:dd/MM/yyyy} đến {end:dd/MM/yyyy}. "
                       + $"Số tiền: {payment.Amount.ToString("N0", ViCulture)}đ.",
            Type       = NotificationType.General,
            RelatedUrl = $"/app/invoices/{payment.Id}",
            IsRead     = false,
            CreatedAt  = now,
        }, ct);

        await RecordEventAsync(payment, PaymentStatus.Pending, "PAID", null, recordedBy, ct);
        await unitOfWork.SaveChangesAsync(ct);

        await auditLogRepo.LogAsync(recordedBy, auditAction, nameof(Payment), payment.Id.ToString(),
            oldValues: JsonSerializer.Serialize(new { Status = PaymentStatus.Pending, SubscriptionStatus = SubscriptionStatus.PendingPayment }),
            newValues: JsonSerializer.Serialize(new
            {
                payment.Status, payment.PaymentMethod, payment.Amount, payment.GatewayRef,
                SubscriptionStatus = sub.Status,
                StartDate = start.ToString("yyyy-MM-dd"), EndDate = end.ToString("yyyy-MM-dd"),
                invoice.InvoiceNumber,
            }),
            ct: ct);

        invoice.Payment = payment;
        return ServiceResult<Invoice>.Success(invoice);
    }

    /// <summary>payment → FAILED, subscription PENDING_PAYMENT → CANCELLED. Yêu cầu payment đã khoá.</summary>
    private async Task MarkFailedAsync(
        Payment payment, string reason, long? actorId, string auditAction, CancellationToken ct)
    {
        var sub = await subRepo.GetByIdForUpdateAsync(payment.SubscriptionId, ct);
        var now = DateTimeOffset.UtcNow;

        payment.Status    = PaymentStatus.Failed;
        payment.Note      = AppendNote(payment.Note, reason);
        payment.UpdatedAt = now;

        if (sub is not null && sub.Status == SubscriptionStatus.PendingPayment)
        {
            sub.Status    = SubscriptionStatus.Cancelled;
            sub.UpdatedAt = now;
        }

        await RecordEventAsync(payment, PaymentStatus.Pending, auditAction, reason, actorId, ct);
        await unitOfWork.SaveChangesAsync(ct);
        await auditLogRepo.LogAsync(actorId, auditAction, nameof(Payment), payment.Id.ToString(),
            oldValues: JsonSerializer.Serialize(new { Status = PaymentStatus.Pending }),
            newValues: JsonSerializer.Serialize(new { payment.Status, Reason = reason }),
            ct: ct);

        // Khoá link phía cổng (payOS) để khách không chuyển tiền vào đơn đã huỷ. Mock/VietQR: không làm gì.
        if (payment.GatewayRef is { } gatewayRef)
            await gateway.CancelAsync(gatewayRef, reason, ct);
    }

    /// <summary>Tạo subscription PENDING_PAYMENT + payment PENDING (ngày là dự kiến, tính lại khi PAID).</summary>
    private async Task<(Payment Payment, Subscription Subscription)> CreatePendingOrderAsync(
        long memberId, MembershipPlan plan, string paymentMethod, long createdBy, string? note, CancellationToken ct)
    {
        var (start, end, sourceId) = await CalculatePeriodAsync(memberId, plan, null, ct);
        var now = DateTimeOffset.UtcNow;

        var sub = new Subscription
        {
            MemberId             = memberId,
            PlanId               = plan.Id,
            SourceSubscriptionId = sourceId,
            StartDate            = start,
            EndDate              = end,
            RemainingClasses     = plan.MaxClasses,
            Status               = SubscriptionStatus.PendingPayment,
            CreatedBy            = createdBy,
            CreatedAt            = now,
            UpdatedAt            = now,
        };
        await subRepo.AddAsync(sub, ct);
        await unitOfWork.SaveChangesAsync(ct);

        var payment = await AddPaymentAsync(sub, plan.Price, paymentMethod, note, ct);
        return (payment, sub);
    }

    private async Task<Payment> AddPaymentAsync(
        Subscription sub, decimal amount, string paymentMethod, string? note, CancellationToken ct)
    {
        // Lấy Id trước từ sequence ⇒ mã giao dịch dạng PAY-yyyyMM-{id} (cùng format seed.sql), luôn duy nhất.
        var id  = await paymentRepo.NextIdAsync(ct);
        var now = DateTimeOffset.UtcNow;

        var payment = new Payment
        {
            Id             = id,
            PaymentCode    = $"PAY-{VietnamClock.Now:yyyyMM}-{id:D4}",
            SubscriptionId = sub.Id,
            MemberId       = sub.MemberId,
            Amount         = amount,
            PaymentMethod  = paymentMethod,
            Status         = PaymentStatus.Pending,
            Note           = note,
            CreatedAt      = now,
            UpdatedAt      = now,
        };
        await paymentRepo.AddAsync(payment, ct);
        await RecordEventAsync(payment, null, "CREATED", note, null, ct);
        await unitOfWork.SaveChangesAsync(ct);
        return payment;
    }

    /// <summary>
    /// Còn gói ACTIVE ⇒ bắt đầu ngay sau ngày hết hạn của gói xa nhất; không ⇒ bắt đầu hôm nay.
    /// end = start + duration − 1 (gói 30 ngày từ 01/12 kết thúc 30/12, khớp seed.sql).
    /// </summary>
    private async Task<(DateOnly Start, DateOnly End, long? SourceId)> CalculatePeriodAsync(
        long memberId, MembershipPlan plan, long? excludeSubscriptionId, CancellationToken ct)
    {
        var today  = VietnamClock.Today;
        var latest = await subRepo.GetLatestActiveAsync(memberId, today, excludeSubscriptionId, ct);
        var start  = latest is null ? today : latest.EndDate.AddDays(1);
        return (start, start.AddDays(plan.DurationDays - 1), latest?.Id);
    }

    private async Task<ServiceResult<CheckoutResponse>> BuildCheckoutAsync(
        Payment payment, Subscription sub, MembershipPlan plan, bool isExisting, CancellationToken ct)
    {
        GatewayCheckout checkout;
        try
        {
            checkout = await gateway.CreateCheckoutAsync(new GatewayCheckoutRequest(
                payment.Id, payment.PaymentCode, payment.Amount,
                $"Thanh toan {plan.Code} - {payment.PaymentCode}",
                payment.CreatedAt + PendingTimeout), ct);
        }
        catch (Exception ex) when (ex is PaymentGatewayException or HttpRequestException or TaskCanceledException)
        {
            return Fail<CheckoutResponse>(ErrorCodes.GatewayError,
                $"Không tạo được mã thanh toán, vui lòng thử lại. ({ex.Message})");
        }

        // Cổng thật trả mã link mới ⇒ lưu lại để tra cứu / huỷ; link cũ (khi mở lại đơn) thì huỷ đi.
        if (checkout.GatewayRef is { } newRef && newRef != payment.GatewayRef)
        {
            var oldRef = payment.GatewayRef;
            payment.GatewayRef = newRef;
            payment.UpdatedAt  = DateTimeOffset.UtcNow;
            await unitOfWork.SaveChangesAsync(ct);
            if (oldRef is not null) await gateway.CancelAsync(oldRef, "Tạo lại mã thanh toán.", ct);
        }

        return ServiceResult<CheckoutResponse>.Success(new CheckoutResponse
        {
            PaymentId         = payment.Id,
            PaymentCode       = payment.PaymentCode,
            SubscriptionId    = sub.Id,
            PlanName          = plan.Name,
            Amount            = payment.Amount,
            Status            = payment.Status,
            ExpectedStartDate = sub.StartDate,
            ExpectedEndDate   = sub.EndDate,
            Gateway           = gateway.Name,
            PayUrl            = checkout.PayUrl,
            QrCodeDataUrl     = checkout.QrCodeDataUrl,
            BankTransfer      = checkout.BankTransfer is { } bt
                ? new BankTransferResponse
                {
                    BankName        = bt.BankName,
                    BankBin         = bt.BankBin,
                    AccountNo       = bt.AccountNo,
                    AccountName     = bt.AccountName,
                    Amount          = bt.Amount,
                    TransferContent = bt.TransferContent,
                }
                : null,
            ExpiresAt         = payment.CreatedAt + PendingTimeout,
            IsExistingOrder   = isExisting,
        });
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private async Task<(string Code, string Message)?> ValidateMemberAsync(User? member, CancellationToken ct)
    {
        if (member is null)
            return (ErrorCodes.UserNotFound, "Không tìm thấy hội viên.");

        var withRole = await userRepo.GetByIdWithProfileAsync(member.Id, ct);
        if (withRole?.Role?.Code != RoleCodes.Member)
            return (ErrorCodes.ValidationError, "Tài khoản này không phải hội viên (MEMBER).");
        if (member.Status != UserStatus.Active)
            return (ErrorCodes.AccountInactive, "Tài khoản hội viên đang bị khoá hoặc ngừng hoạt động.");

        return null;
    }

    private static bool IsStaff(string role) =>
        role is RoleCodes.CenterManager or RoleCodes.Receptionist or RoleCodes.Admin;

    private static bool CanAccess(Payment payment, long actorId, string actorRole) =>
        IsStaff(actorRole) || payment.MemberId == actorId;

    private static string AppendNote(string? note, string extra) =>
        string.IsNullOrWhiteSpace(note) ? extra : $"{note} | {extra}";

    /// <summary>"Nguyễn Thảo Vy" → "N***** T*** Vy" (trang cổng là public).</summary>
    private static string MaskName(string fullName)
    {
        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return string.Join(' ', parts.Select((p, i) =>
            i == parts.Length - 1 || p.Length <= 1 ? p : p[0] + new string('*', p.Length - 1)));
    }

    private static ServiceResult<T> Fail<T>(string code, string message) =>
        ServiceResult<T>.Failure(code, message);

    // ── Lịch sử đơn (timeline) ───────────────────────────────────────────────
    private async Task<ServiceResult<PaymentTimelineResponse>> BuildTimelineAsync(Payment payment, CancellationToken ct)
    {
        var events = await paymentEventRepo.GetByPaymentIdAsync(payment.Id, ct);
        return ServiceResult<PaymentTimelineResponse>.Success(new PaymentTimelineResponse
        {
            PaymentId     = payment.Id,
            PaymentCode   = payment.PaymentCode,
            Status        = payment.Status,
            PaymentMethod = payment.PaymentMethod,
            Amount        = payment.Amount,
            MemberId      = payment.MemberId,
            CreatedAt     = payment.CreatedAt,
            Events = events.Select(e => new PaymentEventResponse
            {
                Id             = e.Id,
                PreviousStatus = e.PreviousStatus,
                Status         = e.Status,
                Action         = e.Action,
                Amount         = e.Amount,
                Note           = e.Note,
                ActorId        = e.ActorId,
                CreatedAt      = e.CreatedAt,
            }).ToList(),
        });
    }

    public async Task<ServiceResult<PaymentTimelineResponse>> GetTimelineByIdAsync(
        long paymentId, long actorId, string actorRole, CancellationToken ct = default)
    {
        var payment = await paymentRepo.GetByIdAsync(paymentId, ct);
        if (payment is null) return Fail<PaymentTimelineResponse>(ErrorCodes.PaymentNotFound, "Không tìm thấy giao dịch.");
        if (!CanAccess(payment, actorId, actorRole))
            return Fail<PaymentTimelineResponse>(ErrorCodes.Forbidden, "Bạn không có quyền xem giao dịch này.");
        return await BuildTimelineAsync(payment, ct);
    }

    public async Task<ServiceResult<PaymentTimelineResponse>> GetTimelineByCodeAsync(
        string paymentCode, long actorId, string actorRole, CancellationToken ct = default)
    {
        var payment = await paymentRepo.GetByCodeAsync(paymentCode.Trim(), ct);
        if (payment is null) return Fail<PaymentTimelineResponse>(ErrorCodes.PaymentNotFound, "Không tìm thấy giao dịch theo mã.");
        if (!CanAccess(payment, actorId, actorRole))
            return Fail<PaymentTimelineResponse>(ErrorCodes.Forbidden, "Bạn không có quyền xem giao dịch này.");
        return await BuildTimelineAsync(payment, ct);
    }

    /// <summary>Ghi 1 mốc sự kiện cho đơn (dùng lại SaveChanges của transaction hiện tại).</summary>
    private Task RecordEventAsync(Payment p, string? previousStatus, string action, string? note, long? actorId, CancellationToken ct)
        => paymentEventRepo.AddAsync(new PaymentEvent
        {
            PaymentId      = p.Id,
            PreviousStatus = previousStatus,
            Status         = p.Status,
            Action         = action,
            Amount         = p.Amount,
            Note           = note,
            ActorId        = actorId,
            CreatedAt      = DateTimeOffset.UtcNow,
        }, ct);
}
