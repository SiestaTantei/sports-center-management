namespace SportsCenterManagement.Application.DTOs.Memberships.Responses;

public sealed class MembershipPlanResponse
{
    public int PlanId { get; init; }
    public string Code { get; init; } = default!;
    public string Name { get; init; } = default!;
    public string? Description { get; init; }
    public int DurationDays { get; init; }
    public int? MaxClasses { get; init; }
    public decimal Price { get; init; }
    public string Benefits { get; init; } = "[]";
    public bool IsActive { get; init; }
}
