using System.Text.Json;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Memberships.Requests;
using SportsCenterManagement.Application.DTOs.Memberships.Responses;
using SportsCenterManagement.Application.Mappers;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Application.Services.Implementations;

public sealed class MembershipService(
    IMembershipPlanRepository planRepo,
    ISubscriptionRepository   subRepo,
    IPaymentRepository        paymentRepo,
    IUserRepository           userRepo,
    IAuditLogRepository       auditLogRepo,
    IUnitOfWork?              unitOfWork = null,
    IPaymentEventRepository?  paymentEventRepo = null,
    IPaymentGateway?          gateway = null,
    IClassBookingRepository?  bookingRepo = null,
    IClassSessionRepository?  sessionRepo = null,
    INotificationRepository?  notificationRepo = null) : IMembershipService
{
    // -------------------------------------------------------------------------
    // Plans — public list
    // -------------------------------------------------------------------------
    public async Task<ServiceResult<IReadOnlyList<MembershipPlanResponse>>> GetAllActivePlansAsync(
        CancellationToken ct = default)
    {
        var plans = await planRepo.GetAllActiveAsync(ct);
        var result = plans.Select(MembershipMapper.ToPlanResponse).ToList();
        return ServiceResult<IReadOnlyList<MembershipPlanResponse>>.Success(result);
    }

    // -------------------------------------------------------------------------
    // Plans — paged (manager)
    // -------------------------------------------------------------------------
    public async Task<ServiceResult<PagedResult<MembershipPlanResponse>>> GetPlansPagedAsync(
        int page, int pageSize, bool? isActive, CancellationToken ct = default)
    {
        page     = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var (plans, totalCount) = await planRepo.GetPagedAsync(page, pageSize, isActive, ct);
        var items = plans.Select(MembershipMapper.ToPlanResponse).ToList();

        return ServiceResult<PagedResult<MembershipPlanResponse>>.Success(
            PagedResult<MembershipPlanResponse>.From(items, totalCount, page, pageSize));
    }

    // -------------------------------------------------------------------------
    // Plans — get by id (read-only)
    // -------------------------------------------------------------------------
    public async Task<ServiceResult<MembershipPlanResponse>> GetPlanByIdAsync(
        int planId, CancellationToken ct = default)
    {
        var plan = await planRepo.GetByIdAsync(planId, ct);
        return plan is null
            ? ServiceResult<MembershipPlanResponse>.Failure(ErrorCodes.PlanNotFound, "Không tìm thấy gói thành viên.")
            : ServiceResult<MembershipPlanResponse>.Success(MembershipMapper.ToPlanResponse(plan));
    }

    // -------------------------------------------------------------------------
    // Plans — create
    // -------------------------------------------------------------------------
    public async Task<ServiceResult<MembershipPlanResponse>> CreatePlanAsync(
        CreatePlanRequest request, CancellationToken ct = default)
    {
        if (await planRepo.GetByCodeAsync(request.Code.Trim().ToUpper(), ct) is not null)
            return ServiceResult<MembershipPlanResponse>.Failure(
                ErrorCodes.Conflict, $"Mã gói '{request.Code}' đã tồn tại.");

        var (benefits, benefitsError) = PlanBenefits.Normalize(request.Benefits);
        if (benefitsError is not null)
            return ServiceResult<MembershipPlanResponse>.Failure(ErrorCodes.ValidationError, benefitsError);

        var now  = DateTimeOffset.UtcNow;
        var plan = new MembershipPlan
        {
            Code         = request.Code.Trim().ToUpper(),
            Name         = request.Name.Trim(),
            Description  = request.Description?.Trim(),
            DurationDays = request.DurationDays,
            MaxClasses   = request.MaxClasses,
            Price        = request.Price,
            Benefits     = benefits!,
            IsActive     = true,
            CreatedAt    = now,
            UpdatedAt    = now,
        };

        await planRepo.AddAsync(plan, ct);
        await planRepo.SaveChangesAsync(ct);

        return ServiceResult<MembershipPlanResponse>.Success(MembershipMapper.ToPlanResponse(plan));
    }

    // -------------------------------------------------------------------------
    // Plans — update
    // -------------------------------------------------------------------------
    public async Task<ServiceResult<MembershipPlanResponse>> UpdatePlanAsync(
        int planId, UpdatePlanRequest request, CancellationToken ct = default)
    {
        var plan = (MembershipPlan?)await planRepo.GetByIdAsync(planId, ct);
        if (plan is null)
            return ServiceResult<MembershipPlanResponse>.Failure(ErrorCodes.PlanNotFound, "Không tìm thấy gói thành viên.");

        if (!string.IsNullOrWhiteSpace(request.Name))
            plan.Name = request.Name.Trim();

        if (request.Description is not null)
            plan.Description = request.Description.Trim();

        if (request.DurationDays.HasValue)
            plan.DurationDays = request.DurationDays.Value;

        if (request.MaxClasses.HasValue)
            plan.MaxClasses = request.MaxClasses.Value == 0 ? null : request.MaxClasses.Value;

        if (request.Price.HasValue)
            plan.Price = request.Price.Value;

        if (request.IsActive.HasValue)
            plan.IsActive = request.IsActive.Value;

        if (request.Benefits is not null)
        {
            var (benefits, benefitsError) = PlanBenefits.Normalize(request.Benefits);
            if (benefitsError is not null)
                return ServiceResult<MembershipPlanResponse>.Failure(ErrorCodes.ValidationError, benefitsError);
            plan.Benefits = benefits!;
        }

        plan.UpdatedAt = DateTimeOffset.UtcNow;
        planRepo.Update(plan);
        await planRepo.SaveChangesAsync(ct);

        return ServiceResult<MembershipPlanResponse>.Success(MembershipMapper.ToPlanResponse(plan));
    }

    // -------------------------------------------------------------------------
    // Plans — permanent delete (only when no subscription history references it)
    // -------------------------------------------------------------------------
    public async Task<ServiceResult> DeletePlanAsync(
        int planId, long actorId, CancellationToken ct = default)
    {
        await using var tx = unitOfWork is null ? null : await unitOfWork.BeginTransactionAsync(ct);
        var plan = unitOfWork is null
            ? await planRepo.GetByIdAsync(planId, ct)
            : await planRepo.GetByIdForUpdateAsync(planId, ct);

        if (plan is null)
            return ServiceResult.Failure(ErrorCodes.PlanNotFound, "Không tìm thấy gói thành viên.");

        if (await planRepo.HasSubscriptionsAsync(planId, ct))
            return ServiceResult.Failure(
                ErrorCodes.Conflict,
                "Không thể xóa gói vì đã có lịch sử đăng ký hội viên.");

        planRepo.Remove(plan);
        await auditLogRepo.LogAsync(
            actorId,
            action: "MEMBERSHIP_PLAN_DELETE",
            entityType: "MembershipPlan",
            entityId: plan.Id.ToString(),
            oldValues: JsonSerializer.Serialize(new { plan.Code, plan.Name }),
            ct: ct);

        if (tx is not null)
            await tx.CommitAsync(ct);

        return ServiceResult.Success();
    }

    // -------------------------------------------------------------------------
    // Subscriptions — create
    // -------------------------------------------------------------------------
    public async Task<ServiceResult<SubscriptionResponse>> CreateSubscriptionAsync(
        CreateSubscriptionRequest request, long createdBy, CancellationToken ct = default)
    {
        // Validate member tồn tại và có role MEMBER
        var member = await userRepo.GetByIdWithProfileAsync(request.MemberId, ct);
        if (member is null)
            return ServiceResult<SubscriptionResponse>.Failure(ErrorCodes.UserNotFound, "Không tìm thấy học viên.");

        if (member.Role?.Code != "MEMBER")
            return ServiceResult<SubscriptionResponse>.Failure(
                ErrorCodes.ValidationError, "UserId không phải học viên (MEMBER).");

        // Validate plan
        var plan = (MembershipPlan?)await planRepo.GetByIdAsync(request.PlanId, ct);
        if (plan is null)
            return ServiceResult<SubscriptionResponse>.Failure(ErrorCodes.PlanNotFound, "Không tìm thấy gói thành viên.");

        if (!plan.IsActive)
            return ServiceResult<SubscriptionResponse>.Failure(ErrorCodes.PlanInactive, "Gói thành viên không còn hoạt động.");

        // Gia hạn sớm: nếu hội viên đang có gói ACTIVE (hoặc FROZEN còn hạn), gói mới nối tiếp sau ngày kết thúc gói cũ (+1 ngày).
        var activeSub = await subRepo.GetActiveByMemberIdAsync(request.MemberId, ct)
                        ?? await subRepo.GetLatestActiveAsync(request.MemberId, request.StartDate, null, ct);
        var startDate = request.StartDate;
        if (activeSub is not null && startDate <= activeSub.EndDate)
            startDate = activeSub.EndDate.AddDays(1);

        // EndDate là ngày cuối còn dùng được (tính cả ngày đó) → gói N ngày kết thúc ở start + N - 1.
        var endDate = startDate.AddDays(plan.DurationDays - 1);
        var now     = DateTimeOffset.UtcNow;

        var sub = new Subscription
        {
            MemberId             = request.MemberId,
            PlanId               = request.PlanId,
            SourceSubscriptionId = request.SourceSubscriptionId ?? activeSub?.Id,
            // Chỉ là gia hạn (RENEW) khi hệ thống tự xếp nối tiếp; nhân viên chọn ngày riêng thì giữ nguyên ngày đó.
            PurchaseType         = activeSub is not null && startDate == activeSub.EndDate.AddDays(1)
                                       ? SubscriptionPurchaseType.Renew : SubscriptionPurchaseType.New,
            StartDate            = startDate,
            EndDate              = endDate,
            RemainingClasses     = plan.MaxClasses,
            Status               = SubscriptionStatus.PendingPayment,
            CreatedBy            = createdBy,
            CreatedAt            = now,
            UpdatedAt            = now,
        };

        await subRepo.AddAsync(sub, ct);
        await subRepo.SaveChangesAsync(ct);

        // Reload để có navigation
        var created = await subRepo.GetByIdAsync(sub.Id, ct);

        await auditLogRepo.LogAsync(
            actorId:    createdBy,
            action:     "CREATE_SUBSCRIPTION",
            entityType: "Subscription",
            entityId:   sub.Id.ToString(),
            newValues:  JsonSerializer.Serialize(new
            {
                sub.MemberId,
                sub.PlanId,
                StartDate = sub.StartDate.ToString("yyyy-MM-dd"),
                EndDate   = sub.EndDate.ToString("yyyy-MM-dd"),
                sub.Status,
            }),
            ct: ct);

        return ServiceResult<SubscriptionResponse>.Success(MembershipMapper.ToSubscriptionResponse(created!));
    }

    // -------------------------------------------------------------------------
    // Subscriptions — self subscribe (member tự đăng ký / gia hạn)
    // -------------------------------------------------------------------------
    public async Task<ServiceResult<SubscriptionResponse>> SubscribeSelfAsync(
        long memberId, int planId, CancellationToken ct = default)
    {
        var member = await userRepo.GetByIdWithProfileAsync(memberId, ct);
        if (member is null)
            return ServiceResult<SubscriptionResponse>.Failure(ErrorCodes.UserNotFound, "Không tìm thấy học viên.");

        if (member.Role?.Code != "MEMBER")
            return ServiceResult<SubscriptionResponse>.Failure(
                ErrorCodes.ValidationError, "Chỉ hội viên (MEMBER) mới có thể tự đăng ký gói.");

        var plan = (MembershipPlan?)await planRepo.GetByIdAsync(planId, ct);
        if (plan is null)
            return ServiceResult<SubscriptionResponse>.Failure(ErrorCodes.PlanNotFound, "Không tìm thấy gói thành viên.");

        if (!plan.IsActive)
            return ServiceResult<SubscriptionResponse>.Failure(ErrorCodes.PlanInactive, "Gói thành viên không còn hoạt động.");

        // Ngày theo giờ VN — dùng UTC thì từ 0h–7h sáng bị lệch về hôm trước.
        var today    = VietnamClock.Today;
        // Gói còn hạn xa nhất, tính cả gói đang bảo lưu (FROZEN) — nếu không, gói mới sẽ chồng ngày lên gói bảo lưu.
        var existing = await subRepo.GetLatestActiveAsync(memberId, today, null, ct);

        // Đang có gói còn hạn → xếp gói mới nối tiếp sau ngày kết thúc (gia hạn).
        var startDate = existing is not null
            ? existing.EndDate.AddDays(1)
            : today;
        // EndDate là ngày cuối còn dùng được (tính cả ngày đó) → gói N ngày kết thúc ở start + N - 1.
        var endDate = startDate.AddDays(plan.DurationDays - 1);
        var now     = DateTimeOffset.UtcNow;

        var sub = new Subscription
        {
            MemberId             = memberId,
            PlanId               = planId,
            SourceSubscriptionId = existing?.Id,
            PurchaseType         = existing is null ? SubscriptionPurchaseType.New : SubscriptionPurchaseType.Renew,
            StartDate            = startDate,
            EndDate              = endDate,
            RemainingClasses     = plan.MaxClasses,
            Status               = SubscriptionStatus.Active,
            PlanPrice            = plan.Price,
            PlanMaxClasses       = plan.MaxClasses,
            PlanDurationDays     = plan.DurationDays,
            CreatedBy            = memberId,
            CreatedAt            = now,
            UpdatedAt            = now,
        };

        await subRepo.AddAsync(sub, ct);
        await subRepo.SaveChangesAsync(ct);

        var created = await subRepo.GetByIdAsync(sub.Id, ct);

        await auditLogRepo.LogAsync(
            actorId:    memberId,
            action:     "SELF_SUBSCRIBE",
            entityType: "Subscription",
            entityId:   sub.Id.ToString(),
            newValues:  JsonSerializer.Serialize(new
            {
                sub.MemberId,
                sub.PlanId,
                StartDate = sub.StartDate.ToString("yyyy-MM-dd"),
                EndDate   = sub.EndDate.ToString("yyyy-MM-dd"),
                sub.Status,
            }),
            ct: ct);

        return ServiceResult<SubscriptionResponse>.Success(MembershipMapper.ToSubscriptionResponse(created!));
    }

    // -------------------------------------------------------------------------
    // Subscriptions — get by id
    // -------------------------------------------------------------------------
    public async Task<ServiceResult<SubscriptionResponse>> GetSubscriptionByIdAsync(
        long subscriptionId, CancellationToken ct = default)
    {
        var sub = await subRepo.GetByIdAsync(subscriptionId, ct);
        return sub is null
            ? ServiceResult<SubscriptionResponse>.Failure(
                ErrorCodes.SubscriptionNotFound, "Không tìm thấy đăng ký gói tập.")
            : ServiceResult<SubscriptionResponse>.Success(MembershipMapper.ToSubscriptionResponse(sub));
    }

    // -------------------------------------------------------------------------
    // Subscriptions — get active for member
    // -------------------------------------------------------------------------
    public async Task<ServiceResult<SubscriptionResponse>> GetActiveSubscriptionAsync(
        long memberId, CancellationToken ct = default)
    {
        // Ngày theo giờ VN — dùng UTC thì từ 0h–7h sáng bị lệch về hôm trước.
        var today = VietnamClock.Today;
        var activeSubs = (await subRepo.GetByMemberIdAsync(memberId, ct))
            .Where(s => s.Status == SubscriptionStatus.Active)
            .ToList();

        // Ưu tiên gói đang hiệu lực hôm nay (còn ngày dùng), rồi tới gói kế tiếp sắp bắt đầu,
        // để không "mất" gói cũ khi đã gia hạn sớm.
        var sub = SubscriptionQueue.PickInUse(activeSubs, today)
            ?? activeSubs
            .Where(s => s.StartDate <= today && s.EndDate >= today)
            .OrderByDescending(s => s.EndDate)
            .FirstOrDefault()
            ?? activeSubs.Where(s => s.StartDate > today)
                         .OrderBy(s => s.StartDate)
                         .FirstOrDefault()
            ?? activeSubs.OrderByDescending(s => s.EndDate)
                         .FirstOrDefault();

        return sub is null
            ? ServiceResult<SubscriptionResponse>.Failure(
                ErrorCodes.NoActiveSubscription, "Học viên không có gói tập đang hoạt động.")
            : ServiceResult<SubscriptionResponse>.Success(MembershipMapper.ToSubscriptionResponse(sub));
    }

    // -------------------------------------------------------------------------
    // Subscriptions — get paged
    // -------------------------------------------------------------------------
    public async Task<ServiceResult<PagedResult<SubscriptionResponse>>> GetSubscriptionsPagedAsync(
        long? memberId, string? status, int page, int pageSize, CancellationToken ct = default)
    {
        var (items, total) = await subRepo.GetPagedAsync(memberId, status, page, pageSize, ct);
        var responses = items.Select(MembershipMapper.ToSubscriptionResponse).ToList();
        return ServiceResult<PagedResult<SubscriptionResponse>>.Success(
            PagedResult<SubscriptionResponse>.From(responses, total, page, pageSize));
    }

    // Subscriptions — activate: đã chuyển sang PaymentService.ConfirmPaidAsync
    // (gói chỉ ACTIVE khi có payment PAID + hoá đơn, trong cùng 1 transaction).

    // -------------------------------------------------------------------------
    // Subscriptions — freeze / unfreeze (Receptionist / Staff)
    // -------------------------------------------------------------------------
    public async Task<ServiceResult<SubscriptionResponse>> FreezeSubscriptionAsync(
        long subscriptionId, FreezeSubscriptionRequest request, long actorId, CancellationToken ct = default)
    {
        await using var tx = unitOfWork is null ? null : await unitOfWork.BeginTransactionAsync(ct);

        var sub = await subRepo.GetByIdAsync(subscriptionId, ct);
        if (sub is null)
            return ServiceResult<SubscriptionResponse>.Failure(
                ErrorCodes.SubscriptionNotFound, "Không tìm thấy đăng ký gói tập.");

        var today = VietnamClock.Today;
        var check = ValidateFreeze(sub, request.FrozenUntil, today, out var until);
        if (check is not null) return check;

        // Huỷ các buổi đã đặt rơi vào thời gian bảo lưu (gói bảo lưu thì không được dùng) và hoàn lượt.
        // Thứ tự khoá như các luồng khác: booking → session → subscription.
        var now       = DateTimeOffset.UtcNow;
        var untilUtc  = VietnamClock.StartOfDay(until);
        var cancelled = new List<ClassBooking>();
        if (bookingRepo is not null && sessionRepo is not null)
        {
            var reason = $"Gói bảo lưu từ {today:dd/MM/yyyy} đến {until:dd/MM/yyyy}.";
            foreach (var b in await bookingRepo.GetUpcomingBookedBySubscriptionAsync(sub.Id, now, ct))
            {
                if (b.Session.StartTime >= untilUtc) continue;
                var booking = unitOfWork is null ? b : await bookingRepo.GetByIdForUpdateAsync(b.Id, ct);
                if (booking is null || booking.Status != BookingStatus.Booked) continue;
                var session = unitOfWork is null ? b.Session : await sessionRepo.GetByIdForUpdateAsync(b.SessionId, ct);

                booking.Status       = BookingStatus.Cancelled;
                booking.CancelledAt  = now;
                booking.CancelReason = reason;
                if (session is not null)
                {
                    session.EnrolledCount = Math.Max(0, session.EnrolledCount - 1);
                    session.UpdatedAt     = now;
                }
                cancelled.Add(b);
            }
        }

        // Khoá gói sau cùng (đọc lại bản mới nhất) rồi kiểm tra lại.
        if (unitOfWork is not null)
        {
            sub = await subRepo.GetByIdForUpdateAsync(subscriptionId, ct);
            if (sub is null)
                return ServiceResult<SubscriptionResponse>.Failure(ErrorCodes.SubscriptionNotFound, "Không tìm thấy đăng ký gói tập.");
            check = ValidateFreeze(sub, request.FrozenUntil, today, out until);
            if (check is not null) return check;
        }

        if (sub.RemainingClasses.HasValue) sub.RemainingClasses += cancelled.Count;
        sub.Status       = SubscriptionStatus.Frozen;
        sub.FrozenAt     = today;
        sub.FrozenUntil  = until;
        sub.FreezeReason = request.Reason?.Trim();
        sub.UpdatedAt    = now;
        subRepo.Update(sub);

        if (notificationRepo is not null)
            await notificationRepo.AddAsync(new Notification
            {
                UserId     = sub.MemberId,
                CreatedBy  = actorId,
                Title      = "Gói tập đã được bảo lưu",
                Message    = $"Gói {sub.Plan?.Name} được bảo lưu từ {today:dd/MM/yyyy} đến {until:dd/MM/yyyy}, "
                           + "ngày hết hạn sẽ được cộng bù khi gói mở lại."
                           + (cancelled.Count > 0
                               ? $"\n{cancelled.Count} buổi đã đặt trong thời gian bảo lưu đã được huỷ và hoàn lượt: "
                                 + string.Join(", ", cancelled.Select(b => $"{b.Session.Class?.Name} {b.Session.StartTime.ToOffset(VietnamClock.Offset):dd/MM HH:mm}"))
                               : ""),
                Type       = NotificationType.General,
                RelatedUrl = "/app/plans",
                IsRead     = false,
                CreatedAt  = now,
            }, ct);

        await subRepo.SaveChangesAsync(ct);

        await auditLogRepo.LogAsync(
            actorId:    actorId,
            action:     "FREEZE_SUBSCRIPTION",
            entityType: "Subscription",
            entityId:   subscriptionId.ToString(),
            newValues:  JsonSerializer.Serialize(new
            {
                sub.Status,
                FrozenAt    = sub.FrozenAt?.ToString("yyyy-MM-dd"),
                FrozenUntil = sub.FrozenUntil?.ToString("yyyy-MM-dd"),
                sub.FreezeReason,
                CancelledBookings = cancelled.Select(b => b.Id),
            }),
            ct: ct);

        if (tx is not null) await tx.CommitAsync(ct);
        return ServiceResult<SubscriptionResponse>.Success(MembershipMapper.ToSubscriptionResponse(sub));
    }

    /// <summary>Kiểm tra điều kiện bảo lưu và tính ngày kết thúc bảo lưu (mặc định / giới hạn theo quota còn lại).</summary>
    private static ServiceResult<SubscriptionResponse>? ValidateFreeze(
        Subscription sub, DateOnly? requestedUntil, DateOnly today, out DateOnly until)
    {
        until = today;
        if (sub.Status != SubscriptionStatus.Active)
            return ServiceResult<SubscriptionResponse>.Failure(ErrorCodes.SubscriptionStatusConflict,
                $"Chỉ có thể bảo lưu gói tập đang ACTIVE (trạng thái hiện tại: {sub.Status}).");
        if (sub.EndDate < today)
            return ServiceResult<SubscriptionResponse>.Failure(
                ErrorCodes.SubscriptionExpired, "Gói tập đã quá ngày hết hạn, không thể bảo lưu.");
        if (sub.StartDate > today)
            return ServiceResult<SubscriptionResponse>.Failure(ErrorCodes.SubscriptionStatusConflict,
                $"Gói đang xếp hàng, bắt đầu từ {sub.StartDate:dd/MM/yyyy} — chưa chạy ngày nào nên không cần bảo lưu.");

        var quota = SubscriptionRules.MaxFreezeDays - sub.FrozenDaysUsed;
        if (quota <= 0)
            return ServiceResult<SubscriptionResponse>.Failure(ErrorCodes.SubscriptionStatusConflict,
                $"Gói đã dùng hết {SubscriptionRules.MaxFreezeDays} ngày bảo lưu cho phép.");

        until = requestedUntil ?? today.AddDays(Math.Min(SubscriptionRules.DefaultFreezeDays, quota));
        if (until <= today)
            return ServiceResult<SubscriptionResponse>.Failure(
                ErrorCodes.ValidationError, "Ngày kết thúc bảo lưu dự kiến phải sau ngày hôm nay.");
        if (until.DayNumber - today.DayNumber > quota)
            return ServiceResult<SubscriptionResponse>.Failure(ErrorCodes.ValidationError,
                $"Gói chỉ còn {quota} ngày bảo lưu (tối đa {SubscriptionRules.MaxFreezeDays} ngày/gói) — "
                + $"bảo lưu muộn nhất đến {today.AddDays(quota):dd/MM/yyyy}.");
        return null;
    }

    public Task<ServiceResult<SubscriptionResponse>> UnfreezeSubscriptionAsync(
        long subscriptionId, long actorId, CancellationToken ct = default) =>
        UnfreezeCoreAsync(subscriptionId, actorId, ct);

    /// <summary>Job định kỳ: mở lại các gói đã tới ngày kết thúc bảo lưu. Trả về số gói đã mở.</summary>
    public async Task<int> UnfreezeDueAsync(CancellationToken ct = default)
    {
        var count = 0;
        foreach (var id in await subRepo.GetFrozenDueIdsAsync(VietnamClock.Today, ct))
        {
            var result = await UnfreezeCoreAsync(id, null, ct);
            if (result.IsSuccess) count++;
        }
        return count;
    }

    /// <summary>
    /// FROZEN → ACTIVE, cộng bù số ngày đã bảo lưu vào ngày hết hạn và dời các gói xếp sau.
    /// Số ngày bảo lưu tính tới hôm nay, nhưng không quá ngày kết thúc bảo lưu đã hẹn (job chạy trễ không cộng thừa).
    /// </summary>
    private async Task<ServiceResult<SubscriptionResponse>> UnfreezeCoreAsync(
        long subscriptionId, long? actorId, CancellationToken ct)
    {
        await using var tx = unitOfWork is null ? null : await unitOfWork.BeginTransactionAsync(ct);
        var sub = unitOfWork is null
            ? await subRepo.GetByIdAsync(subscriptionId, ct)
            : await subRepo.GetByIdForUpdateAsync(subscriptionId, ct);
        if (sub is null)
            return ServiceResult<SubscriptionResponse>.Failure(
                ErrorCodes.SubscriptionNotFound, "Không tìm thấy đăng ký gói tập.");

        if (sub.Status != SubscriptionStatus.Frozen)
            return ServiceResult<SubscriptionResponse>.Failure(
                ErrorCodes.SubscriptionStatusConflict,
                $"Gói tập hiện không ở trạng thái bảo lưu FROZEN (hiện tại: {sub.Status}).");

        var today      = VietnamClock.Today;
        var frozenFrom = sub.FrozenAt ?? today;
        var frozenTo   = sub.FrozenUntil is { } u && u < today ? u : today;
        var frozenDays = Math.Max(0, frozenTo.DayNumber - frozenFrom.DayNumber);

        var oldEndDate      = sub.EndDate;
        sub.EndDate         = sub.EndDate.AddDays(frozenDays);
        sub.FrozenDaysUsed += frozenDays;
        sub.Status          = SubscriptionStatus.Active;
        sub.FrozenAt        = null;
        sub.FrozenUntil     = null;
        sub.FreezeReason    = null;
        sub.UpdatedAt       = DateTimeOffset.UtcNow;

        subRepo.Update(sub);

        // Gói gia hạn đã xếp nối đuôi sau gói này phải lùi theo số ngày bảo lưu,
        // nếu không hai gói sẽ chồng ngày và hội viên mất phần ngày của gói sau. Dùng chung quy tắc hàng đợi.
        var shifted = frozenDays > 0
            ? SubscriptionQueue.Rechain(await subRepo.GetByMemberIdAsync(sub.MemberId, ct), today)
                .Select(x => (object)new { x.Sub.Id, OldStartDate = x.OldStart.ToString("yyyy-MM-dd"), NewStartDate = x.Sub.StartDate.ToString("yyyy-MM-dd") })
                .ToList()
            : [];

        if (actorId is null && notificationRepo is not null)
            await notificationRepo.AddAsync(new Notification
            {
                UserId     = sub.MemberId,
                Title      = "Gói tập đã hết thời gian bảo lưu",
                Message    = $"Gói {sub.Plan?.Name} đã tự mở lại hôm nay, hạn dùng được cộng thêm {frozenDays} ngày "
                           + $"(đến {sub.EndDate:dd/MM/yyyy}). Bạn có thể đặt lớp như bình thường.",
                Type       = NotificationType.General,
                RelatedUrl = "/app/plans",
                IsRead     = false,
                CreatedAt  = DateTimeOffset.UtcNow,
            }, ct);

        await subRepo.SaveChangesAsync(ct);

        await auditLogRepo.LogAsync(
            actorId:    actorId,
            action:     actorId is null ? "AUTO_UNFREEZE_SUBSCRIPTION" : "UNFREEZE_SUBSCRIPTION",
            entityType: "Subscription",
            entityId:   subscriptionId.ToString(),
            oldValues:  JsonSerializer.Serialize(new { Status = SubscriptionStatus.Frozen, EndDate = oldEndDate.ToString("yyyy-MM-dd") }),
            newValues:  JsonSerializer.Serialize(new { sub.Status, EndDate = sub.EndDate.ToString("yyyy-MM-dd"), ExtendedDays = frozenDays, ShiftedSubscriptions = shifted }),
            ct:         ct);

        if (tx is not null) await tx.CommitAsync(ct);
        return ServiceResult<SubscriptionResponse>.Success(MembershipMapper.ToSubscriptionResponse(sub));
    }

    // -------------------------------------------------------------------------
    // Subscriptions — cancel
    // -------------------------------------------------------------------------
    public async Task<ServiceResult> CancelSubscriptionAsync(
        long subscriptionId, long actorId, CancellationToken ct = default)
    {
        var sub = await subRepo.GetByIdAsync(subscriptionId, ct);
        if (sub is null)
            return ServiceResult.Failure(ErrorCodes.SubscriptionNotFound, "Không tìm thấy đăng ký gói tập.");

        // Chỉ huỷ trực tiếp đơn CHƯA thanh toán. Gói đã trả tiền phải đi qua Hoàn tiền (Quản lý):
        // luồng đó hoàn tiền, huỷ các buổi đã đặt và khôi phục gói cũ khi cần — huỷ thẳng ở đây sẽ làm mất tiền của khách.
        if (sub.Status is SubscriptionStatus.Active or SubscriptionStatus.Frozen)
            return ServiceResult.Failure(ErrorCodes.SubscriptionStatusConflict,
                "Gói này đã thanh toán nên không huỷ trực tiếp được. Quản lý hãy dùng chức năng Hoàn tiền ở trang Thanh toán "
                + "(hệ thống sẽ huỷ gói, huỷ các buổi đã đặt và hoàn tiền cho khách).");
        if (sub.Status != SubscriptionStatus.PendingPayment)
            return ServiceResult.Failure(ErrorCodes.Conflict, $"Không thể huỷ: trạng thái hiện tại là '{sub.Status}'.");

        var now = DateTimeOffset.UtcNow;
        sub.Status    = SubscriptionStatus.Cancelled;
        sub.UpdatedAt = now;
        subRepo.Update(sub);

        // Đơn chưa thanh toán: huỷ luôn các giao dịch PENDING của nó, để không còn
        // link/QR nào nhận tiền cho một gói đã huỷ.
        const string cancelReason = "Đơn đăng ký gói đã bị huỷ.";
        var cancelledLinks = new List<string>();
        foreach (var p in await paymentRepo.GetAllPendingBySubscriptionIdAsync(sub.Id, ct))
        {
            p.Status    = PaymentStatus.Failed;
            p.Note      = string.IsNullOrWhiteSpace(p.Note) ? cancelReason : $"{p.Note}\n{cancelReason}";
            p.UpdatedAt = now;
            if (paymentEventRepo is not null)
                await paymentEventRepo.AddAsync(new PaymentEvent
                {
                    PaymentId      = p.Id,
                    PreviousStatus = PaymentStatus.Pending,
                    Status         = PaymentStatus.Failed,
                    Action         = "PAYMENT_CANCELLED",
                    Amount         = p.Amount,
                    Note           = cancelReason,
                    ActorId        = actorId,
                    CreatedAt      = now,
                }, ct);
            if (p.GatewayRef is { } gatewayRef) cancelledLinks.Add(gatewayRef);
        }

        // Gói gia hạn đang xếp sau gói bị huỷ ⇒ kéo lên nối liền, không để hở ngày.
        SubscriptionQueue.Rechain(await subRepo.GetByMemberIdAsync(sub.MemberId, ct), VietnamClock.Today);
        await subRepo.SaveChangesAsync(ct);

        // Khoá link phía cổng (payOS) sau khi đã lưu. Lỗi gọi cổng không làm hỏng việc huỷ.
        if (gateway is not null)
            foreach (var gatewayRef in cancelledLinks)
            {
                try { await gateway.CancelAsync(gatewayRef, cancelReason, ct); }
                catch (Exception) { /* webhook "tiền tới đơn đã huỷ" sẽ báo quản lý xử lý */ }
            }

        await auditLogRepo.LogAsync(
            actorId:    actorId,
            action:     "CANCEL_SUBSCRIPTION",
            entityType: "Subscription",
            entityId:   subscriptionId.ToString(),
            ct:         ct);

        return ServiceResult.Success();
    }

    // -------------------------------------------------------------------------
    // Tổng quan gói của hội viên (đã thanh toán, còn hạn)
    // -------------------------------------------------------------------------
    public async Task<ServiceResult<MemberPackageSummaryResponse>> GetPackageSummaryAsync(
        long memberId, CancellationToken ct = default)
    {
        var today = VietnamClock.Today;
        var subs  = (await subRepo.GetByMemberIdAsync(memberId, ct))
            .Where(s => (s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Frozen) && s.EndDate >= today)
            .OrderBy(s => s.StartDate).ThenBy(s => s.Id)
            .ToList();
        var inUse = SubscriptionQueue.PickInUse(subs, today);

        string StateOf(Subscription s) =>
            s.Status == SubscriptionStatus.Frozen ? "FROZEN"
            : s.StartDate > today                 ? "QUEUED"
            : SubscriptionQueue.HasClassesLeft(s) ? "IN_USE"
            : "USED_UP";

        var pending = new List<MemberPendingOrder>();
        foreach (var p in await paymentRepo.GetPendingOnlineByMemberIdAsync(memberId, ct))
        {
            var plan = p.Subscription?.Plan ?? await planRepo.GetByIdAsync(p.Subscription?.PlanId ?? 0, ct);
            pending.Add(new MemberPendingOrder
            {
                PaymentId    = p.Id,
                PaymentCode  = p.PaymentCode,
                PlanId       = p.Subscription?.PlanId ?? 0,
                PlanName     = plan?.Name ?? string.Empty,
                Amount       = p.Amount,
                PurchaseType = p.Subscription?.PurchaseType,
                CreatedAt    = p.CreatedAt,
            });
        }

        var items  = subs.Select(s => new MemberPackageItem { State = StateOf(s), Subscription = MembershipMapper.ToSubscriptionResponse(s) }).ToList();
        var usable = subs.Where(s => StateOf(s) != "USED_UP").ToList();
        var hasUnlimited = usable.Any(s => s.RemainingClasses is null);

        return ServiceResult<MemberPackageSummaryResponse>.Success(new MemberPackageSummaryResponse
        {
            TotalPackages          = usable.Count,
            HasUnlimited           = hasUnlimited,
            TotalRemainingClasses  = hasUnlimited ? null : usable.Sum(s => s.RemainingClasses ?? 0),
            ValidUntil             = usable.Count == 0 ? null : usable.Max(s => s.EndDate),
            NextActivatesOnBooking = inUse is null
                                     && subs.Any(s => StateOf(s) == "USED_UP")
                                     && subs.Any(s => StateOf(s) == "QUEUED"),
            Packages               = items,
            PendingOrders          = pending,
        });
    }
}
