using System.Security.Cryptography;
using System.Text.Json;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Memberships.Responses;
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
    PaymentOptions            options,
    IClassBookingRepository   bookingRepo,
    IClassSessionRepository   sessionRepo) : IPaymentService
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
        // Một API cho cả 2 hình thức mua: nâng cấp đi nhánh riêng (thu phần chênh lệch).
        if (request.Mode == SubscriptionPurchaseType.Upgrade)
            return await CheckoutUpgradeAsync(memberId, request.PlanId, ct);

        var plan = await planRepo.GetByIdAsync(request.PlanId, ct);
        if (plan is null)
            return ServiceResult<CheckoutResponse>.Failure(ErrorCodes.PlanNotFound, "Không tìm thấy gói thành viên.");
        if (!plan.IsActive)
            return ServiceResult<CheckoutResponse>.Failure(ErrorCodes.PlanInactive, "Gói thành viên đã ngừng bán.");

        // Đơn cũ có thể đã được chuyển tiền ⇒ xác nhận trước, để bước "thay đơn" bên dưới không huỷ nhầm.
        await SyncPendingWithGatewayAsync(memberId, force: true, ct);

        await using var tx = await unitOfWork.BeginTransactionAsync(ct);

        // Khoá hội viên ⇒ bấm "Thanh toán" 2 lần liên tiếp cũng chỉ tạo 1 đơn.
        var member = await userRepo.GetByIdForUpdateAsync(memberId, ct);
        var memberCheck = await ValidateMemberAsync(member, ct);
        if (memberCheck is not null)
            return ServiceResult<CheckoutResponse>.Failure(memberCheck.Value.Code, memberCheck.Value.Message);

        var now     = DateTimeOffset.UtcNow;
        var pending = await paymentRepo.GetPendingOnlineByMemberIdAsync(memberId, ct);

        // Đã có đơn chờ cho đúng gói này và còn hạn ⇒ trả lại đơn cũ (hiện lại QR), không tạo đơn mới.
        // Đơn nâng cấp không dùng lại ở đây (số tiền là phần chênh lệch) — chọn mua thường thì đơn nâng cấp bị thay thế.
        var reusable = pending.FirstOrDefault(p => p.Subscription.PlanId == plan.Id
                                                && p.Subscription.PurchaseType != SubscriptionPurchaseType.Upgrade
                                                && p.CreatedAt + PendingTimeout > now);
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

    // =========================================================================
    // MEMBER — BÁO GIÁ (GIA HẠN / NÂNG CẤP) & NÂNG CẤP GÓI
    // =========================================================================

    public async Task<ServiceResult<CheckoutPreviewResponse>> PreviewCheckoutAsync(
        long memberId, int planId, CancellationToken ct = default)
    {
        var plan = await planRepo.GetByIdAsync(planId, ct);
        if (plan is null)
            return Fail<CheckoutPreviewResponse>(ErrorCodes.PlanNotFound, "Không tìm thấy gói thành viên.");
        if (!plan.IsActive)
            return Fail<CheckoutPreviewResponse>(ErrorCodes.PlanInactive, "Gói thành viên đã ngừng bán.");

        var (start, end, sourceId) = await CalculatePeriodAsync(memberId, plan, null, ct);
        var after = sourceId is { } sid ? await subRepo.GetByIdAsync(sid, ct) : null;
        var (quote, _, reason) = await QuoteUpgradeAsync(memberId, plan, ct);

        return ServiceResult<CheckoutPreviewResponse>.Success(new CheckoutPreviewResponse
        {
            PlanId   = plan.Id,
            PlanName = plan.Name,
            Price    = plan.Price,
            Renew = new CheckoutPreviewResponse.RenewQuote
            {
                PurchaseType  = sourceId is null ? SubscriptionPurchaseType.New : SubscriptionPurchaseType.Renew,
                StartDate     = start,
                EndDate       = end,
                Amount        = plan.Price,
                AfterPlanName = after?.Plan?.Name,
            },
            Upgrade = quote is null
                ? new CheckoutPreviewResponse.UpgradeQuote { Allowed = false, Reason = reason }
                : new CheckoutPreviewResponse.UpgradeQuote
                {
                    Allowed                 = true,
                    CurrentSubscriptionId   = quote.Current.Id,
                    CurrentPlanName         = quote.CurrentPlan.Name,
                    CurrentRemainingClasses = quote.Current.RemainingClasses,
                    CurrentMaxClasses       = SubscriptionQueue.Terms(quote.Current, quote.CurrentPlan).MaxClasses,
                    CreditAmount            = quote.Credit,
                    AmountDue               = quote.AmountDue,
                    StartDate               = quote.Start,
                    EndDate                 = quote.End,
                    QueuedPackages          = SimulateQueueAfterUpgrade(quote),
                },
        });
    }

    /// <summary>
    /// Tạo đơn nâng cấp: gói mới PENDING_PAYMENT + payment đúng phần chênh lệch.
    /// Gói cũ KHÔNG bị huỷ ở đây — chỉ huỷ khi đơn được thanh toán (ConfirmPaidAsync),
    /// nên khách bỏ dở / đơn quá hạn thì vẫn giữ nguyên gói cũ.
    /// Chênh lệch = 0 ⇒ nâng cấp ngay, không tạo đơn.
    /// </summary>
    public async Task<ServiceResult<UpgradeSubscriptionResult>> CreateUpgradeOrderAsync(
        long memberId, int newPlanId, long actorId, bool buildCheckout, CancellationToken ct = default)
    {
        var plan = await planRepo.GetByIdAsync(newPlanId, ct);
        if (plan is null)
            return Fail<UpgradeSubscriptionResult>(ErrorCodes.PlanNotFound, "Không tìm thấy gói mới.");
        if (!plan.IsActive)
            return Fail<UpgradeSubscriptionResult>(ErrorCodes.PlanInactive, "Gói mới đã ngừng bán.");

        await SyncPendingWithGatewayAsync(memberId, force: true, ct);

        await using var tx = await unitOfWork.BeginTransactionAsync(ct);

        // Khoá hội viên ⇒ bấm "Nâng cấp" 2 lần cũng chỉ tạo 1 đơn.
        var member = await userRepo.GetByIdForUpdateAsync(memberId, ct);
        var memberCheck = await ValidateMemberAsync(member, ct);
        if (memberCheck is not null)
            return Fail<UpgradeSubscriptionResult>(memberCheck.Value.Code, memberCheck.Value.Message);

        var (quote, code, reason) = await QuoteUpgradeAsync(memberId, plan, ct);
        if (quote is null)
            return Fail<UpgradeSubscriptionResult>(code!, reason!);

        var now     = DateTimeOffset.UtcNow;
        var pending = await paymentRepo.GetPendingOnlineByMemberIdAsync(memberId, ct);

        // Đã có đơn nâng cấp y hệt (cùng gói cũ, gói mới, số tiền) còn hạn ⇒ mở lại đơn đó.
        var reusable = pending.FirstOrDefault(p => p.Subscription.PurchaseType == SubscriptionPurchaseType.Upgrade
                                                && p.Subscription.PlanId == plan.Id
                                                && p.Subscription.SourceSubscriptionId == quote.Current.Id
                                                && p.Amount == quote.AmountDue
                                                && p.CreatedAt + PendingTimeout > now);
        if (reusable is not null)
        {
            await tx.CommitAsync(ct);
            return await BuildUpgradeResultAsync(quote, plan, reusable.Subscription, reusable, buildCheckout, isExisting: true, ct);
        }

        foreach (var old in pending)
        {
            var locked = await paymentRepo.GetByIdForUpdateAsync(old.Id, ct);
            if (locked?.Status == PaymentStatus.Pending)
                await MarkFailedAsync(locked, "Thay thế bởi đơn nâng cấp gói.", actorId, "ONLINE_PAYMENT_REPLACED", ct);
        }

        var sub = new Subscription
        {
            MemberId             = memberId,
            PlanId               = plan.Id,
            SourceSubscriptionId = quote.Current.Id,
            PurchaseType         = SubscriptionPurchaseType.Upgrade,
            StartDate            = quote.Start,
            EndDate              = quote.End,
            RemainingClasses     = plan.MaxClasses,
            Status               = SubscriptionStatus.PendingPayment,
            CreatedBy            = actorId,
            CreatedAt            = now,
            UpdatedAt            = now,
        };
        SubscriptionQueue.SnapshotTerms(sub, plan, plan.Price);   // chốt điều kiện gói lúc tạo đơn
        await subRepo.AddAsync(sub, ct);
        await unitOfWork.SaveChangesAsync(ct);

        Payment? payment = null;
        if (quote.AmountDue > 0m)
        {
            payment = await AddPaymentAsync(sub, quote.AmountDue, PaymentMethod.OnlineGateway,
                $"Nâng cấp {quote.CurrentPlan.Name} → {plan.Name}: giá {plan.Price.ToString("N0", ViCulture)}đ − "
                + $"còn lại {quote.Credit.ToString("N0", ViCulture)}đ của gói cũ.", ct);
        }
        else
        {
            // Giá trị gói cũ bù đủ ⇒ không phát sinh thanh toán, nhưng vẫn tạo payment 0đ + hoá đơn
            // để có chứng từ tài chính và lịch sử giao dịch đầy đủ cho hội viên.
            payment = await AddPaymentAsync(sub, 0m, PaymentMethod.Cash,
                $"Nâng cấp {quote.CurrentPlan.Name} → {plan.Name}: giá trị gói cũ bù đủ, không phát sinh thanh toán.", ct);
            var confirmed = await ConfirmPaidAsync(payment, PaymentMethod.Cash, gatewayRef: null, recordedBy: actorId,
                auditAction: "UPGRADE_SUBSCRIPTION", ct);
            if (!confirmed.IsSuccess)
                return Fail<UpgradeSubscriptionResult>(confirmed.ErrorCode!, confirmed.ErrorMessage!);
        }

        // Nâng cấp có thu tiền ⇒ ghi audit tạo đơn (đơn 0đ đã có audit khi xác nhận thanh toán).
        if (quote.AmountDue > 0m)
        {
            await auditLogRepo.LogAsync(actorId, "UPGRADE_ORDER_CREATED",
                nameof(Subscription), sub.Id.ToString(),
                oldValues: JsonSerializer.Serialize(new { OldSubscriptionId = quote.Current.Id, OldPlanId = quote.Current.PlanId, quote.Current.RemainingClasses }),
                newValues: JsonSerializer.Serialize(new
                {
                    sub.Id, sub.PlanId, sub.Status, Credit = quote.Credit, AmountDue = quote.AmountDue,
                    payment?.PaymentCode,
                }),
                ct: ct);
        }

        await tx.CommitAsync(ct);
        return await BuildUpgradeResultAsync(quote, plan, sub,
            quote.AmountDue > 0m ? payment : null, buildCheckout, isExisting: false, ct);
    }

    private async Task<ServiceResult<CheckoutResponse>> CheckoutUpgradeAsync(long memberId, int planId, CancellationToken ct)
    {
        var upgrade = await CreateUpgradeOrderAsync(memberId, planId, memberId, buildCheckout: true, ct);
        if (!upgrade.IsSuccess)
            return Fail<CheckoutResponse>(upgrade.ErrorCode!, upgrade.ErrorMessage!);

        var r = upgrade.Data!;
        if (r.Checkout is not null)
            return ServiceResult<CheckoutResponse>.Success(r.Checkout);

        // Giá trị gói cũ ≥ giá gói mới ⇒ đã nâng cấp ngay, không cần thanh toán.
        return ServiceResult<CheckoutResponse>.Success(new CheckoutResponse
        {
            PaymentId         = 0,
            PaymentCode       = string.Empty,
            SubscriptionId    = r.SubscriptionId,
            PlanName          = r.NewPlanName,
            Amount            = 0m,
            Status            = PaymentStatus.Paid,
            PurchaseType      = SubscriptionPurchaseType.Upgrade,
            CreditAmount      = r.CreditAmount,
            NoPaymentRequired = true,
            ExpectedStartDate = r.StartDate,
            ExpectedEndDate   = r.EndDate,
            Gateway           = gateway.Name,
            QrCodeDataUrl     = string.Empty,
            ExpiresAt         = DateTimeOffset.UtcNow,
            IsExistingOrder   = false,
        });
    }

    private sealed record UpgradeQuoteData(
        Subscription Current, MembershipPlan CurrentPlan, decimal Credit, decimal AmountDue, DateOnly Start, DateOnly End,
        IReadOnlyList<Subscription> MemberSubs);

    /// <summary>
    /// Mô phỏng (trên bản sao, không đụng dữ liệu) hàng đợi sau khi nâng cấp: gói cũ huỷ, gói mới chạy
    /// từ hôm nay ⇒ các gói gia hạn trước được xếp lại ngày đúng như <see cref="ApplyUpgradeAsync"/> sẽ làm.
    /// </summary>
    private static List<CheckoutPreviewResponse.QueuedPackageShift> SimulateQueueAfterUpgrade(UpgradeQuoteData quote)
    {
        var today  = VietnamClock.Today;
        var copies = quote.MemberSubs
            .Where(s => s.Id != quote.Current.Id)
            .Select(s => new Subscription
            {
                Id = s.Id, MemberId = s.MemberId, PlanId = s.PlanId, Plan = s.Plan, Status = s.Status,
                PurchaseType = s.PurchaseType, StartDate = s.StartDate, EndDate = s.EndDate, RemainingClasses = s.RemainingClasses,
            })
            .ToList();
        copies.Add(new Subscription { Id = 0, Status = SubscriptionStatus.Active, StartDate = quote.Start, EndDate = quote.End });

        var queued = SubscriptionQueue.Queued(quote.MemberSubs.Where(s => s.Id != quote.Current.Id), today)
            .ToDictionary(s => s.Id, s => (s.StartDate, s.EndDate));
        SubscriptionQueue.Rechain(copies, today);

        return copies
            .Where(c => queued.ContainsKey(c.Id))
            .OrderBy(c => c.StartDate)
            .Select(c => new CheckoutPreviewResponse.QueuedPackageShift
            {
                SubscriptionId   = c.Id,
                PlanName         = c.Plan?.Name ?? string.Empty,
                RemainingClasses = c.RemainingClasses,
                StartDate        = queued[c.Id].StartDate,
                EndDate          = queued[c.Id].EndDate,
                NewStartDate     = c.StartDate,
                NewEndDate       = c.EndDate,
            })
            .ToList();
    }

    /// <summary>Tính giá nâng cấp lên <paramref name="newPlan"/> từ gói ĐANG DÙNG (không phải gói xếp hàng).</summary>
    private async Task<(UpgradeQuoteData? Quote, string? Code, string? Reason)> QuoteUpgradeAsync(
        long memberId, MembershipPlan newPlan, CancellationToken ct)
    {
        var today   = VietnamClock.Today;
        var subs    = await subRepo.GetByMemberIdAsync(memberId, ct);
        var current = SubscriptionQueue.PickInUse(subs, today);

        if (current is null)
        {
            var usedUp = subs.Any(s => s.Status == SubscriptionStatus.Active
                                    && SubscriptionQueue.CoversToday(s, today)
                                    && !SubscriptionQueue.HasClassesLeft(s));
            return (null, ErrorCodes.NoActiveSubscription, usedUp
                ? "Gói hiện tại đã hết buổi nên không còn giá trị để nâng cấp — hãy chọn Gia hạn: gói mới dùng được ngay khi bạn đặt lớp."
                : "Bạn chưa có gói đang dùng để nâng cấp.");
        }

        var currentPlan = current.Plan ?? (await planRepo.GetByIdAsync(current.PlanId, ct))!;
        if (current.PlanId == newPlan.Id)
            return (null, ErrorCodes.SubscriptionUpgradeIneligible,
                "Đây là gói bạn đang dùng — chọn Gia hạn để cộng thêm thời hạn.");
        if (newPlan.Price <= SubscriptionQueue.Terms(current, currentPlan).Price)
            return (null, ErrorCodes.SubscriptionUpgradeIneligible,
                $"Chỉ nâng cấp lên gói giá cao hơn gói {currentPlan.Name}. Gói thấp hơn được xếp nối tiếp (gia hạn) sau gói hiện tại.");

        var bookedAhead = (await bookingRepo.GetUpcomingBookedBySubscriptionAsync(current.Id, DateTimeOffset.UtcNow, ct)).Count;

        // Các buổi đã đặt trước được chuyển sang gói mới ⇒ không thể nhiều hơn tổng số buổi của gói mới.
        if (newPlan.MaxClasses is { } newMax && bookedAhead > newMax)
            return (null, ErrorCodes.SubscriptionUpgradeIneligible,
                $"Bạn đang có {bookedAhead} buổi đã đặt trước, nhiều hơn {newMax} buổi của gói {newPlan.Name}. "
                + "Hãy huỷ bớt buổi đã đặt trước khi nâng cấp.");

        var credit = SubscriptionQueue.UpgradeCredit(current, currentPlan, today, bookedAhead);
        var due    = Math.Max(0m, newPlan.Price - credit);
        return (new UpgradeQuoteData(current, currentPlan, credit, due, today, today.AddDays(newPlan.DurationDays - 1), subs), null, null);
    }

    /// <summary>
    /// Áp dụng nâng cấp: gói mới chạy từ hôm nay, huỷ gói cũ, xếp lại hàng đợi phía sau.
    /// Yêu cầu: trong transaction, member đã khoá.
    /// </summary>
    private async Task ApplyUpgradeAsync(Subscription sub, MembershipPlan plan, CancellationToken ct)
    {
        var today = VietnamClock.Today;
        if (sub.PlanPrice is null) SubscriptionQueue.SnapshotTerms(sub, plan, plan.Price);   // đơn cũ chưa chốt điều kiện
        var (_, maxClasses, durationDays) = SubscriptionQueue.Terms(sub, plan);
        sub.StartDate        = today;
        sub.EndDate          = today.AddDays(durationDays - 1);
        sub.RemainingClasses = maxClasses;
        sub.Status           = SubscriptionStatus.Active;
        sub.UpdatedAt        = DateTimeOffset.UtcNow;

        if (sub.SourceSubscriptionId is { } oldId)
        {
            // Buổi đã đặt (chưa học) trên gói cũ chuyển sang gói mới — nếu không, huỷ các buổi này sẽ trả lượt
            // về gói cũ đã huỷ và hội viên mất lượt. Mỗi buổi chuyển sang trừ 1 lượt của gói mới.
            // Chặn biên: nếu (do đặt thêm trong lúc chờ thanh toán) số buổi vượt quá gói mới thì huỷ phần vượt.
            var moved = 0;
            var cap   = sub.RemainingClasses;   // null = gói không giới hạn buổi
            foreach (var b in await bookingRepo.GetUpcomingBookedBySubscriptionAsync(oldId, sub.UpdatedAt, ct))
            {
                if (cap is null || moved < cap.Value)
                {
                    b.SubscriptionId = sub.Id;
                    moved++;
                    continue;
                }

                var session = await sessionRepo.GetByIdForUpdateAsync(b.SessionId, ct);
                b.Status       = BookingStatus.Cancelled;
                b.CancelledAt  = sub.UpdatedAt;
                b.CancelReason = "Vượt số buổi của gói mới khi nâng cấp.";
                if (session is not null)
                {
                    session.EnrolledCount = Math.Max(0, session.EnrolledCount - 1);
                    session.UpdatedAt     = sub.UpdatedAt;
                }
            }
            if (sub.RemainingClasses.HasValue)
                sub.RemainingClasses = Math.Max(0, sub.RemainingClasses.Value - moved);

            var old = await subRepo.GetByIdForUpdateAsync(oldId, ct);
            if (old is not null && old.Status is SubscriptionStatus.Active or SubscriptionStatus.Frozen)
            {
                old.Status    = SubscriptionStatus.Cancelled;
                old.UpdatedAt = sub.UpdatedAt;
            }
        }

        // Gói gia hạn đã xếp sau gói cũ ⇒ dời ra sau gói vừa nâng cấp (không chồng ngày, không hở ngày).
        SubscriptionQueue.Rechain(await subRepo.GetByMemberIdAsync(sub.MemberId, ct), today);
    }

    private async Task<ServiceResult<UpgradeSubscriptionResult>> BuildUpgradeResultAsync(
        UpgradeQuoteData quote, MembershipPlan plan, Subscription sub, Payment? payment,
        bool buildCheckout, bool isExisting, CancellationToken ct)
    {
        CheckoutResponse? checkout = null;
        if (payment is not null && buildCheckout)
        {
            var built = await BuildCheckoutAsync(payment, sub, plan, isExisting, ct);
            if (!built.IsSuccess)
                return Fail<UpgradeSubscriptionResult>(built.ErrorCode!, built.ErrorMessage!);
            checkout = built.Data;
        }

        var oldTerms = SubscriptionQueue.Terms(quote.Current, quote.CurrentPlan);
        var maxOld   = oldTerms.MaxClasses;
        return ServiceResult<UpgradeSubscriptionResult>.Success(new UpgradeSubscriptionResult
        {
            SubscriptionId      = sub.Id,
            MemberId            = sub.MemberId,
            MemberName          = quote.Current.Member?.FullName ?? string.Empty,
            OldPlanId           = quote.CurrentPlan.Id,
            OldPlanName         = quote.CurrentPlan.Name,
            OldMaxClasses       = maxOld,
            OldRemainingClasses = quote.Current.RemainingClasses,
            OldUsedClasses      = maxOld is { } m && quote.Current.RemainingClasses is { } r ? Math.Max(0, m - r) : 0,
            OldPrice            = oldTerms.Price,
            CreditAmount        = quote.Credit,
            NewPlanId           = plan.Id,
            NewPlanName         = plan.Name,
            NewMaxClasses       = plan.MaxClasses,
            NewPrice            = plan.Price,
            AmountDue           = quote.AmountDue,
            StartDate           = sub.StartDate,
            EndDate             = sub.EndDate,
            Status              = sub.Status,
            PaymentId           = payment?.Id,
            Checkout            = checkout,
        });
    }

    public async Task<ServiceResult<PagedResult<PaymentResponse>>> GetMyPaymentsAsync(
        long memberId, PaymentFilterQuery query, CancellationToken ct = default)
    {
        await SyncPendingWithGatewayAsync(memberId, force: false, ct);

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

        // Đơn có thể đang có mã QR online: hỏi cổng trước, khách đã chuyển khoản thì ghi nhận khoản đó
        // (đơn thành PAID ⇒ bước dưới báo trạng thái), tránh thu thêm tiền mặt lần nữa.
        await SyncPendingWithGatewayAsync(memberId, force: true, ct);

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
                payment = await AddPaymentAsync(sub, SubscriptionQueue.Terms(sub, subPlan).Price, request.PaymentMethod, null, ct);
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

        // Đơn online (có link QR) được thu tại quầy ⇒ phải khoá link, nếu không khách vẫn chuyển khoản được lần nữa.
        var openLink = payment.PaymentMethod == PaymentMethod.OnlineGateway
                       && request.PaymentMethod != PaymentMethod.OnlineGateway
            ? payment.GatewayRef : null;

        var confirm = await ConfirmPaidAsync(payment, request.PaymentMethod, request.GatewayRef,
            recordedBy, "COUNTER_PAYMENT_CONFIRMED", ct);
        if (!confirm.IsSuccess)
            return Fail<CounterPaymentResponse>(confirm.ErrorCode!, confirm.ErrorMessage!);

        await tx.CommitAsync(ct);

        if (openLink is not null)
        {
            try { await gateway.CancelAsync(openLink, "Đã thu tiền tại quầy.", ct); }
            catch (Exception) { /* khách vẫn chuyển vào link cũ ⇒ webhook báo Quản lý xử lý hoàn tiền */ }
        }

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
    private async Task<bool> TrySyncWithGatewayAsync(Payment payment, CancellationToken ct, bool force = false)
    {
        if (!gateway.SupportsStatusQuery || payment.Status != PaymentStatus.Pending
            || payment.PaymentMethod != PaymentMethod.OnlineGateway || string.IsNullOrEmpty(payment.GatewayRef))
        {
            if (payment.GatewayRef is not null) LastGatewaySync.TryRemove(payment.GatewayRef, out _);
            return false;
        }

        var now = DateTimeOffset.UtcNow;
        if (!force && LastGatewaySync.TryGetValue(payment.GatewayRef, out var last) && now - last < TimeSpan.FromSeconds(4)) return false;
        LastGatewaySync[payment.GatewayRef] = now;

        var status = await gateway.GetStatusAsync(payment.GatewayRef, ct);
        // Link do chính hệ thống tạo với đúng số tiền của đơn ⇒ cổng báo PAID là đã đủ tiền.
        if (status is not { IsPaid: true }) return false;

        var result = await ProcessGatewayResultAsync(payment.Id, payment.MemberId, success: true, payment.GatewayRef,
            $"{gateway.Name}: xác nhận qua tra cứu trạng thái.", ct);
        return result.IsSuccess;
    }

    /// <summary>
    /// Hỏi cổng mọi đơn online đang chờ của hội viên — để đơn đã chuyển tiền được xác nhận dù hội viên
    /// đã rời màn hình QR (localhost không nhận được webhook). Lỗi mạng tới cổng thì bỏ qua (không chặn màn hình).
    /// Gọi NGOÀI transaction (mỗi lần xác nhận tự mở transaction riêng).
    /// </summary>
    private async Task SyncPendingWithGatewayAsync(long memberId, bool force, CancellationToken ct)
    {
        if (!gateway.SupportsStatusQuery) return;
        foreach (var p in await paymentRepo.GetPendingOnlineByMemberIdAsync(memberId, ct))
        {
            try { await TrySyncWithGatewayAsync(p, ct, force); }
            catch (Exception ex) when (ex is PaymentGatewayException or HttpRequestException or TaskCanceledException) { }
        }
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

        // Cổng thật: khách có thể đã chuyển tiền mà hệ thống chưa biết ⇒ hỏi cổng TRƯỚC khi huỷ.
        try
        {
            if (await TrySyncWithGatewayAsync(found, ct, force: true))
                return Fail<PaymentResponse>(ErrorCodes.PaymentStatusConflict,
                    "Đơn này đã được thanh toán (cổng xác nhận đã nhận tiền) nên không huỷ được — gói đã được kích hoạt.");
        }
        catch (Exception ex) when (ex is PaymentGatewayException or HttpRequestException or TaskCanceledException)
        {
            return Fail<PaymentResponse>(ErrorCodes.GatewayError,
                "Chưa kiểm tra được trạng thái thanh toán với cổng nên chưa huỷ đơn. Vui lòng thử lại sau ít phút.");
        }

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

    public async Task<ServiceResult<RefundPreviewResponse>> PreviewRefundAsync(
        long paymentId, CancellationToken ct = default)
    {
        var payment = await paymentRepo.GetByIdWithDetailsAsync(paymentId, ct);
        if (payment is null)
            return Fail<RefundPreviewResponse>(ErrorCodes.PaymentNotFound, "Không tìm thấy giao dịch.");
        if (payment.Status != PaymentStatus.Paid)
            return Fail<RefundPreviewResponse>(ErrorCodes.PaymentStatusConflict,
                $"Chỉ hoàn tiền được giao dịch đã thanh toán (hiện tại: {payment.Status}).");

        var plan = await PlanRefundAsync(payment, ct);
        return ServiceResult<RefundPreviewResponse>.Success(new RefundPreviewResponse
        {
            PaymentId          = payment.Id,
            PaymentCode        = payment.PaymentCode,
            Amount             = payment.Amount,
            SubscriptionId     = plan.Sub.Id,
            PlanName           = plan.Sub.Plan?.Name ?? string.Empty,
            SubscriptionStatus = plan.Sub.Status,
            WillCancelSubscription = IsLive(plan.Sub),
            BlockedReason      = plan.BlockReason,
            PlanPrice             = plan.Quote.PlanPrice,
            MaxClasses            = plan.Quote.MaxClasses,
            UnusedClasses         = plan.Quote.UnusedClasses,
            DurationDays          = plan.Quote.DurationDays,
            RemainingDays         = plan.Quote.RemainingDays,
            UnusedValue           = plan.Quote.UnusedValue,
            RestoredCredit        = plan.Quote.RestoredCredit,
            SuggestedRefundAmount = plan.Quote.Suggested,
            CancelledBookings  = plan.Bookings.Select(b => new RefundPreviewResponse.BookingItem
            {
                BookingId = b.Id,
                SessionId = b.SessionId,
                ClassName = b.Session?.Class?.Name ?? string.Empty,
                StartTime = b.Session?.StartTime ?? default,
            }).ToList(),
            RestoredPlanName         = plan.Restore?.Plan?.Name,
            RestoredStatus           = plan.Restore is null ? null : RestoredStatus(plan.Restore, VietnamClock.Today),
            RestoredRemainingClasses = plan.Restore?.RemainingClasses,
            RestoredEndDate          = plan.Restore?.EndDate,
        });
    }

    /// <summary>
    /// Hoàn tiền: huỷ gói (kể cả đang tạm ngưng), huỷ các buổi đã đặt chưa diễn ra của gói,
    /// hoàn tiền đơn nâng cấp thì khôi phục gói cũ, rồi dồn lại hàng đợi gói — tất cả trong 1 transaction.
    /// Thứ tự khoá: member → payment → booking → session → subscription (khớp đặt chỗ / huỷ đặt chỗ).
    /// </summary>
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

        var plan = await PlanRefundAsync(payment, ct);
        if (plan.BlockReason is not null)
            return Fail<PaymentResponse>(ErrorCodes.SubscriptionStatusConflict, plan.BlockReason);

        // Số tiền hoàn: mặc định theo phần gói chưa dùng; Quản lý được chỉnh trong khoảng [0, số đã thanh toán].
        var refundAmount = Math.Round(request.Amount ?? plan.Quote.Suggested, 0, MidpointRounding.AwayFromZero);
        if (refundAmount < 0 || refundAmount > payment.Amount)
            return Fail<PaymentResponse>(ErrorCodes.ValidationError,
                $"Số tiền hoàn phải từ 0 đến {payment.Amount.ToString("N0", ViCulture)}đ (số đã thanh toán).");

        var now    = DateTimeOffset.UtcNow;
        var today  = VietnamClock.Today;
        var reason = request.Reason.Trim();

        // 1. Huỷ các buổi đã đặt chưa diễn ra của gói (gói bị huỷ nên không hoàn lượt).
        //    Riêng đơn NÂNG CẤP bị hoàn: buổi đặt TRƯỚC lúc nâng cấp vốn thuộc gói cũ ⇒ chuyển trả về gói cũ
        //    (gói cũ được khôi phục với đúng trạng thái cũ), không huỷ oan.
        var restoreId     = plan.Restore?.Id;
        var restoreMoment = plan.Restore?.UpdatedAt;
        var willRestore   = plan.Restore is not null && IsLive(plan.Sub);
        var movedBack     = 0;
        var cancelledBookings = new List<ClassBooking>();
        foreach (var candidate in plan.Bookings)
        {
            var booking = await bookingRepo.GetByIdForUpdateAsync(candidate.Id, ct);
            if (booking is null || booking.Status != BookingStatus.Booked) continue;

            if (willRestore && restoreId is { } rid && restoreMoment is { } moment && booking.BookedAt < moment)
            {
                booking.SubscriptionId = rid;
                movedBack++;
                continue;
            }

            var session = await sessionRepo.GetByIdForUpdateAsync(booking.SessionId, ct);
            if (session is null || session.StartTime <= now) continue;

            var cancelText = $"Hoàn tiền gói: {reason}";
            booking.Status       = BookingStatus.Cancelled;
            booking.CancelledAt  = now;
            booking.CancelReason = cancelText.Length > 255 ? cancelText[..255] : cancelText;
            session.EnrolledCount = Math.Max(0, session.EnrolledCount - 1);
            session.UpdatedAt     = now;
            cancelledBookings.Add(booking);
        }

        // 2. Huỷ gói (ACTIVE / FROZEN / PENDING_PAYMENT)
        var sub = (await subRepo.GetByIdForUpdateAsync(payment.SubscriptionId, ct))!;
        var oldSubStatus = sub.Status;
        if (IsLive(sub))
        {
            sub.Status       = SubscriptionStatus.Cancelled;
            sub.FrozenAt     = null;
            sub.FrozenUntil  = null;
            sub.UpdatedAt    = now;
        }

        // 3. Hoàn tiền đơn nâng cấp ⇒ khôi phục gói cũ (đã bị huỷ lúc nâng cấp, số buổi & hạn vẫn giữ nguyên)
        Subscription? restored = null;
        if (plan.Restore is not null && oldSubStatus is not (SubscriptionStatus.Cancelled or SubscriptionStatus.Expired))
        {
            var old = await subRepo.GetByIdForUpdateAsync(plan.Restore.Id, ct);
            if (old is not null && old.Status == SubscriptionStatus.Cancelled)
            {
                old.Status    = RestoredStatus(old, today);
                old.UpdatedAt = now;
                restored = old;
            }
        }

        // 4. Dồn lại hàng đợi: gói gia hạn xếp sau gói bị huỷ được kéo lên, không để hở ngày
        var shifted = SubscriptionQueue.Rechain(await subRepo.GetByMemberIdAsync(payment.MemberId, ct), today);

        var refundText = refundAmount.ToString("N0", ViCulture);
        payment.Status         = PaymentStatus.Refunded;
        payment.RefundedAmount = refundAmount;
        payment.Note           = AppendNote(payment.Note, $"Hoàn tiền {refundText}đ: {reason}");
        payment.UpdatedAt      = now;

        await RecordEventAsync(payment, PaymentStatus.Paid, "REFUNDED", reason, actorId, ct, amount: refundAmount);

        var planName = sub.Plan?.Name ?? (await planRepo.GetByIdAsync(sub.PlanId, ct))?.Name ?? "gói tập";
        var message = refundAmount == payment.Amount
            ? $"Giao dịch {payment.PaymentCode} ({refundText}đ) đã được hoàn tiền toàn bộ. Gói {planName} đã bị huỷ."
            : $"Giao dịch {payment.PaymentCode} ({payment.Amount.ToString("N0", ViCulture)}đ) đã được hoàn {refundText}đ "
              + $"(theo phần gói chưa sử dụng). Gói {planName} đã bị huỷ.";
        if (cancelledBookings.Count > 0)
            message += $"\n{cancelledBookings.Count} buổi học đã đặt của gói này đã được huỷ.";
        if (movedBack > 0)
            message += $"\n{movedBack} buổi học đã đặt trước đó được chuyển lại về gói cũ.";
        if (restored is not null)
            message += $"\nGói {restored.Plan?.Name ?? "trước đó"} của bạn đã được khôi phục"
                + (restored.RemainingClasses is { } left ? $" (còn {left} buổi)" : "") + ".";
        message += $"\nLý do: {reason}";
        await notificationRepo.AddAsync(new Notification
        {
            UserId     = payment.MemberId,
            CreatedBy  = actorId,
            Title      = "Đã hoàn tiền gói tập",
            Message    = message,
            Type       = NotificationType.General,
            RelatedUrl = "/app/plans",
            IsRead     = false,
            CreatedAt  = now,
        }, ct);

        await unitOfWork.SaveChangesAsync(ct);
        await auditLogRepo.LogAsync(actorId, "PAYMENT_REFUNDED", nameof(Payment), payment.Id.ToString(),
            oldValues: JsonSerializer.Serialize(new { Status = PaymentStatus.Paid, SubscriptionStatus = oldSubStatus }),
            newValues: JsonSerializer.Serialize(new
            {
                payment.Status,
                payment.RefundedAmount,
                SuggestedRefundAmount = plan.Quote.Suggested,
                SubscriptionStatus    = sub.Status,
                Reason                = reason,
                CancelledBookingIds   = cancelledBookings.Select(b => b.Id),
                RestoredSubscription  = restored is null ? null : new { restored.Id, restored.Status },
                ShiftedSubscriptions  = shifted.Select(x => new { x.Sub.Id, OldStart = x.OldStart.ToString("yyyy-MM-dd"), NewStart = x.Sub.StartDate.ToString("yyyy-MM-dd") }),
            }),
            ct: ct);

        await tx.CommitAsync(ct);
        return ServiceResult<PaymentResponse>.Success(
            PaymentMapper.ToResponse((await paymentRepo.GetByIdWithDetailsAsync(paymentId, ct))!));
    }

    private sealed record RefundPlan(
        Subscription Sub, Subscription? Restore, IReadOnlyList<ClassBooking> Bookings, string? BlockReason,
        RefundQuote Quote);

    /// <summary>Đề xuất số tiền hoàn theo phần gói chưa dùng (xem <see cref="QuoteRefundAsync"/>).</summary>
    private sealed record RefundQuote(
        decimal PlanPrice, int? MaxClasses, int? UnusedClasses, int DurationDays, int? RemainingDays,
        decimal UnusedValue, decimal RestoredCredit, decimal Suggested)
    {
        public static readonly RefundQuote None = new(0m, null, null, 0, null, 0m, 0m, 0m);
    }

    /// <summary>Gói còn hiệu lực về mặt quyền lợi (chưa huỷ / hết hạn).</summary>
    private static bool IsLive(Subscription s) =>
        s.Status is SubscriptionStatus.Active or SubscriptionStatus.Frozen or SubscriptionStatus.PendingPayment;

    /// <summary>Trạng thái khi khôi phục gói cũ: đang tạm ngưng thì giữ tạm ngưng, còn hạn ⇒ ACTIVE, quá hạn ⇒ EXPIRED.</summary>
    private static string RestoredStatus(Subscription old, DateOnly today) =>
        old.FrozenAt is not null ? SubscriptionStatus.Frozen
        : old.EndDate >= today   ? SubscriptionStatus.Active
        : SubscriptionStatus.Expired;

    /// <summary>Xác định những gì sẽ thay đổi khi hoàn tiền (dùng chung cho xem trước và hoàn tiền thật).</summary>
    private async Task<RefundPlan> PlanRefundAsync(Payment payment, CancellationToken ct)
    {
        var subs = await subRepo.GetByMemberIdAsync(payment.MemberId, ct);
        var sub  = subs.FirstOrDefault(s => s.Id == payment.SubscriptionId)
                   ?? (await subRepo.GetByIdAsync(payment.SubscriptionId, ct))!;

        // Gói đã được nâng cấp sang gói khác: giá trị gói này đã được trừ vào đơn nâng cấp ⇒ không hoàn riêng.
        // Xét mọi đơn nâng cấp ĐÃ THANH TOÁN và CHƯA HOÀN, bất kể gói nâng cấp nay đang dùng, đã hết hạn
        // hay đã bị huỷ do nâng cấp tiếp (A → B → C). Đơn nâng cấp tạo rồi bỏ (không trả tiền) không chặn.
        Subscription? upgradedTo = null;
        foreach (var s in subs.Where(s => s.SourceSubscriptionId == sub.Id
                                       && s.PurchaseType == SubscriptionPurchaseType.Upgrade))
        {
            if (await paymentRepo.HasPaidForSubscriptionAsync(s.Id, ct)) { upgradedTo = s; break; }
        }
        if (upgradedTo is not null)
            return new RefundPlan(sub, null, [],
                $"Gói này đã được nâng cấp sang gói {upgradedTo.Plan?.Name ?? "khác"} (phần còn lại đã trừ vào đơn nâng cấp). "
                + "Hãy hoàn tiền đơn nâng cấp trước.", RefundQuote.None);

        Subscription? restore = null;
        if (sub.PurchaseType == SubscriptionPurchaseType.Upgrade && IsLive(sub) && sub.SourceSubscriptionId is { } oldId)
        {
            var old = subs.FirstOrDefault(s => s.Id == oldId);
            if (old is { Status: SubscriptionStatus.Cancelled }
                && !await paymentRepo.HasRefundedForSubscriptionAsync(old.Id, ct))
                restore = old;
        }

        var bookings = IsLive(sub)
            ? await bookingRepo.GetUpcomingBookedBySubscriptionAsync(sub.Id, DateTimeOffset.UtcNow, ct)
            : [];
        var quote = await QuoteRefundAsync(payment, sub, restore is not null, bookings.Count, ct);
        return new RefundPlan(sub, restore, bookings, null, quote);
    }

    /// <summary>
    /// Số tiền đề xuất hoàn = giá trị phần gói chưa dùng, tính giống khi nâng cấp (<see cref="SubscriptionQueue.UpgradeCredit"/>):
    /// gói giới hạn buổi theo số buổi còn lại (gồm buổi đã đặt sắp bị huỷ), gói không giới hạn theo số ngày còn lại;
    /// theo giá lúc mua. Gói đã hết hạn / đã huỷ ⇒ 0.
    /// Đơn nâng cấp mà gói cũ được khôi phục: phần gói cũ đã trừ vào đơn được trả lại bằng chính gói cũ nên không hoàn
    /// thành tiền lần nữa. Kết quả luôn trong khoảng [0, số đã thanh toán].
    /// </summary>
    private async Task<RefundQuote> QuoteRefundAsync(
        Payment payment, Subscription sub, bool restoresOldPackage, int bookedAhead, CancellationToken ct)
    {
        var plan = sub.Plan ?? await planRepo.GetByIdAsync(sub.PlanId, ct);
        if (plan is null) return RefundQuote.None with { Suggested = payment.Amount };

        var (price, maxClasses, durationDays) = SubscriptionQueue.Terms(sub, plan);
        var today = VietnamClock.Today;
        var live  = IsLive(sub);

        int? unusedClasses = maxClasses is > 0
            ? (live ? Math.Min((sub.RemainingClasses ?? 0) + bookedAhead, maxClasses.Value) : 0)
            : null;
        int? remainingDays = maxClasses is null
            ? (live ? Math.Clamp(sub.EndDate.DayNumber - today.DayNumber + 1, 0, durationDays) : 0)
            : null;
        var unusedValue = live ? SubscriptionQueue.UpgradeCredit(sub, plan, today, bookedAhead) : 0m;

        var restoredCredit = restoresOldPackage && sub.PurchaseType == SubscriptionPurchaseType.Upgrade
            ? Math.Max(0m, price - payment.Amount)
            : 0m;
        var suggested = Math.Clamp(unusedValue - restoredCredit, 0m, payment.Amount);

        return new RefundQuote(price, maxClasses, unusedClasses, durationDays, remainingDays,
            unusedValue, restoredCredit, suggested);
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
        if (found is null || found.GatewayRef != gatewayRef)
            return ServiceResult<bool>.Success(false);

        var amount    = data.TryGetProperty("amount", out var a) && a.TryGetDecimal(out var v) ? v : 0m;
        var reference = Str(data, "reference");

        // Đơn của DB này nhưng đã thu bằng hình thức khác (tiền mặt / chuyển khoản tại quầy) mà khách vẫn
        // chuyển khoản vào mã QR cũ ⇒ khách trả 2 lần: không kích hoạt gì thêm, báo Quản lý hoàn lại khoản thừa.
        if (found.PaymentMethod != PaymentMethod.OnlineGateway)
        {
            if ((await paymentEventRepo.GetByPaymentIdAsync(found.Id, ct)).Any(e => e.Action == "PAID_NOT_APPLIED"
                    && e.Note != null && reference != null && e.Note.Contains(reference)))
                return ServiceResult<bool>.Success(false);   // payOS gửi lặp webhook ⇒ chỉ báo 1 lần
            const string reason = "Đơn đã được thu tại quầy trước đó, khách lại chuyển khoản vào mã QR cũ (trả 2 lần).";
            await auditLogRepo.LogAsync(null, "PAYOS_PAID_NOT_APPLIED", nameof(Payment), found.Id.ToString(),
                newValues: JsonSerializer.Serialize(new { orderCode, amount, expected = found.Amount, reference, reason }),
                ct: ct);
            await AlertPaidNotAppliedAsync(found.Id, amount, reference, reason, ct);
            return ServiceResult<bool>.Success(false);
        }

        ServiceResult<PaymentResponse>? result = null;
        if (amount >= found.Amount)
            result = await ProcessGatewayResultAsync(found.Id, found.MemberId, success: true, gatewayRef,
                $"payOS: mã GD ngân hàng {reference}.", ct);

        // Tiền đã vào tài khoản nhưng không kích hoạt được (thiếu tiền / đơn đã huỷ / quá hạn)
        // ⇒ ghi audit để quản lý xử lý tay (kích hoạt hoặc hoàn tiền).
        if (result is not { IsSuccess: true })
        {
            var reason = result?.ErrorMessage ?? "Số tiền nhận được nhỏ hơn số tiền đơn.";
            await auditLogRepo.LogAsync(null, "PAYOS_PAID_NOT_APPLIED", nameof(Payment), found.Id.ToString(),
                newValues: JsonSerializer.Serialize(new
                {
                    orderCode, amount, expected = found.Amount, reference, reason,
                }),
                ct: ct);
            await AlertPaidNotAppliedAsync(found.Id, amount, reference, reason, ct);
        }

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

    public async Task<int> ExpireEndedSubscriptionsAsync(CancellationToken ct = default)
    {
        // Chuyển buổi dư sang gói sau TRƯỚC khi đánh dấu EXPIRED.
        await CarryOverLeftoverClassesAsync(ct);

        var today = VietnamClock.Today;
        await using var tx = await unitOfWork.BeginTransactionAsync(ct);

        // Lấy danh sách trước, đổi trạng thái rồi mới báo — gói đã EXPIRED sẽ không bị báo lặp ở vòng sau.
        var ending  = await subRepo.GetEndedActiveAsync(today, ct);
        var expired = await subRepo.ExpireEndedAsync(today, ct);

        if (ending.Count > 0)
        {
            var now = DateTimeOffset.UtcNow;
            foreach (var sub in ending)
            {
                await notificationRepo.AddAsync(new Notification
                {
                    UserId     = sub.MemberId,
                    Title      = "Gói tập đã hết hạn",
                    Message    = $"Gói {sub.Plan?.Name ?? "tập"} của bạn đã hết hạn ngày {sub.EndDate:dd/MM/yyyy}. "
                               + "Gia hạn để tiếp tục đặt lớp và sử dụng dịch vụ.",
                    Type       = NotificationType.General,
                    RelatedUrl = "/app/plans",
                    IsRead     = false,
                    CreatedAt  = now,
                }, ct);
            }
            await notificationRepo.SaveChangesAsync(ct);
        }

        await tx.CommitAsync(ct);
        return expired;
    }

    /// <summary>
    /// Gói hết hạn mà còn buổi ⇒ chuyển buổi dư sang gói kế tiếp nếu:
    /// - gói kế tiếp đã thanh toán và được mua TRƯỚC khi gói cũ hết hạn (gia hạn liên tục),
    /// - cả hai gói đều giới hạn buổi,
    /// - tối đa <see cref="SubscriptionRules.CarryOverMaxRatio"/> × số buổi của gói sau,
    /// - chỉ chuyển 1 lần: buổi đã nhận từ gói trước không chuyển tiếp (coi như được dùng trước).
    /// Trả về tổng số buổi đã chuyển.
    /// </summary>
    private async Task<int> CarryOverLeftoverClassesAsync(CancellationToken ct)
    {
        var today = VietnamClock.Today;
        var ended = await subRepo.GetEndedWithRemainingClassesAsync(today, ct);
        var moved = 0;

        foreach (var memberId in ended.Select(s => s.MemberId).Distinct())
        {
            await using var tx = await unitOfWork.BeginTransactionAsync(ct);
            await userRepo.GetByIdForUpdateAsync(memberId, ct);
            var subs = await subRepo.GetByMemberIdAsync(memberId, ct);
            var now  = DateTimeOffset.UtcNow;

            foreach (var old in subs.Where(s => s.Status == SubscriptionStatus.Active && s.EndDate < today && s.RemainingClasses > 0)
                                    .OrderBy(s => s.EndDate).ToList())
            {
                var next = subs
                    .Where(s => s.Id != old.Id
                             && s.Status == SubscriptionStatus.Active
                             && s.EndDate >= today
                             && s.StartDate > old.StartDate
                             && s.StartDate <= old.EndDate.AddDays(1)
                             && s.RemainingClasses.HasValue
                             && s.Plan is not null && SubscriptionQueue.Terms(s, s.Plan).MaxClasses is > 0
                             && DateOnly.FromDateTime(s.CreatedAt.ToOffset(VietnamClock.Offset).DateTime) <= old.EndDate)
                    .OrderBy(s => s.StartDate).ThenBy(s => s.Id)
                    .FirstOrDefault();
                if (next is null) continue;

                var oldMax = old.Plan is null ? 0 : SubscriptionQueue.Terms(old, old.Plan).MaxClasses ?? 0;
                var own    = Math.Min(old.RemainingClasses!.Value, oldMax);
                var cap    = (int)Math.Floor(SubscriptionQueue.Terms(next, next.Plan).MaxClasses!.Value * SubscriptionRules.CarryOverMaxRatio) - next.CarriedOverClasses;
                var amount = Math.Min(own, cap);
                if (amount <= 0) continue;

                old.RemainingClasses    -= amount;   // trừ ở gói cũ ⇒ job chạy lại không chuyển 2 lần
                old.UpdatedAt            = now;
                next.RemainingClasses   += amount;
                next.CarriedOverClasses += amount;
                next.UpdatedAt           = now;
                moved += amount;

                await notificationRepo.AddAsync(new Notification
                {
                    UserId     = memberId,
                    Title      = "Đã chuyển buổi tập còn dư",
                    Message    = $"Gói {old.Plan?.Name} hết hạn ngày {old.EndDate:dd/MM/yyyy} còn {own} buổi chưa dùng — "
                               + $"đã chuyển {amount} buổi sang gói {next.Plan.Name} (hạn đến {next.EndDate:dd/MM/yyyy}).",
                    Type       = NotificationType.General,
                    RelatedUrl = "/app/plans",
                    IsRead     = false,
                    CreatedAt  = now,
                }, ct);
                await auditLogRepo.LogAsync(null, "CARRY_OVER_CLASSES", nameof(Subscription), next.Id.ToString(),
                    oldValues: JsonSerializer.Serialize(new { FromSubscriptionId = old.Id, LeftoverClasses = own }),
                    newValues: JsonSerializer.Serialize(new { Moved = amount, next.RemainingClasses, next.CarriedOverClasses }),
                    ct: ct);
            }

            await unitOfWork.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        return moved;
    }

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

        var isUpgrade = sub.PurchaseType == SubscriptionPurchaseType.Upgrade;
        string? replacedPlanName = null;
        if (isUpgrade)
        {
            // Nâng cấp: chỉ tới lúc này (đã nhận tiền) mới huỷ gói cũ; gói mới chạy từ hôm nay.
            if (sub.SourceSubscriptionId is { } oldId)
                replacedPlanName = (await subRepo.GetByIdAsync(oldId, ct))?.Plan?.Name;
            await ApplyUpgradeAsync(sub, plan, ct);
        }
        else
        {
            // Điều kiện gói đã chốt lúc tạo đơn (đơn cũ chưa chốt ⇒ theo gói hiện tại).
            if (sub.PlanPrice is null) SubscriptionQueue.SnapshotTerms(sub, plan, payment.Amount);
            var (_, maxClasses, durationDays) = SubscriptionQueue.Terms(sub, plan);
            // Tính ngày TẠI THỜI ĐIỂM THANH TOÁN: gia hạn sớm thì nối tiếp gói đang chạy, không mất ngày.
            var (periodStart, periodEnd, sourceId) = await CalculatePeriodAsync(payment.MemberId, durationDays, sub.Id, ct);
            sub.StartDate            = periodStart;
            sub.EndDate              = periodEnd;
            sub.SourceSubscriptionId = sub.SourceSubscriptionId ?? sourceId;
            sub.PurchaseType         = sourceId is null ? SubscriptionPurchaseType.New : SubscriptionPurchaseType.Renew;
            sub.RemainingClasses     = maxClasses;
            sub.Status               = SubscriptionStatus.Active;
            sub.UpdatedAt            = now;
        }
        var start = sub.StartDate;
        var end   = sub.EndDate;
        // Nâng cấp: hoá đơn ghi giá gói đầy đủ và phần trừ từ gói cũ là chiết khấu.
        var listPrice = isUpgrade ? Math.Max(sub.PlanPrice ?? plan.Price, payment.Amount) : payment.Amount;
        sub.PlanPrice = listPrice;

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
                    DurationDays = sub.PlanDurationDays ?? plan.DurationDays,
                    MaxClasses   = sub.PlanPrice is null ? plan.MaxClasses : sub.PlanMaxClasses,
                    StartDate    = start,
                    EndDate      = end,
                    UnitPrice    = listPrice,
                    Qty          = 1,
                },
            }),
            Subtotal       = listPrice,
            DiscountAmount = listPrice - payment.Amount,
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
            Message    = (isUpgrade
                            ? $"Đã nâng cấp {(replacedPlanName is null ? "" : $"từ gói {replacedPlanName} ")}lên gói {plan.Name}, hiệu lực từ {start:dd/MM/yyyy} đến {end:dd/MM/yyyy}. "
                            : start > VietnamClock.Today
                                ? $"Đã gia hạn gói {plan.Name}: bắt đầu {start:dd/MM/yyyy} (ngay sau gói hiện tại), kết thúc {end:dd/MM/yyyy}. "
                                : $"Gói {plan.Name} đã được kích hoạt, hiệu lực từ {start:dd/MM/yyyy} đến {end:dd/MM/yyyy}. ")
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

    /// <summary>
    /// Lưới an toàn: tiền đã vào tài khoản nhưng đơn không kích hoạt được (đơn/gói đã huỷ, thiếu tiền…).
    /// Ghi 1 mốc vào timeline đơn và báo cho mọi Quản lý để kích hoạt tay hoặc hoàn tiền.
    /// </summary>
    private async Task AlertPaidNotAppliedAsync(
        long paymentId, decimal amount, string? reference, string reason, CancellationToken ct)
    {
        var payment = await paymentRepo.GetByIdAsync(paymentId, ct);
        if (payment is null) return;
        var now  = DateTimeOffset.UtcNow;
        var note = $"Đã nhận {amount.ToString("N0", ViCulture)}đ (mã GD {reference ?? "?"}) nhưng không kích hoạt được: {reason} "
                 + "Cần kích hoạt tay hoặc hoàn tiền cho khách.";

        payment.Note      = AppendNote(payment.Note, note);
        payment.UpdatedAt = now;
        await RecordEventAsync(payment, payment.Status, "PAID_NOT_APPLIED", note, null, ct);

        var managers = await userRepo.GetNotificationRecipientsAsync([RoleCodes.CenterManager], null, 100, ct);
        foreach (var m in managers)
            await notificationRepo.AddAsync(new Notification
            {
                UserId     = m.Id,
                Title      = $"Cần xử lý: tiền vào đơn {payment.PaymentCode}",
                Message    = note,
                Type       = NotificationType.General,
                RelatedUrl = $"/admin/payments?code={payment.PaymentCode}",
                IsRead     = false,
                CreatedAt  = now,
            }, ct);
        await unitOfWork.SaveChangesAsync(ct);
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
            PurchaseType         = sourceId is null ? SubscriptionPurchaseType.New : SubscriptionPurchaseType.Renew,
            StartDate            = start,
            EndDate              = end,
            RemainingClasses     = plan.MaxClasses,
            Status               = SubscriptionStatus.PendingPayment,
            CreatedBy            = createdBy,
            CreatedAt            = now,
            UpdatedAt            = now,
        };
        // Chốt giá / số buổi / số ngày ngay lúc tạo đơn: Quản lý sửa gói trong lúc đơn chờ thanh toán
        // thì khách vẫn nhận đúng điều kiện ứng với số tiền đã báo.
        SubscriptionQueue.SnapshotTerms(sub, plan, plan.Price);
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
    private Task<(DateOnly Start, DateOnly End, long? SourceId)> CalculatePeriodAsync(
        long memberId, MembershipPlan plan, long? excludeSubscriptionId, CancellationToken ct) =>
        CalculatePeriodAsync(memberId, plan.DurationDays, excludeSubscriptionId, ct);

    private async Task<(DateOnly Start, DateOnly End, long? SourceId)> CalculatePeriodAsync(
        long memberId, int durationDays, long? excludeSubscriptionId, CancellationToken ct)
    {
        var today  = VietnamClock.Today;
        var latest = await subRepo.GetLatestActiveAsync(memberId, today, excludeSubscriptionId, ct);
        var start  = latest is null ? today : latest.EndDate.AddDays(1);
        return (start, start.AddDays(durationDays - 1), latest?.Id);
    }

    private async Task<ServiceResult<CheckoutResponse>> BuildCheckoutAsync(
        Payment payment, Subscription sub, MembershipPlan plan, bool isExisting, CancellationToken ct)
    {
        // Mở lại đơn đã có mã QR (payOS): mỗi lần mở lại là một link MỚI và link cũ bị huỷ.
        // Phải chắc link cũ CHƯA nhận tiền mới được thay — nếu không, khoản khách đã chuyển vào link cũ
        // sẽ không bao giờ được hệ thống thấy nữa (đơn trỏ sang link mới, rồi bị huỷ vì "quá hạn").
        if (isExisting && gateway.SupportsStatusQuery && payment.GatewayRef is { } currentRef)
        {
            GatewayPaymentStatus? previous;
            try { previous = await gateway.GetStatusAsync(currentRef, ct); }
            catch (Exception ex) when (ex is PaymentGatewayException or HttpRequestException or TaskCanceledException) { previous = null; }

            if (previous is null)
                return Fail<CheckoutResponse>(ErrorCodes.GatewayError,
                    "Chưa kiểm tra được trạng thái của mã QR trước đó nên chưa tạo mã mới (tránh mất khoản bạn có thể đã chuyển). Vui lòng thử lại sau ít phút.");
            if (previous.IsPaid)
                return Fail<CheckoutResponse>(ErrorCodes.PaymentStatusConflict,
                    "Đơn này đã được thanh toán — hệ thống đang ghi nhận, vui lòng tải lại trang sau vài giây.");
        }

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
            // Ghi lại lần đổi link để tra cứu được khoản đã chuyển vào link nào.
            if (oldRef is not null)
                await RecordEventAsync(payment, PaymentStatus.Pending, "GATEWAY_LINK_RENEWED",
                    $"Tạo mã QR mới {newRef}, huỷ mã cũ {oldRef}.", null, ct);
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
            PurchaseType      = sub.PurchaseType,
            CreditAmount      = sub.PurchaseType == SubscriptionPurchaseType.Upgrade ? Math.Max(0m, plan.Price - payment.Amount) : 0m,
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
        role is RoleCodes.CenterManager or RoleCodes.Receptionist;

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
        return await BuildTimelineAsync(await SyncOneAsync(payment, ct), ct);
    }

    /// <summary>Đơn đang chờ ⇒ hỏi cổng trước khi hiển thị; đã nhận tiền thì trả bản đã cập nhật.</summary>
    private async Task<Payment> SyncOneAsync(Payment payment, CancellationToken ct)
    {
        try
        {
            if (await TrySyncWithGatewayAsync(payment, ct))
                return (await paymentRepo.GetByIdWithDetailsAsync(payment.Id, ct)) ?? payment;
        }
        catch (Exception ex) when (ex is PaymentGatewayException or HttpRequestException or TaskCanceledException) { }
        return payment;
    }

    public async Task<ServiceResult<PaymentTimelineResponse>> GetTimelineByCodeAsync(
        string paymentCode, long actorId, string actorRole, CancellationToken ct = default)
    {
        var payment = await paymentRepo.GetByCodeAsync(paymentCode.Trim(), ct);
        if (payment is null) return Fail<PaymentTimelineResponse>(ErrorCodes.PaymentNotFound, "Không tìm thấy giao dịch theo mã.");
        if (!CanAccess(payment, actorId, actorRole))
            return Fail<PaymentTimelineResponse>(ErrorCodes.Forbidden, "Bạn không có quyền xem giao dịch này.");
        return await BuildTimelineAsync(await SyncOneAsync(payment, ct), ct);
    }

    /// <summary>Ghi 1 mốc sự kiện cho đơn (dùng lại SaveChanges của transaction hiện tại).</summary>
    private Task RecordEventAsync(Payment p, string? previousStatus, string action, string? note, long? actorId,
        CancellationToken ct, decimal? amount = null)
        => paymentEventRepo.AddAsync(new PaymentEvent
        {
            PaymentId      = p.Id,
            PreviousStatus = previousStatus,
            Status         = p.Status,
            Action         = action,
            Amount         = amount ?? p.Amount,
            Note           = note,
            ActorId        = actorId,
            CreatedAt      = DateTimeOffset.UtcNow,
        }, ct);
}
