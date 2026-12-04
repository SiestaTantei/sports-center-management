using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Repositories;

public sealed class SessionResultRepository(SportsCenterDbContext db)
    : BaseRepository<SessionResult>(db), ISessionResultRepository
{
    public async Task<SessionResult?> GetAsync(long sessionId, long memberId, CancellationToken ct = default) =>
        await Set.AsNoTracking().FirstOrDefaultAsync(x => x.SessionId == sessionId && x.MemberId == memberId, ct);

    public async Task<IReadOnlyList<SessionResult>> GetBySessionAsync(long sessionId, CancellationToken ct = default) =>
        await Set.AsNoTracking()
            .Where(x => x.SessionId == sessionId)
            .OrderBy(x => x.MemberId)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<SessionResult>> GetByMemberAsync(long memberId, CancellationToken ct = default) =>
        await Set.AsNoTracking()
            .Where(x => x.MemberId == memberId)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync(ct);
}
