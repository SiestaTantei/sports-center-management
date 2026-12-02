using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Domain.Repositories;

public interface ISportRepository : IBaseRepository<Sport>
{
    Task<IReadOnlyList<Sport>> GetAllAsync(bool? isActive = null, string? keyword = null, CancellationToken ct = default);
    Task<Sport?> GetByCodeAsync(string code, CancellationToken ct = default);
    Task<bool> HasClassesAsync(int sportId, CancellationToken ct = default);
}
