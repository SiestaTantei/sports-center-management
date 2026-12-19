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
    IUnitOfWork?              unitOfWork = null) : IMembershipService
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
        IEnumerable<MembershipPlan> all = await planRepo.GetAllAsync(ct);
        if (isActive.HasValue)
            all = all.Where(p => p.IsActive == isActive.Value);
        var filtered = all.ToList();

        var totalCount = filtered.Count;
        var items = filtered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(MembershipMapper.ToPlanResponse)
            .ToList();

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
            StartDate            = startDate,
            EndDate              = endDate,
            RemainingClasses     = plan.MaxClasses,
            Status               = SubscriptionStatus.Active,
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
        var sub = activeSubs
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
        var sub = await subRepo.GetByIdAsync(subscriptionId, ct);
        if (sub is null)
            return ServiceResult<SubscriptionResponse>.Failure(
                ErrorCodes.SubscriptionNotFound, "Không tìm thấy đăng ký gói tập.");

        if (sub.Status != SubscriptionStatus.Active)
            return ServiceResult<SubscriptionResponse>.Failure(
                ErrorCodes.SubscriptionStatusConflict,
                $"Chỉ có thể bảo lưu gói tập đang ACTIVE (trạng thái hiện tại: {sub.Status}).");

        var today = VietnamClock.Today;
        if (sub.EndDate < today)
            return ServiceResult<SubscriptionResponse>.Failure(
                ErrorCodes.SubscriptionExpired, "Gói tập đã quá ngày hết hạn, không thể bảo lưu.");

        if (request.FrozenUntil.HasValue && request.FrozenUntil.Value <= today)
            return ServiceResult<SubscriptionResponse>.Failure(
                ErrorCodes.ValidationError, "Ngày kết thúc bảo lưu dự kiến phải sau ngày hôm nay.");

        sub.Status       = SubscriptionStatus.Frozen;
        sub.FrozenAt     = today;
        sub.FrozenUntil  = request.FrozenUntil;
        sub.FreezeReason = request.Reason?.Trim();
        sub.UpdatedAt    = DateTimeOffset.UtcNow;

        subRepo.Update(sub);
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
            }),
            ct: ct);

        return ServiceResult<SubscriptionResponse>.Success(MembershipMapper.ToSubscriptionResponse(sub));
    }

    public async Task<ServiceResult<SubscriptionResponse>> UnfreezeSubscriptionAsync(
        long subscriptionId, long actorId, CancellationToken ct = default)
    {
        var sub = await subRepo.GetByIdAsync(subscriptionId, ct);
        if (sub is null)
            return ServiceResult<SubscriptionResponse>.Failure(
                ErrorCodes.SubscriptionNotFound, "Không tìm thấy đăng ký gói tập.");

        if (sub.Status != SubscriptionStatus.Frozen)
            return ServiceResult<SubscriptionResponse>.Failure(
                ErrorCodes.SubscriptionStatusConflict,
                $"Gói tập hiện không ở trạng thái bảo lưu FROZEN (hiện tại: {sub.Status}).");

        var today      = VietnamClock.Today;
        var frozenFrom = sub.FrozenAt ?? today;
        var frozenDays = Math.Max(0, today.DayNumber - frozenFrom.DayNumber);

        var oldEndDate   = sub.EndDate;
        sub.EndDate      = sub.EndDate.AddDays(frozenDays);
        sub.Status       = SubscriptionStatus.Active;
        sub.FrozenAt     = null;
        sub.FrozenUntil  = null;
        sub.FreezeReason = null;
        sub.UpdatedAt    = DateTimeOffset.UtcNow;

        subRepo.Update(sub);

        // Gói gia hạn đã xếp nối đuôi sau gói này phải lùi theo số ngày bảo lưu,
        // nếu không hai gói sẽ chồng ngày và hội viên mất phần ngày của gói sau.
        var shifted = new List<object>();
        if (frozenDays > 0)
        {
            var queued = (await subRepo.GetByMemberIdAsync(sub.MemberId, ct))
                .Where(s => s.Id != sub.Id
                         && s.StartDate > oldEndDate
                         && (s.Status == SubscriptionStatus.Active
                          || s.Status == SubscriptionStatus.PendingPayment
                          || s.Status == SubscriptionStatus.Frozen))
                .OrderBy(s => s.StartDate);
            foreach (var next in queued)
            {
                var oldStart = next.StartDate;
                next.StartDate = next.StartDate.AddDays(frozenDays);
                next.EndDate   = next.EndDate.AddDays(frozenDays);
                next.UpdatedAt = sub.UpdatedAt;
                subRepo.Update(next);
                shifted.Add(new { next.Id, OldStartDate = oldStart.ToString("yyyy-MM-dd"), NewStartDate = next.StartDate.ToString("yyyy-MM-dd") });
            }
        }

        await subRepo.SaveChangesAsync(ct);

        await auditLogRepo.LogAsync(
            actorId:    actorId,
            action:     "UNFREEZE_SUBSCRIPTION",
            entityType: "Subscription",
            entityId:   subscriptionId.ToString(),
            oldValues:  JsonSerializer.Serialize(new { Status = SubscriptionStatus.Frozen, EndDate = oldEndDate.ToString("yyyy-MM-dd") }),
            newValues:  JsonSerializer.Serialize(new { sub.Status, EndDate = sub.EndDate.ToString("yyyy-MM-dd"), ExtendedDays = frozenDays, ShiftedSubscriptions = shifted }),
            ct:         ct);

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

        if (sub.Status is SubscriptionStatus.Cancelled or SubscriptionStatus.Expired)
            return ServiceResult.Failure(ErrorCodes.Conflict, $"Không thể huỷ: trạng thái hiện tại là '{sub.Status}'.");

        sub.Status    = SubscriptionStatus.Cancelled;
        sub.UpdatedAt = DateTimeOffset.UtcNow;
        subRepo.Update(sub);
        await subRepo.SaveChangesAsync(ct);

        await auditLogRepo.LogAsync(
            actorId:    actorId,
            action:     "CANCEL_SUBSCRIPTION",
            entityType: "Subscription",
            entityId:   subscriptionId.ToString(),
            ct:         ct);

        return ServiceResult.Success();
    }

    // -------------------------------------------------------------------------
    // Subscriptions â€” nÄƒng cáº¥p gÃ³i (upgrade)
    //   - TÃ­nh tiá»n cÃ²n láº¡i cá»§a gÃ³i cÆ°: giáº¯c má»¯c tÃ­nh theo cÃ´ng thiÃªc:
    //       tiÃ»½n cÃ²n láº¡i = giá gÃ³i cÆ° × (buá»•i cÃ²n láº¡i / tÄng buá»•i cá»§a gÃ³i cÆ°)
    //   - GÃ³i mÃ³i báº¯t Ä‘áº§u tÆ« ngÃ y nâng cáº¥p, hÐ¡n sá»¯ dÃ¹ng tÆ« ngÃ y Ä‘Ã³.
    //   - Chá»‰ cho phép nÄƒng cáº¥p sang gÃ³i má»¯c giá cao hÆ¡n gÃ³i hiá»‡n táº¡i.
    // -------------------------------------------------------------------------
    public async Task<ServiceResult<UpgradeSubscriptionResult>> UpgradeSubscriptionAsync(
        long memberId, int newPlanId, long actorId, CancellationToken ct = default)
    {
        // 1. Lá»§y gÃ³i Ä‘ang hoáº¡t Ä‘á»™ng cÁ»§a há»c viÃªn
        var current = await subRepo.GetActiveByMemberIdAsync(memberId, ct);
        if (current is null)
            return ServiceResult<UpgradeSubscriptionResult>.Failure(
                ErrorCodes.NoActiveSubscription, "Há»c viÃªn khÃ´ng cÃ³ gÃ³i táº­p Ä‘ang hoáº¡t Ä‘á»™ng Ä‘á»ƒ nâng cáº¥p.");

        // 2. Lá»§y chi tiáº¿t gÃ³i cÆ°
        var oldPlan = await planRepo.GetByIdAsync(current.PlanId, ct);
        if (oldPlan is null)
            return ServiceResult<UpgradeSubscriptionResult>.Failure(
                ErrorCodes.PlanNotFound, "KhÃ´ng tÃ¬m tháº¥y gÃ³i hiá»‡n táº¡i.");

        // 3. Lá»§y chi tiáº¿t gÃ³i mÃ³i
        var newPlan = await planRepo.GetByIdAsync(newPlanId, ct);
        if (newPlan is null)
            return ServiceResult<UpgradeSubscriptionResult>.Failure(
                ErrorCodes.PlanNotFound, "KhÃ´ng tÃ¬m tháº¥y gÃ³i mÃ³i.");
        if (!newPlan.IsActive)
            return ServiceResult<UpgradeSubscriptionResult>.Failure(
                ErrorCodes.PlanInactive, "GÃ³i mÃ³i khÃ´ng cÃ²n hoáº¡t Ä‘á»™ng.");

        // 4. Kiá»m tra nÄƒng cáº¥p: gÃ³i mÃ³i phÃ£i co giá cao hÆ¡n gÃ³i cÆ°
        if (newPlan.Price <= oldPlan.Price)
            return ServiceResult<UpgradeSubscriptionResult>.Failure(
                ErrorCodes.SubscriptionUpgradeIneligible,
                "Chá»‰ cÃ³ thá»ƒ nâng cáº¥p sang gÃ³i co giá cao hÆ¡n gÃ³i hiá»‡n táº¡i.");

        // 5. TÃ­nh tiá»½n cÃ²n láº¡i cÁ»§a gÃ³i cÆ°
        //    tiÁ»½n cÃ²n láº¡i = giá gÃ³i cÆ° × (buá»•i cÃ²n láº¡i / tÄng buá»•i)
        //    Náº¿u gÃ³i cÆ° khÃ´ng giá»›i háº¡n buá»•i (MaxClasses == null) Ã­ khÃ´ng thá»ƒ tÃ­nh tiá»½n cÃ²n láº¡i.
        var oldUsedClasses = 0;
        decimal creditAmount = 0m;

        if (oldPlan.MaxClasses.HasValue && oldPlan.MaxClasses.Value > 0
            && current.RemainingClasses.HasValue && current.RemainingClasses.Value > 0)
        {
            // Goi gioi han buoi -> tinh theo so buoi con lai.
            oldUsedClasses   = oldPlan.MaxClasses.Value - current.RemainingClasses.Value;
            var pricePerSession = oldPlan.Price / oldPlan.MaxClasses.Value;
            creditAmount     = pricePerSession * current.RemainingClasses.Value;
        }
        else if (oldPlan.DurationDays > 0)
        {
            // Goi khong gioi han buoi (RemainingClasses = null) -> quy doi theo so ngay con lai.
            var totalDays     = oldPlan.DurationDays;
            var remainingDays = current.EndDate.DayNumber - VietnamClock.Today.DayNumber + 1;
            if (remainingDays < 0) remainingDays = 0;
            if (remainingDays > totalDays) remainingDays = totalDays;
            creditAmount = oldPlan.Price * remainingDays / totalDays;
        }

        if (creditAmount < 0m) creditAmount = 0m;
        if (creditAmount > oldPlan.Price) creditAmount = oldPlan.Price;

        // 6. TÃ­nh chÃªnh lá»¥ch phÃ£i trá» thÃªm
        var amountDue = newPlan.Price - creditAmount;
        if (amountDue < 0m) amountDue = 0m;

        // 7. TÃ¡o gÃ³i mÃ³i bÁº­t Ä‘áº§u tÆ« hÃ´m nay
        var today   = VietnamClock.Today;
        var endDate = today.AddDays(newPlan.DurationDays - 1);
        var now     = DateTimeOffset.UtcNow;

        var newSub = new Subscription
        {
            MemberId             = memberId,
            PlanId               = newPlanId,
            SourceSubscriptionId = current.Id,
            StartDate            = today,
            EndDate              = endDate,
            RemainingClasses     = newPlan.MaxClasses,
            Status               = amountDue > 0m ? SubscriptionStatus.PendingPayment : SubscriptionStatus.Active,
            CreatedBy            = actorId,
            CreatedAt            = now,
            UpdatedAt            = now,
        };

        await subRepo.AddAsync(newSub, ct);
        await subRepo.SaveChangesAsync(ct);

        // 8. Huá»· gÃ³i cÆ° (Ã§a há»c viÃªn sá»¯ dÃ»ng gÃ³i mÃ³i tÆ« ngÃ y hÃ´m nay)
        current.Status    = SubscriptionStatus.Cancelled;
        current.UpdatedAt = now;
        subRepo.Update(current);
        await subRepo.SaveChangesAsync(ct);

        var created = await subRepo.GetByIdAsync(newSub.Id, ct);

        // 7b. Difference to collect: create a PENDING payment of exactly the difference so the
        //     existing counter / online QR flow charges the already-discounted amount.
        if (amountDue > 0m)
        {
            var paymentId = await paymentRepo.NextIdAsync(ct);
            var upgradePayment = new Payment
            {
                Id             = paymentId,
                PaymentCode    = $"PAY-{VietnamClock.Now:yyyyMM}-{paymentId:D4}",
                SubscriptionId = newSub.Id,
                MemberId       = memberId,
                Amount         = amountDue,
                PaymentMethod  = PaymentMethod.OnlineGateway,
                Status         = PaymentStatus.Pending,
                Note           = $"Nang cap goi {oldPlan.Name} -> {newPlan.Name}. "
                               + $"Da tru {creditAmount:N0}d con lai cua goi cu, can thu them {amountDue:N0}d.",
                CreatedAt      = now,
                UpdatedAt      = now,
            };
            await paymentRepo.AddAsync(upgradePayment, ct);
            await paymentRepo.SaveChangesAsync(ct);
        }

        await auditLogRepo.LogAsync(
            actorId:    actorId,
            action:     "UPGRADE_SUBSCRIPTION",
            entityType: "Subscription",
            entityId:   newSub.Id.ToString(),
            oldValues:  JsonSerializer.Serialize(new { oldSubId = current.Id, oldPlanId = current.PlanId }),
            newValues:  JsonSerializer.Serialize(new
            {
                newSub.Id,
                newSub.PlanId,
                StartDate = newSub.StartDate.ToString("yyyy-MM-dd"),
                EndDate   = newSub.EndDate.ToString("yyyy-MM-dd"),
                Credit    = creditAmount,
                AmountDue = amountDue,
                OldRemainingClasses = current.RemainingClasses,
            }),
            ct: ct);

        return ServiceResult<UpgradeSubscriptionResult>.Success(new UpgradeSubscriptionResult
        {
            SubscriptionId     = newSub.Id,
            MemberId           = memberId,
            MemberName         = current.Member?.FullName ?? string.Empty,
            OldPlanId          = oldPlan.Id,
            OldPlanName        = oldPlan.Name,
            OldMaxClasses      = oldPlan.MaxClasses,
            OldRemainingClasses= current.RemainingClasses,
            OldUsedClasses     = oldUsedClasses,
            OldPrice           = oldPlan.Price,
            CreditAmount       = creditAmount,
            NewPlanId          = newPlan.Id,
            NewPlanName        = newPlan.Name,
            NewMaxClasses      = newPlan.MaxClasses,
            NewPrice           = newPlan.Price,
            AmountDue          = amountDue,
            StartDate          = today,
            EndDate            = endDate,
            Status             = newSub.Status,
        });
    }
}
