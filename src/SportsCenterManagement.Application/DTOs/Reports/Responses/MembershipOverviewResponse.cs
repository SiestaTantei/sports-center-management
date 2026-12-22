namespace SportsCenterManagement.Application.DTOs.Reports.Responses;

public sealed class MembershipOverviewResponse
{
    public string PlanCode { get; init; } = default!;
    public string PlanName { get; init; } = default!;
    /// <summary>Đang dùng: ACTIVE, đã tới ngày bắt đầu và còn hạn.</summary>
    public int ActiveSubscriptions { get; init; }
    public int ExpiredSubscriptions { get; init; }
    public int PendingSubscriptions { get; init; }
    /// <summary>Đã thanh toán, chờ tới lượt (ngày bắt đầu ở tương lai).</summary>
    public int QueuedSubscriptions { get; init; }
    public int FrozenSubscriptions { get; init; }
}
