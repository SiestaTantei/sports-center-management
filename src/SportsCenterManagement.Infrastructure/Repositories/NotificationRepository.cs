using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Repositories;

public sealed class NotificationRepository(SportsCenterDbContext db)
    : BaseRepository<Notification>(db), INotificationRepository
{
    public async Task<(IReadOnlyList<Notification> Items, int TotalCount)> GetByUserAsync(long userId, int page, int pageSize, CancellationToken ct = default)
    {
        var query = Set.AsNoTracking().Where(x => x.UserId == userId);
        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(x => x.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);
        return (items, total);
    }

    public async Task<IReadOnlyList<Notification>> GetBySenderAsync(long senderId, int page, int pageSize, CancellationToken ct = default) =>
        await Set.AsNoTracking()
            .Where(x => x.CreatedBy == senderId)
            .OrderByDescending(x => x.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

    public Task<int> GetUnreadCountAsync(long userId, CancellationToken ct = default) =>
        Set.AsNoTracking().CountAsync(x => x.UserId == userId && !x.IsRead, ct);

    public Task<int> MarkAllReadAsync(long userId, CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        return Set
            .Where(x => x.UserId == userId && !x.IsRead)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.IsRead, true)
                .SetProperty(x => x.ReadAt, now), ct);
    }

    public Task<bool> ExistsByUserAndRelatedUrlAsync(long userId, string relatedUrl, CancellationToken ct = default) =>
        Set.AsNoTracking().AnyAsync(x => x.UserId == userId && x.RelatedUrl == relatedUrl, ct);
}
