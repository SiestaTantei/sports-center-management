using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Repositories;

public sealed class MembershipPlanRepository(SportsCenterDbContext db)
    : BaseRepository<MembershipPlan>(db), IMembershipPlanRepository
{
    public async Task<IReadOnlyList<MembershipPlan>> GetAllAsync(CancellationToken ct = default) =>
        await Set
            .OrderBy(p => p.Price)
            .ToListAsync(ct);

    public async Task<(IReadOnlyList<MembershipPlan> Items, int TotalCount)> GetPagedAsync(
        int page, int pageSize, bool? isActive, CancellationToken ct = default)
    {
        var query = Set.AsNoTracking().AsQueryable();
        if (isActive.HasValue)
            query = query.Where(p => p.IsActive == isActive.Value);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(p => p.IsActive)
            .ThenBy(p => p.Price)
            .ThenBy(p => p.Code)
            .Skip((Math.Max(page, 1) - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);
        return (items, total);
    }

    public async Task<IReadOnlyList<MembershipPlan>> GetAllActiveAsync(CancellationToken ct = default) =>
        await Set
            .Where(p => p.IsActive)
            .OrderBy(p => p.Price)
            .ToListAsync(ct);

    public async Task<MembershipPlan?> GetByCodeAsync(string code, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(p => p.Code == code, ct);

    public Task<bool> HasSubscriptionsAsync(int planId, CancellationToken ct = default) =>
        Db.Subscriptions.AnyAsync(s => s.PlanId == planId, ct);
}
