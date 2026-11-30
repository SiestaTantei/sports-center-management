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
}
