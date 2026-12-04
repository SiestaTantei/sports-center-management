using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Domain.Repositories;

public interface ISessionResultRepository : IBaseRepository<SessionResult>
{
    Task<SessionResult?> GetAsync(long sessionId, long memberId, CancellationToken ct = default);
    Task<IReadOnlyList<SessionResult>> GetBySessionAsync(long sessionId, CancellationToken ct = default);
    Task<IReadOnlyList<SessionResult>> GetByMemberAsync(long memberId, CancellationToken ct = default);
}
