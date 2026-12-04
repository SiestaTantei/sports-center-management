using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Repositories;

public sealed class SupportRequestRepository(SportsCenterDbContext db)
    : BaseRepository<SupportRequest>(db), ISupportRequestRepository
{
    public async Task<SupportRequest?> GetByIdWithDetailsAsync(long id, CancellationToken ct = default) =>
        await Set
            .Include(r => r.Member).ThenInclude(u => u.MemberProfile)
            .Include(r => r.CreatedByStaff)
            .Include(r => r.AssignedStaff)
            .FirstOrDefaultAsync(r => r.Id == id, ct);

    public async Task<(IReadOnlyList<SupportRequest> Items, int TotalCount)> GetPagedAsync(
        string? status,
        string? priority,
        string? category,
        long? memberId,
        string? keyword,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var query = Set
            .Include(r => r.Member).ThenInclude(u => u.MemberProfile)
            .Include(r => r.CreatedByStaff)
            .Include(r => r.AssignedStaff)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(r => r.Status == status);

        if (!string.IsNullOrWhiteSpace(priority))
            query = query.Where(r => r.Priority == priority);

        if (!string.IsNullOrWhiteSpace(category))
            query = query.Where(r => r.Category == category);

        if (memberId.HasValue)
            query = query.Where(r => r.MemberId == memberId.Value);

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var kw = keyword.Trim().ToLower();
            query = query.Where(r =>
                r.TicketCode.ToLower().Contains(kw) ||
                r.Subject.ToLower().Contains(kw) ||
                r.Member.FullName.ToLower().Contains(kw) ||
                r.Member.Phone.Contains(kw) ||
                (r.Member.MemberProfile != null && r.Member.MemberProfile.MemberCode.ToLower().Contains(kw)));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(r => r.Status == "PENDING" ? 0 : r.Status == "IN_PROGRESS" ? 1 : 2)
            .ThenByDescending(r => r.Priority == "URGENT" ? 3 : r.Priority == "HIGH" ? 2 : r.Priority == "NORMAL" ? 1 : 0)
            .ThenByDescending(r => r.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }
}
