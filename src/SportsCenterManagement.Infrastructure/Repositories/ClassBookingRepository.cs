using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Repositories;

public sealed class ClassBookingRepository(SportsCenterDbContext db)
    : BaseRepository<ClassBooking>(db), IClassBookingRepository
{
    public async Task<IBookingTransaction> BeginTransactionAsync(CancellationToken ct = default) =>
        new BookingTransaction(await Db.Database.BeginTransactionAsync(ct));

    public Task<ClassBooking?> LockByIdAsync(long bookingId, CancellationToken ct = default) =>
        Db.ClassBookings.FromSqlInterpolated($"SELECT * FROM class_bookings WHERE id = {bookingId} FOR UPDATE")
            .SingleOrDefaultAsync(ct);

    public Task<bool> HasActiveBookingAsync(long sessionId, long memberId, CancellationToken ct = default) =>
        Db.ClassBookings.AnyAsync(x => x.SessionId == sessionId && x.MemberId == memberId && x.Status == "BOOKED", ct);

    public Task<bool> HasOverlappingBookingAsync(long memberId, DateTimeOffset start, DateTimeOffset end,
        CancellationToken ct = default) =>
        Db.ClassBookings.AnyAsync(x => x.MemberId == memberId && x.Status == "BOOKED" &&
            x.Session.StartTime < end && x.Session.EndTime > start, ct);

    public Task<ClassBooking?> GetActiveBookingAsync(long sessionId, long memberId, CancellationToken ct = default) =>
        Db.ClassBookings
            .Include(x => x.Session).ThenInclude(x => x.Class)
            .Include(x => x.Member).ThenInclude(x => x.MemberProfile)
            .SingleOrDefaultAsync(x => x.SessionId == sessionId && x.MemberId == memberId && x.Status == "BOOKED", ct);

    public async Task<(IReadOnlyList<ClassBooking> Items, int TotalCount)> GetPagedAsync(
        long? memberId, long? sessionId, long? coachId, string? status,
        int page, int pageSize, CancellationToken ct = default)
    {
        var query = Db.ClassBookings
            .Include(x => x.Session).ThenInclude(x => x.Class)
            .Include(x => x.Member).ThenInclude(x => x.MemberProfile)
            .AsQueryable();
        if (memberId.HasValue) query = query.Where(x => x.MemberId == memberId.Value);
        if (sessionId.HasValue) query = query.Where(x => x.SessionId == sessionId.Value);
        if (coachId.HasValue) query = query.Where(x => x.Session.CoachId == coachId.Value);
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(x => x.Status == status.Trim().ToUpperInvariant());

        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(x => x.Session.StartTime).ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return (items, total);
    }

    private sealed class BookingTransaction(IDbContextTransaction transaction) : IBookingTransaction
    {
        public Task CommitAsync(CancellationToken ct = default) => transaction.CommitAsync(ct);
        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }
}
