using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Repositories;

public sealed class ClassBookingRepository(SportsCenterDbContext db)
    : BaseRepository<ClassBooking>(db), IClassBookingRepository
{
    public async Task<ClassBooking?> GetByIdWithDetailsAsync(long bookingId, CancellationToken ct = default) =>
        await Set
            .Include(b => b.Member).ThenInclude(u => u.MemberProfile)
            .Include(b => b.Subscription).ThenInclude(s => s.Plan)
            .Include(b => b.Session).ThenInclude(s => s.Class).ThenInclude(c => c.Sport)
            .Include(b => b.Session).ThenInclude(s => s.Room)
            .Include(b => b.Session).ThenInclude(s => s.Coach)
            .FirstOrDefaultAsync(b => b.Id == bookingId, ct);

    public async Task<bool> HasActiveBookingAsync(long sessionId, long memberId, CancellationToken ct = default) =>
        await Set.AnyAsync(
            b => b.SessionId == sessionId && b.MemberId == memberId && b.Status == BookingStatus.Booked, ct);

    public async Task<bool> HasMemberTimeConflictAsync(
        long memberId, DateTimeOffset startUtc, DateTimeOffset endUtc, CancellationToken ct = default) =>
        await Set
            .Include(b => b.Session)
            .AnyAsync(b =>
                b.MemberId == memberId &&
                b.Status == BookingStatus.Booked &&
                b.Session.Status != SessionStatus.Cancelled &&
                b.Session.StartTime < endUtc &&
                b.Session.EndTime > startUtc, ct);

    public async Task<IReadOnlyList<ClassBooking>> GetMemberBookingsForDateRangeAsync(
        long memberId, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct = default) =>
        await Set
            .Include(b => b.Session).ThenInclude(s => s.Class).ThenInclude(c => c.Sport)
            .Include(b => b.Session).ThenInclude(s => s.Room)
            .Include(b => b.Session).ThenInclude(s => s.Coach)
            .Where(b =>
                b.MemberId == memberId &&
                b.Status != BookingStatus.Cancelled &&
                b.Session.StartTime >= fromUtc &&
                b.Session.StartTime < toUtc)
            .OrderBy(b => b.Session.StartTime)
            .ToListAsync(ct);

    public async Task<(IReadOnlyList<ClassBooking> Items, int TotalCount)> GetPagedAsync(
        long? sessionId,
        long? memberId,
        string? status,
        DateTimeOffset? fromUtc,
        DateTimeOffset? toUtc,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var query = Set
            .Include(b => b.Member).ThenInclude(u => u.MemberProfile)
            .Include(b => b.Subscription).ThenInclude(s => s.Plan)
            .Include(b => b.Session).ThenInclude(s => s.Class).ThenInclude(c => c.Sport)
            .Include(b => b.Session).ThenInclude(s => s.Room)
            .Include(b => b.Session).ThenInclude(s => s.Coach)
            .AsQueryable();

        if (sessionId.HasValue)
            query = query.Where(b => b.SessionId == sessionId.Value);

        if (memberId.HasValue)
            query = query.Where(b => b.MemberId == memberId.Value);

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(b => b.Status == status);

        if (fromUtc.HasValue)
            query = query.Where(b => b.Session.StartTime >= fromUtc.Value);

        if (toUtc.HasValue)
            query = query.Where(b => b.Session.StartTime < toUtc.Value);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(b => b.BookedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }
}
