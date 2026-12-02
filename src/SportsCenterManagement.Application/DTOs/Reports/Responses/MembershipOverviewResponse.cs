namespace SportsCenterManagement.Application.DTOs.Reports.Responses;

public sealed class MembershipOverviewResponse
{
    public string PlanCode { get; init; } = default!;
    public string PlanName { get; init; } = default!;
    public int ActiveSubscriptions { get; init; }
    public int ExpiredSubscriptions { get; init; }
    public int PendingSubscriptions { get; init; }
}
