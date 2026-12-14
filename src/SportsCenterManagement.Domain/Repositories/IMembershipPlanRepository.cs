using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Domain.Repositories;

public interface IMembershipPlanRepository : IBaseRepository<MembershipPlan>
{
    Task<IReadOnlyList<MembershipPlan>> GetAllAsync(CancellationToken ct = default);
    Task<IReadOnlyList<MembershipPlan>> GetAllActiveAsync(CancellationToken ct = default);
    Task<MembershipPlan?> GetByCodeAsync(string code, CancellationToken ct = default);
    Task<bool> HasSubscriptionsAsync(int planId, CancellationToken ct = default);
}
