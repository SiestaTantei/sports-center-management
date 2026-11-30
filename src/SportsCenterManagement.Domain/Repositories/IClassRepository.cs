using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Domain.Repositories;

public interface IClassRepository : IBaseRepository<Class>
{
    Task<IReadOnlyList<Class>> GetAllActiveAsync(CancellationToken ct = default);
    Task<Class?> GetByCodeAsync(string code, CancellationToken ct = default);
}
