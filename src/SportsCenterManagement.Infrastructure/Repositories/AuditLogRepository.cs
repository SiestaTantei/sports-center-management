using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Repositories;

public sealed class AuditLogRepository(SportsCenterDbContext db)
    : BaseRepository<AuditLog>(db), IAuditLogRepository
{
    public async Task LogAsync(
        long? actorId, string action, string entityType, string entityId,
        string? oldValues = null, string? newValues = null,
        string? ipAddress = null, CancellationToken ct = default)
    {
        var log = new AuditLog
        {
            ActorId    = actorId,
            Action     = action,
            EntityType = entityType,
            EntityId   = entityId,
            OldValues  = oldValues,
            NewValues  = newValues,
            IpAddress  = ipAddress,
            CreatedAt  = DateTimeOffset.UtcNow,
        };
        await AddAsync(log, ct);
        await SaveChangesAsync(ct);
    }

    public async Task<(IReadOnlyList<AuditLog> Items, int TotalCount)> GetPagedAsync(
        string? action, string? entityType, long? actorId, string? keyword,
        DateTimeOffset? from, DateTimeOffset? to,
        int page, int pageSize, CancellationToken ct = default)
    {
        var query = Db.AuditLogs.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(action))
            query = query.Where(x => x.Action == action);

        if (!string.IsNullOrWhiteSpace(entityType))
            query = query.Where(x => x.EntityType == entityType);

        if (actorId.HasValue)
            query = query.Where(x => x.ActorId == actorId.Value);

        if (from.HasValue)
            query = query.Where(x => x.CreatedAt >= from.Value);

        if (to.HasValue)
            query = query.Where(x => x.CreatedAt <= to.Value);

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var kw = keyword.Trim().ToLower();
            var actorIds = await Db.Users
                .Where(u => u.FullName.ToLower().Contains(kw))
                .Select(u => u.Id)
                .ToListAsync(ct);

            query = query.Where(x =>
                x.EntityId.ToLower().Contains(kw) ||
                x.Action.ToLower().Contains(kw) ||
                (x.ActorId != null && actorIds.Contains(x.ActorId.Value)));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(x => x.CreatedAt)
            .ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    public async Task<IReadOnlyDictionary<long, string>> GetActorNamesAsync(
        IReadOnlyCollection<long> actorIds, CancellationToken ct = default)
    {
        if (actorIds.Count == 0)
            return new Dictionary<long, string>();

        var map = await Db.Users
            .AsNoTracking()
            .Where(u => actorIds.Contains(u.Id))
            .Select(u => new { u.Id, u.FullName })
            .ToDictionaryAsync(x => x.Id, x => x.FullName, ct);

        return map;
    }
}
