using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Domain.Repositories;

public interface ISubscriptionRepository : IBaseRepository<Subscription>
{
    Task<Subscription?> GetActiveByMemberIdAsync(long memberId, CancellationToken ct = default);
    Task<IReadOnlyList<Subscription>> GetByMemberIdAsync(long memberId, CancellationToken ct = default);
    Task<(IReadOnlyList<Subscription> Items, int TotalCount)> GetPagedAsync(
        long? memberId, string? status, int page, int pageSize, CancellationToken ct = default);
}
