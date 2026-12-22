using Microsoft.EntityFrameworkCore;
using Npgsql;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Exceptions;
using SportsCenterManagement.Domain.Repositories;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Repositories;

public sealed class ClassSessionRepository(SportsCenterDbContext db)
    : BaseRepository<ClassSession>(db), IClassSessionRepository
{
    public Task<ClassSession?> LockByIdAsync(long sessionId, CancellationToken ct = default) =>
        Db.ClassSessions.FromSqlInterpolated($"SELECT * FROM class_sessions WHERE id = {sessionId} FOR UPDATE")
            .SingleOrDefaultAsync(ct);

    public async Task<ClassSession?> GetByIdWithDetailsAsync(long sessionId, CancellationToken ct = default) =>
        await Set
            .Include(s => s.Class)
                .ThenInclude(c => c.Sport)
            .Include(s => s.Coach)
            .Include(s => s.Room)
            .FirstOrDefaultAsync(s => s.Id == sessionId, ct);

    public async Task<ClassSession?> GetByIdWithBookingsAsync(long sessionId, CancellationToken ct = default) =>
        await Set
            .Include(s => s.Class)
                .ThenInclude(c => c.Sport)
            .Include(s => s.Coach)
            .Include(s => s.Room)
            .Include(s => s.Bookings)
                .ThenInclude(b => b.Subscription)
            .FirstOrDefaultAsync(s => s.Id == sessionId, ct);

    public async Task<bool> HasMemberInCoachSessionsAsync(
        long coachId,
        long memberId,
        CancellationToken ct = default) =>
        await Set.AnyAsync(s =>
            s.CoachId == coachId &&
            s.Bookings.Any(b => b.MemberId == memberId), ct);

    public async Task<IReadOnlyList<long>> GetCoachMemberIdsAsync(
        long coachId,
        CancellationToken ct = default) =>
        await Set
            .Where(s => s.CoachId == coachId)
            .SelectMany(s => s.Bookings)
            .Where(b => b.Status != BookingStatus.Cancelled)
            .Select(b => b.MemberId)
            .Distinct()
            .ToListAsync(ct);

    public async Task<IReadOnlyList<(long MemberId, DateTimeOffset? NextSessionAt, DateTimeOffset? LastSessionAt)>> GetCoachClassMemberActivityAsync(
        long coachId,
        int classId,
        DateTimeOffset nowUtc,
        CancellationToken ct = default)
    {
        var rows = await Set
            .Where(s => s.CoachId == coachId && s.ClassId == classId)
            .SelectMany(s => s.Bookings
                .Where(b => b.Status != BookingStatus.Cancelled)
                .Select(b => new { b.MemberId, s.StartTime, s.EndTime, SessionStatus = s.Status }))
            .ToListAsync(ct);

        return rows
            .GroupBy(r => r.MemberId)
            .Select(g =>
            {
                // Buổi sắp tới: chưa huỷ và chưa kết thúc (buổi đang diễn ra vẫn tính là sắp tới).
                var next = g.Where(r => r.SessionStatus != SessionStatus.Cancelled && r.EndTime > nowUtc)
                    .Select(r => (DateTimeOffset?)r.StartTime).Min();
                var last = g.Where(r => r.SessionStatus != SessionStatus.Cancelled && r.EndTime <= nowUtc)
                    .Select(r => (DateTimeOffset?)r.StartTime).Max();
                return (MemberId: g.Key, NextSessionAt: next, LastSessionAt: last);
            })
            .ToList();
    }

    public async Task<IReadOnlyDictionary<long, IReadOnlyList<DateTimeOffset>>> GetCoachClassMemberUpcomingStartsAsync(
        long coachId,
        int classId,
        DateTimeOffset nowUtc,
        CancellationToken ct = default)
    {
        var rows = await Set
            .Where(s => s.CoachId == coachId && s.ClassId == classId
                        && s.Status != SessionStatus.Cancelled && s.EndTime > nowUtc)
            .SelectMany(s => s.Bookings
                .Where(b => b.Status != BookingStatus.Cancelled)
                .Select(b => new { b.MemberId, s.StartTime }))
            .ToListAsync(ct);

        return rows
            .GroupBy(r => r.MemberId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<DateTimeOffset>)g.Select(r => r.StartTime).Distinct().OrderBy(t => t).ToList());
    }

    public async Task<IReadOnlyList<(int ClassId, string ClassName, int MemberCount, int UpcomingMemberCount, int UpcomingSessionCount, string SportName, string Level)>> GetCoachClassesAsync(
        long coachId,
        DateTimeOffset nowUtc,
        CancellationToken ct = default)
    {
        // Gồm cả lớp HLV là HLV mặc định (chưa có buổi nào) lẫn lớp có buổi do HLV dạy,
        // để HLV luôn thấy lớp mình phụ trách kể cả tuần không có lịch.
        var rows = await Db.Classes
            .Where(c => c.DefaultCoachId == coachId || c.Sessions.Any(s => s.CoachId == coachId))
            .Select(c => new
            {
                ClassId = c.Id,
                ClassName = c.Name,
                SportName = c.Sport!.Name,
                c.Level,
                Members = c.Sessions
                    .Where(s => s.CoachId == coachId)
                    .SelectMany(s => s.Bookings)
                    .Where(b => b.Status != BookingStatus.Cancelled)
                    .Select(b => b.MemberId),
                UpcomingMembers = c.Sessions
                    .Where(s => s.CoachId == coachId && s.Status != SessionStatus.Cancelled && s.EndTime > nowUtc)
                    .SelectMany(s => s.Bookings)
                    .Where(b => b.Status != BookingStatus.Cancelled)
                    .Select(b => b.MemberId),
                UpcomingSessionCount = c.Sessions
                    .Count(s => s.CoachId == coachId && s.Status != SessionStatus.Cancelled && s.EndTime > nowUtc),
            })
            .ToListAsync(ct);

        return rows
            .Select(r => (ClassId: r.ClassId, ClassName: r.ClassName ?? string.Empty,
                MemberCount: r.Members.Distinct().Count(),
                UpcomingMemberCount: r.UpcomingMembers.Distinct().Count(),
                UpcomingSessionCount: r.UpcomingSessionCount,
                SportName: r.SportName ?? string.Empty, Level: r.Level ?? ClassLevel.All))
            .OrderBy(x => x.ClassName)
            .ToList();
    }

    public async Task<IReadOnlyList<int>> GetClassIdsForMemberAsync(
        long memberId,
        CancellationToken ct = default) =>
        await Set
            .Where(s => s.Bookings.Any(b => b.MemberId == memberId && b.Status != BookingStatus.Cancelled))
            .Select(s => s.ClassId)
            .Distinct()
            .ToListAsync(ct);

    public async Task<IReadOnlyList<int>> GetClassIdsWithSessionsAsync(
        IReadOnlyCollection<int> classIds,
        CancellationToken ct = default)
    {
        if (classIds.Count == 0) return [];
        return await Set
            .Where(s => classIds.Contains(s.ClassId))
            .Select(s => s.ClassId)
            .Distinct()
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ClassSession>> GetUpcomingScheduledByRoomAsync(
        int roomId, DateTimeOffset fromUtc, CancellationToken ct = default)
    {
        var from = fromUtc.ToUniversalTime();
        return await Set
            .Include(s => s.Class)
            .Where(s => s.RoomId == roomId && s.Status == SessionStatus.Scheduled && s.StartTime >= from)
            .OrderBy(s => s.StartTime)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ClassSession>> GetUpcomingScheduledByCoachAsync(
        long coachId, DateTimeOffset fromUtc, CancellationToken ct = default)
    {
        var from = fromUtc.ToUniversalTime();
        return await Set.AsNoTracking()
            .Include(s => s.Class)
            .Include(s => s.Room)
            .Where(s => s.CoachId == coachId && s.Status == SessionStatus.Scheduled && s.StartTime >= from)
            .OrderBy(s => s.StartTime)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ClassSession>> GetUpcomingScheduledByClassAsync(
        int classId, DateTimeOffset fromUtc, CancellationToken ct = default)
    {
        var from = fromUtc.ToUniversalTime();
        return await Set
            .Include(s => s.Room)
            .Where(s => s.ClassId == classId && s.Status == SessionStatus.Scheduled && s.StartTime >= from)
            .OrderBy(s => s.StartTime)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<(int ClassId, DateTimeOffset StartTime)>> GetSessionStartsAsync(
        IReadOnlyCollection<int> classIds,
        DateTimeOffset fromUtc,
        CancellationToken ct = default)
    {
        if (classIds.Count == 0) return [];
        var rows = await Set
            .Where(s => classIds.Contains(s.ClassId)
                        && s.Status != SessionStatus.Cancelled
                        && s.StartTime >= fromUtc)
            .Select(s => new { s.ClassId, s.StartTime })
            .ToListAsync(ct);
        return rows.Select(r => (r.ClassId, r.StartTime)).ToList();
    }

    public async Task<(IReadOnlyList<ClassSession> Items, int TotalCount)> GetPagedAsync(
        int? classId,
        int? sportId,
        int? roomId,
        long? coachId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        string? status,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var query = Set
            .Include(s => s.Class)
                .ThenInclude(c => c.Sport)
            .Include(s => s.Coach)
            .Include(s => s.Room)
            .AsQueryable();

        if (classId.HasValue)
            query = query.Where(s => s.ClassId == classId.Value);

        if (sportId.HasValue)
            query = query.Where(s => s.Class.SportId == sportId.Value);

        if (roomId.HasValue)
            query = query.Where(s => s.RoomId == roomId.Value);

        if (coachId.HasValue)
            query = query.Where(s => s.CoachId == coachId.Value);

        if (from.HasValue)
        {
            var fromUtc = from.Value.ToUniversalTime();
            query = query.Where(s => s.StartTime >= fromUtc);
        }

        if (to.HasValue)
        {
            var toUtc = to.Value.ToUniversalTime();
            query = query.Where(s => s.StartTime <= toUtc);
        }

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(s => s.Status == status.Trim().ToUpper());

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(s => s.StartTime)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    public async Task<bool> HasRoomConflictAsync(
        int roomId,
        DateTimeOffset start,
        DateTimeOffset end,
        long? excludeSessionId = null,
        CancellationToken ct = default)
    {
        var startUtc = start.ToUniversalTime();
        var endUtc   = end.ToUniversalTime();

        return await Set.AnyAsync(s =>
            s.RoomId == roomId &&
            s.Status != SessionStatus.Cancelled &&
            (!excludeSessionId.HasValue || s.Id != excludeSessionId.Value) &&
            s.StartTime < endUtc &&
            s.EndTime > startUtc, ct);
    }

    public async Task<bool> HasCoachConflictAsync(
        long coachId,
        DateTimeOffset start,
        DateTimeOffset end,
        long? excludeSessionId = null,
        CancellationToken ct = default)
    {
        var startUtc = start.ToUniversalTime();
        var endUtc   = end.ToUniversalTime();

        return await Set.AnyAsync(s =>
            s.CoachId == coachId &&
            s.Status != SessionStatus.Cancelled &&
            (!excludeSessionId.HasValue || s.Id != excludeSessionId.Value) &&
            s.StartTime < endUtc &&
            s.EndTime > startUtc, ct);
    }

    public override async Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        try
        {
            return await base.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23P01" } pgEx)
        {
            throw new ScheduleConflictException(pgEx.ConstraintName, pgEx.MessageText, ex);
        }
    }
}
