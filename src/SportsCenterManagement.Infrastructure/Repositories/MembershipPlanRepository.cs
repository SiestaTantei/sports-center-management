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
