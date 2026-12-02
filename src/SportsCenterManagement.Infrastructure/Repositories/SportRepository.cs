using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Repositories;

public sealed class SportRepository(SportsCenterDbContext db)
    : BaseRepository<Sport>(db), ISportRepository
{
    public async Task<IReadOnlyList<Sport>> GetAllAsync(
        bool? isActive = null, string? keyword = null, CancellationToken ct = default)
    {
        var query = Set.AsQueryable();

        if (isActive.HasValue)
            query = query.Where(s => s.IsActive == isActive.Value);

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var kw = keyword.Trim().ToLower();
            query = query.Where(s =>
                s.Code.ToLower().Contains(kw) ||
                s.Name.ToLower().Contains(kw) ||
                (s.Description != null && s.Description.ToLower().Contains(kw)));
        }

        return await query
            .OrderBy(s => s.Name)
            .ToListAsync(ct);
    }

    public async Task<Sport?> GetByCodeAsync(string code, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(s => s.Code.ToLower() == code.Trim().ToLower(), ct);

    public async Task<bool> HasClassesAsync(int sportId, CancellationToken ct = default) =>
        await Db.Classes.AnyAsync(c => c.SportId == sportId, ct);
}
