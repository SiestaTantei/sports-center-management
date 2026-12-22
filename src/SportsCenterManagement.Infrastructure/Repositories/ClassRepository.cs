using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Repositories;

public sealed class ClassRepository(SportsCenterDbContext db)
    : BaseRepository<Class>(db), IClassRepository
{
    public async Task<IReadOnlyList<Class>> GetByDefaultRoomAsync(int roomId, CancellationToken ct = default) =>
        await Set.Where(c => c.DefaultRoomId == roomId).OrderBy(c => c.Name).ToListAsync(ct);

    public async Task<IReadOnlyList<Class>> GetByDefaultCoachAsync(long coachId, CancellationToken ct = default) =>
        await Set.Where(c => c.DefaultCoachId == coachId).OrderBy(c => c.Name).ToListAsync(ct);

    public async Task<IReadOnlyList<Class>> GetAllActiveAsync(CancellationToken ct = default) =>
        await Set
            .Include(c => c.Sport)
            .Include(c => c.DefaultCoach)
            .Include(c => c.DefaultRoom)
            .Where(c => c.Status == ClassStatus.Active)
            .OrderBy(c => c.Name)
            .ToListAsync(ct);

    public async Task<Class?> GetByCodeAsync(string code, CancellationToken ct = default) =>
        await Set
            .Include(c => c.Sport)
            .Include(c => c.DefaultCoach)
            .Include(c => c.DefaultRoom)
            .FirstOrDefaultAsync(c => c.Code.ToLower() == code.Trim().ToLower(), ct);

    public async Task<Class?> GetByIdWithDetailsAsync(int classId, CancellationToken ct = default) =>
        await Set
            .Include(c => c.Sport)
            .Include(c => c.DefaultCoach)
            .Include(c => c.DefaultRoom)
            .FirstOrDefaultAsync(c => c.Id == classId, ct);

    public async Task<(IReadOnlyList<Class> Items, int TotalCount)> GetPagedAsync(
        int? sportId,
        long? coachId,
        string? level,
        string? status,
        string? keyword,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var query = Set
            .Include(c => c.Sport)
            .Include(c => c.DefaultCoach)
            .Include(c => c.DefaultRoom)
            .AsQueryable();

        if (sportId.HasValue)
            query = query.Where(c => c.SportId == sportId.Value);

        if (coachId.HasValue)
            query = query.Where(c => c.DefaultCoachId == coachId.Value);

        if (!string.IsNullOrWhiteSpace(level))
            query = query.Where(c => c.Level == level.Trim().ToUpper());

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(c => c.Status == status.Trim().ToUpper());

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var kw = keyword.Trim().ToLower();
            query = query.Where(c =>
                c.Code.ToLower().Contains(kw) ||
                c.Name.ToLower().Contains(kw) ||
                (c.Description != null && c.Description.ToLower().Contains(kw)));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(c => c.Code)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }
}
