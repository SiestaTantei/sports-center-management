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
    public int FrozenDaysUsed { get; init; }
    public string? FreezeReason { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    /// <summary>NEW | RENEW | UPGRADE (null với dữ liệu cũ).</summary>
    public string? PurchaseType { get; init; }
    /// <summary>Số buổi chuyển từ gói trước (đã cộng vào RemainingClasses).</summary>
    public int CarriedOverClasses { get; init; }
    /// <summary>Tổng buổi của gói (null = không giới hạn) — để UI vẽ tiến độ đã dùng / tổng.</summary>
    public int? PlanMaxClasses { get; init; }
    public int PlanDurationDays { get; init; }
}
