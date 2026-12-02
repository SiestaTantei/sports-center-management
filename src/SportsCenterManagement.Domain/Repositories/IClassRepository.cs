using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Domain.Repositories;

public interface IClassRepository : IBaseRepository<Class>
{
    Task<IReadOnlyList<Class>> GetAllActiveAsync(CancellationToken ct = default);
    Task<Class?> GetByCodeAsync(string code, CancellationToken ct = default);
    Task<Class?> GetByIdWithDetailsAsync(int classId, CancellationToken ct = default);
    Task<(IReadOnlyList<Class> Items, int TotalCount)> GetPagedAsync(
        int? sportId,
        long? coachId,
        string? level,
        string? status,
        string? keyword,
        int page,
        int pageSize,
        CancellationToken ct = default);
}
