using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Domain.Repositories;

public interface ISupportRequestRepository : IBaseRepository<SupportRequest>
{
    Task<SupportRequest?> GetByIdWithDetailsAsync(long id, CancellationToken ct = default);
    Task<(IReadOnlyList<SupportRequest> Items, int TotalCount)> GetPagedAsync(
        string? status,
        string? priority,
        string? category,
        long? memberId,
        string? keyword,
        int page,
        int pageSize,
        CancellationToken ct = default);
}
