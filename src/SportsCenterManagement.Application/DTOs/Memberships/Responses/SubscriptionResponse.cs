namespace SportsCenterManagement.Application.DTOs.Memberships.Responses;

public sealed class SubscriptionResponse
{
    public long SubscriptionId { get; init; }
    public long MemberId { get; init; }
    public string MemberName { get; init; } = default!;
    public int PlanId { get; init; }
    public string PlanName { get; init; } = default!;
    public DateOnly StartDate { get; init; }
    public DateOnly EndDate { get; init; }
    public int? RemainingClasses { get; init; }
    public string Status { get; init; } = default!;
    public DateOnly? FrozenAt { get; init; }
    public DateOnly? FrozenUntil { get; init; }
    public string? FreezeReason { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}
