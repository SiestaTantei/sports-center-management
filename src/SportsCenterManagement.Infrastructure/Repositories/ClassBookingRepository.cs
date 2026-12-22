using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Repositories;

public sealed class ClassBookingRepository(SportsCenterDbContext db)
    : BaseRepository<ClassBooking>(db), IClassBookingRepository
{
    private IQueryable<ClassBooking> WithDetails() =>
        Set
            .Include(b => b.Session).ThenInclude(s => s.Class)
            .Include(b => b.Session).ThenInclude(s => s.Coach)
            .Include(b => b.Session).ThenInclude(s => s.Room)
            .Include(b => b.Member);

    public async Task<ClassBooking?> GetByIdWithDetailsAsync(long bookingId, CancellationToken ct = default) =>
        await WithDetails().FirstOrDefaultAsync(b => b.Id == bookingId, ct);

    public async Task<ClassBooking?> GetActiveBookingAsync(long sessionId, long memberId, CancellationToken ct = default) =>
        await Set.FirstOrDefaultAsync(b =>
            b.SessionId == sessionId &&
            b.MemberId  == memberId  &&
            b.Status    == BookingStatus.Booked, ct);

    public async Task<bool> HasOverlappingBookingAsync(
        long memberId, DateTimeOffset start, DateTimeOffset end, CancellationToken ct = default)
    {
        var startUtc = start.ToUniversalTime();
        var endUtc   = end.ToUniversalTime();

        return await Set.AnyAsync(b =>
            b.MemberId == memberId &&
            b.Status   == BookingStatus.Booked &&
            b.Session.Status    != SessionStatus.Cancelled &&
            b.Session.StartTime <  endUtc &&
            b.Session.EndTime   >  startUtc, ct);
    }

    public async Task<IReadOnlyList<ClassBooking>> GetMemberBookingsForDateRangeAsync(
        long memberId, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct = default) =>
        await Set
            .Include(b => b.Session).ThenInclude(s => s.Class).ThenInclude(c => c.Sport)
            .Include(b => b.Session).ThenInclude(s => s.Room)
            .Include(b => b.Session).ThenInclude(s => s.Coach)
            .Where(b =>
                b.MemberId == memberId &&
                b.Status != BookingStatus.Cancelled &&
                b.Session.Status != SessionStatus.Cancelled &&
                b.Session.StartTime >= fromUtc &&
                b.Session.StartTime < toUtc)
            .OrderBy(b => b.Session.StartTime)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<ClassBooking>> GetUpcomingBookedBySubscriptionAsync(
        long subscriptionId, DateTimeOffset nowUtc, CancellationToken ct = default) =>
        await Set
            .Include(b => b.Session).ThenInclude(s => s.Class)
            .Where(b => b.SubscriptionId == subscriptionId
                     && b.Status == BookingStatus.Booked
                     && b.Session.StartTime > nowUtc)
            .OrderBy(b => b.Id)
            .ToListAsync(ct);

    public async Task<ClassBooking?> GetLatestBySessionAndMemberAsync(long sessionId, long memberId, CancellationToken ct = default) =>
        await Set.AsNoTracking()
            .Where(b => b.SessionId == sessionId && b.MemberId == memberId)
            .OrderByDescending(b => b.Id)
            .FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<long>> GetBookedMemberIdsAsync(long sessionId, CancellationToken ct = default) =>
        await Set.AsNoTracking()
            .Where(b => b.SessionId == sessionId && b.Status == "BOOKED")
            .Select(b => b.MemberId)
            .Distinct()
            .ToListAsync(ct);

    public async Task<(IReadOnlyList<ClassBooking> Items, int TotalCount)> GetPagedAsync(
        long? memberId, long? sessionId, long? coachId, string? status,
        int page, int pageSize, CancellationToken ct = default)
    {
        var query = WithDetails().AsNoTracking();

        if (memberId.HasValue)
            query = query.Where(b => b.MemberId == memberId.Value);

        if (sessionId.HasValue)
            query = query.Where(b => b.SessionId == sessionId.Value);

        if (coachId.HasValue)
            query = query.Where(b => b.Session.CoachId == coachId.Value);

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(b => b.Status == status.Trim().ToUpper());

        var total = await query.CountAsync(ct);

        // Danh sách điểm danh của 1 buổi: xếp theo tên cho dễ dò; còn lại: buổi học gần nhất trước.
        var ordered = sessionId.HasValue
            ? query.OrderBy(b => b.Member.FullName).ThenBy(b => b.Id)
            : query.OrderByDescending(b => b.Session.StartTime).ThenByDescending(b => b.Id);

        var items = await ordered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }
}
