using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Repositories;

public sealed class SubscriptionRepository(SportsCenterDbContext db)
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

    public override async Task<Subscription?> GetByIdAsync(object id, CancellationToken ct = default) =>
        await Set
            .Include(s => s.Plan)
            .Include(s => s.Member)
            .FirstOrDefaultAsync(s => s.Id == (long)id, ct);
}
