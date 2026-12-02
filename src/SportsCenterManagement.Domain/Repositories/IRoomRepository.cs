using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Domain.Repositories;

public interface IRoomRepository : IBaseRepository<Room>
{
    Task<IReadOnlyList<Room>> GetAllAsync(string? status = null, string? keyword = null, CancellationToken ct = default);
    Task<Room?> GetByCodeAsync(string code, CancellationToken ct = default);
}
