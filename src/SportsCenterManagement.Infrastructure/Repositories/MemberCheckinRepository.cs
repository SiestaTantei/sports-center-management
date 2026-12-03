using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Repositories;

public sealed class MemberCheckinRepository(SportsCenterDbContext db)
    : BaseRepository<MemberCheckin>(db), IMemberCheckinRepository
{
    public async Task<MemberCheckin?> GetByIdWithDetailsAsync(long id, CancellationToken ct = default) =>
        await Set
            .Include(c => c.Member).ThenInclude(u => u.MemberProfile)
            .Include(c => c.Subscription).ThenInclude(s => s!.Plan)
            .Include(c => c.ClassBooking).ThenInclude(b => b!.Session).ThenInclude(s => s.Class)
            .Include(c => c.CheckedInByStaff)
            .FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<MemberCheckin?> GetLatestByMemberSinceAsync(
        long memberId, DateTimeOffset sinceUtc, CancellationToken ct = default) =>
        await Set
            .Where(c => c.MemberId == memberId && c.CheckedInAt >= sinceUtc && c.CheckedOutAt == null)
            .OrderByDescending(c => c.CheckedInAt)
            .FirstOrDefaultAsync(ct);

    public async Task<(IReadOnlyList<MemberCheckin> Items, int TotalCount, int WarningCount)> GetByDateRangePagedAsync(
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        string? keyword,
        string? status,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var baseQuery = Set
            .Include(c => c.Member).ThenInclude(u => u.MemberProfile)
            .Include(c => c.Subscription).ThenInclude(s => s!.Plan)
            .Include(c => c.ClassBooking).ThenInclude(b => b!.Session).ThenInclude(s => s.Class)
            .Include(c => c.CheckedInByStaff)
            .Where(c => c.CheckedInAt >= fromUtc && c.CheckedInAt < toUtc);

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var kw = keyword.Trim().ToLower();
            baseQuery = baseQuery.Where(c =>
                c.Member.FullName.ToLower().Contains(kw) ||
                c.Member.Phone.Contains(kw) ||
                (c.Member.MemberProfile != null && c.Member.MemberProfile.MemberCode.ToLower().Contains(kw)));
        }

        if (!string.IsNullOrWhiteSpace(status))
            baseQuery = baseQuery.Where(c => c.CheckinStatus == status);

        var total = await baseQuery.CountAsync(ct);
        var warningCount = await baseQuery.CountAsync(c => c.CheckinStatus == CheckinStatus.Warning, ct);

        var items = await baseQuery
            .OrderByDescending(c => c.CheckedInAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total, warningCount);
    }
}
