using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Domain.Repositories;

public interface IAuditLogRepository : IBaseRepository<AuditLog>
{
    Task LogAsync(long? actorId, string action, string entityType, string entityId,
        string? oldValues = null, string? newValues = null,
        string? ipAddress = null, CancellationToken ct = default);
}
