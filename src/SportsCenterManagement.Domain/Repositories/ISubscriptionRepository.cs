using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Domain.Repositories;

public interface ISubscriptionRepository : IBaseRepository<Subscription>
{
    Task<Subscription?> LockByIdAsync(long subscriptionId, CancellationToken ct = default);
    Task<Subscription?> LockEligibleForBookingAsync(long memberId, DateOnly classDate, CancellationToken ct = default);
    Task<Subscription?> GetActiveByMemberIdAsync(long memberId, CancellationToken ct = default);
    Task<IReadOnlyList<Subscription>> GetByMemberIdAsync(long memberId, CancellationToken ct = default);
    Task<(IReadOnlyList<Subscription> Items, int TotalCount)> GetPagedAsync(
        long? memberId, string? status, int page, int pageSize, CancellationToken ct = default);

    // ── Flow 3 ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Gói ACTIVE có end_date xa nhất (≥ <paramref name="onOrAfter"/>) của member, bỏ qua <paramref name="excludeId"/>.
    /// Dùng để nối tiếp ngày khi gia hạn sớm.
    /// </summary>
    Task<Subscription?> GetLatestActiveAsync(
        long memberId, DateOnly onOrAfter, long? excludeId = null, CancellationToken ct = default);

    // ── Flow 2 (Booking) ─────────────────────────────────────────────────────

    /// <summary>
    /// Gói ACTIVE của member dùng được để đặt buổi học vào ngày <paramref name="sessionDate"/>
    /// (start_date ≤ ngày học ≤ end_date, còn lượt hoặc không giới hạn lượt).
    /// Nhiều gói hợp lệ ⇒ ưu tiên gói hết hạn sớm nhất.
    /// </summary>
    Task<Subscription?> GetUsableForBookingAsync(long memberId, DateOnly sessionDate, CancellationToken ct = default);

    /// <summary>Chuyển mọi gói ACTIVE có end_date &lt; <paramref name="today"/> sang EXPIRED. Trả về số dòng.</summary>
    Task<int> ExpireEndedAsync(DateOnly today, CancellationToken ct = default);

    /// <summary>Id các gói FROZEN đã tới ngày kết thúc bảo lưu (frozen_until &lt;= today).</summary>
    Task<IReadOnlyList<long>> GetFrozenDueIdsAsync(DateOnly today, CancellationToken ct = default);

    /// <summary>Gói ACTIVE đã qua end_date (&lt; <paramref name="today"/>) mà còn buổi chưa dùng — để chuyển buổi dư trước khi EXPIRED.</summary>
    Task<IReadOnlyList<Subscription>> GetEndedWithRemainingClassesAsync(DateOnly today, CancellationToken ct = default);

    /// <summary>Gói ACTIVE đã qua end_date (&lt; <paramref name="today"/>) — để báo hội viên trước khi chuyển EXPIRED.</summary>
    Task<IReadOnlyList<Subscription>> GetEndedActiveAsync(DateOnly today, CancellationToken ct = default);
    Task<IReadOnlyList<Subscription>> GetActiveEndingOnAsync(DateOnly endDate, CancellationToken ct = default);
}
