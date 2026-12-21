namespace SportsCenterManagement.Application.DTOs.Memberships.Responses;

/// <summary>
/// Tổng quan các gói hội viên đã thanh toán còn hạn: đang dùng, đã hết buổi, đang chờ tới lượt.
/// Backend tính sẵn mọi con số — UI chỉ hiển thị.
/// </summary>
public sealed class MemberPackageSummaryResponse
{
    /// <summary>Số gói đã thanh toán còn dùng được (không tính gói đã hết buổi).</summary>
    public int TotalPackages { get; init; }
    /// <summary>Tổng buổi còn lại của mọi gói còn dùng được; null nếu có gói không giới hạn buổi.</summary>
    public int? TotalRemainingClasses { get; init; }
    public bool HasUnlimited { get; init; }
    /// <summary>Ngày cuối cùng còn tập được (gói xếp hàng cuối cùng).</summary>
    public DateOnly? ValidUntil { get; init; }
    /// <summary>Gói trong hạn đã hết buổi và có gói kế tiếp ⇒ gói kế tiếp tự kích hoạt khi đặt lớp.</summary>
    public bool NextActivatesOnBooking { get; init; }
    public IReadOnlyList<MemberPackageItem> Packages { get; init; } = [];
    /// <summary>Đơn mua online đang chờ thanh toán (chưa tính vào số gói / số buổi).</summary>
    public IReadOnlyList<MemberPendingOrder> PendingOrders { get; init; } = [];
}

public sealed class MemberPendingOrder
{
    public long PaymentId { get; init; }
    public string PaymentCode { get; init; } = default!;
    public int PlanId { get; init; }
    public string PlanName { get; init; } = default!;
    public decimal Amount { get; init; }
    /// <summary>NEW | RENEW | UPGRADE.</summary>
    public string? PurchaseType { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

public sealed class MemberPackageItem
{
    /// <summary>IN_USE | USED_UP | FROZEN | QUEUED.</summary>
    public string State { get; init; } = default!;
    public SubscriptionResponse Subscription { get; init; } = default!;
}
