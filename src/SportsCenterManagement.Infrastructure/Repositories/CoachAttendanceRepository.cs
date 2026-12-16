using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Repositories;

public sealed class CoachAttendanceRepository(SportsCenterDbContext db)
    : BaseRepository<CoachAttendance>(db), ICoachAttendanceRepository
{
    public async Task<IReadOnlyList<ClassSession>> GetSessionsInRangeAsync(
        DateTimeOffset from, DateTimeOffset to, string? keyword, CancellationToken ct = default)
    {
        var query = Db.ClassSessions
            .AsNoTracking()
            .Include(s => s.Class)
            .Include(s => s.Room)
            .Include(s => s.Coach)
            .Where(s => s.StartTime >= from && s.StartTime < to && s.Status != "CANCELLED");

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var term = keyword.Trim().ToLower();
            query = query.Where(s =>
                s.Coach.FullName.ToLower().Contains(term) ||
                s.Coach.Phone.Contains(term) ||
                s.Class.Name.ToLower().Contains(term));
        }

        return await query.OrderBy(s => s.StartTime).ThenBy(s => s.Coach.FullName).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<CoachAttendance>> GetBySessionIdsAsync(
        IReadOnlyCollection<long> sessionIds, CancellationToken ct = default)
    {
        if (sessionIds.Count == 0) return [];
        return await Set.AsNoTracking()
            .Include(a => a.RecordedByStaff)
            .Where(a => sessionIds.Contains(a.SessionId))
            .ToListAsync(ct);
    }

    public async Task<CoachAttendance?> GetBySessionIdAsync(long sessionId, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(a => a.SessionId == sessionId, ct);
}
