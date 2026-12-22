using SportsCenterManagement.Application.DTOs.Memberships.Responses;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Application.Mappers;

public static class MembershipMapper
{
    public static MembershipPlanResponse ToPlanResponse(MembershipPlan plan) => new()
    {
        PlanId       = plan.Id,
        Code         = plan.Code,
        Name         = plan.Name,
        Description  = plan.Description,
        DurationDays = plan.DurationDays,
        MaxClasses   = plan.MaxClasses,
        Price        = plan.Price,
        Benefits     = plan.Benefits,
        IsActive     = plan.IsActive,
    };

    public static SubscriptionResponse ToSubscriptionResponse(Subscription sub) => new()
    {
        SubscriptionId   = sub.Id,
        MemberId         = sub.MemberId,
        MemberName       = sub.Member?.FullName ?? string.Empty,
        PlanId           = sub.PlanId,
        PlanName         = sub.Plan?.Name ?? string.Empty,
        StartDate        = sub.StartDate,
        EndDate          = sub.EndDate,
        RemainingClasses = sub.RemainingClasses,
        Status           = sub.Status,
        FrozenAt         = sub.FrozenAt,
        FrozenUntil      = sub.FrozenUntil,
        FrozenDaysUsed   = sub.FrozenDaysUsed,
        FreezeReason     = sub.FreezeReason,
        CreatedAt        = sub.CreatedAt,
        PurchaseType       = sub.PurchaseType,
        CarriedOverClasses = sub.CarriedOverClasses,
        PlanMaxClasses     = sub.Plan?.MaxClasses,
        PlanDurationDays   = sub.Plan?.DurationDays ?? 0,
    };
}
