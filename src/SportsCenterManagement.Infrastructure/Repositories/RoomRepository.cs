using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Repositories;

public sealed class RoomRepository(SportsCenterDbContext db)
    : BaseRepository<Room>(db), IRoomRepository
{
    public async Task<IReadOnlyList<Room>> GetAllAsync(
        string? status = null, string? keyword = null, CancellationToken ct = default)
    {
        var query = Set.AsQueryable();

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(r => r.Status == status.Trim().ToUpper());

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var kw = keyword.Trim().ToLower();
            query = query.Where(r =>
                r.Code.ToLower().Contains(kw) ||
                r.Name.ToLower().Contains(kw) ||
                (r.Location != null && r.Location.ToLower().Contains(kw)));
        }

        return await query
            .OrderBy(r => r.Code)
            .ToListAsync(ct);
    }

    public async Task<Room?> GetByCodeAsync(string code, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(r => r.Code.ToLower() == code.Trim().ToLower(), ct);
}
