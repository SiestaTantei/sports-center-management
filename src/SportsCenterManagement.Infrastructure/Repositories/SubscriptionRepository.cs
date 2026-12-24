using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Infrastructure.Realtime;

namespace SportsCenterManagement.Infrastructure.Repositories;

public sealed class SubscriptionRepository(SportsCenterDbContext db, RealtimeChangeCollector realtime)
    : BaseRepository<Subscription>(db), ISubscriptionRepository
{
    public Task<Subscription?> LockByIdAsync(long subscriptionId, CancellationToken ct = default) =>
        Db.Subscriptions.FromSqlInterpolated($"SELECT * FROM subscriptions WHERE id = {subscriptionId} FOR UPDATE")
            .SingleOrDefaultAsync(ct);

    public Task<Subscription?> LockEligibleForBookingAsync(long memberId, DateOnly classDate, CancellationToken ct = default) =>
        Db.Subscriptions.FromSqlInterpolated($"""
            SELECT * FROM subscriptions
            WHERE member_id = {memberId} AND status = 'ACTIVE'
              AND start_date <= {classDate} AND end_date >= {classDate}
              AND (remaining_classes IS NULL OR remaining_classes > 0)
            ORDER BY end_date DESC, id DESC
            LIMIT 1 FOR UPDATE
            """).SingleOrDefaultAsync(ct);

    public async Task<Subscription?> GetActiveByMemberIdAsync(long memberId, CancellationToken ct = default) =>
        await Set
            .Include(s => s.Plan)
            .Include(s => s.Member)
            .Where(s => s.MemberId == memberId && s.Status == SubscriptionStatus.Active)
            .OrderByDescending(s => s.EndDate)
            .FirstOrDefaultAsync(ct);

    public async Task<Subscription?> GetUsableForBookingAsync(
        long memberId, DateOnly sessionDate, CancellationToken ct = default) =>
        await Set
            .Where(s => s.MemberId == memberId
                     && s.Status == SubscriptionStatus.Active
                     && s.StartDate <= sessionDate
                     && s.EndDate >= sessionDate
                     && (s.RemainingClasses == null || s.RemainingClasses > 0))
            .OrderBy(s => s.EndDate)
            .ThenBy(s => s.Id)
            .FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<Subscription>> GetByMemberIdAsync(long memberId, CancellationToken ct = default) =>
        await Set
            .Include(s => s.Plan)
            .Where(s => s.MemberId == memberId)
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync(ct);

    public async Task<(IReadOnlyList<Subscription> Items, int TotalCount)> GetPagedAsync(
        long? memberId, string? status, int page, int pageSize, CancellationToken ct = default)
    {
        var query = Set
            .Include(s => s.Plan)
            .Include(s => s.Member)
            .AsQueryable();

        if (memberId.HasValue)
            query = query.Where(s => s.MemberId == memberId.Value);

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(s => s.Status == status);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(s => s.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    public async Task<Subscription?> GetLatestActiveAsync(
        long memberId, DateOnly onOrAfter, long? excludeId = null, CancellationToken ct = default) =>
        await Set
            .Where(s => s.MemberId == memberId
                     && (s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Frozen)
                     && s.EndDate >= onOrAfter
                     && (excludeId == null || s.Id != excludeId))
            .OrderByDescending(s => s.EndDate)
            .FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<Subscription>> GetEndedWithRemainingClassesAsync(
        DateOnly today, CancellationToken ct = default) =>
        await Set
            .Include(s => s.Plan)
            .Where(s => s.Status == SubscriptionStatus.Active
                     && s.EndDate < today
                     && s.RemainingClasses > 0)
            .OrderBy(s => s.MemberId).ThenBy(s => s.EndDate)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Subscription>> GetEndedActiveAsync(
        DateOnly today, CancellationToken ct = default) =>
        await Set
            .Include(s => s.Plan)
            .Where(s => s.Status == SubscriptionStatus.Active && s.EndDate < today)
            .OrderBy(s => s.MemberId).ThenBy(s => s.EndDate)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<long>> GetFrozenDueIdsAsync(DateOnly today, CancellationToken ct = default) =>
        await Set.AsNoTracking()
            .Where(s => s.Status == SubscriptionStatus.Frozen && s.FrozenUntil != null && s.FrozenUntil <= today)
            .OrderBy(s => s.Id)
            .Select(s => s.Id)
            .ToListAsync(ct);

    public async Task<int> ExpireEndedAsync(DateOnly today, CancellationToken ct = default)
    {
        var count = await Set
            .Where(s => s.Status == SubscriptionStatus.Active && s.EndDate < today)
            .ExecuteUpdateAsync(u => u
                .SetProperty(s => s.Status, SubscriptionStatus.Expired)
                .SetProperty(s => s.UpdatedAt, DateTimeOffset.UtcNow), ct);
        // ExecuteUpdate không qua change tracker ⇒ báo realtime thủ công.
        if (count > 0) await MarkRealtimeAsync(nameof(Subscription), ct);
        return count;
    }

    private async Task MarkRealtimeAsync(string entity, CancellationToken ct)
    {
        realtime.MarkChanged(entity);
        if (Db.Database.CurrentTransaction is null) await realtime.FlushAsync(ct);
    }

    public async Task<IReadOnlyList<Subscription>> GetActiveEndingOnAsync(DateOnly endDate, CancellationToken ct = default) =>
        await Set.Include(s => s.Member).Include(s => s.Plan)
            .Where(s => s.Status == SubscriptionStatus.Active && s.EndDate == endDate)
            .ToListAsync(ct);

    public override async Task<Subscription?> GetByIdAsync(object id, CancellationToken ct = default) =>
        await Set
            .Include(s => s.Plan)
            .Include(s => s.Member)
            .FirstOrDefaultAsync(s => s.Id == (long)id, ct);
}
