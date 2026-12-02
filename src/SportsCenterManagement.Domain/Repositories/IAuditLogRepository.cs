using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Domain.Repositories;

public interface IAuditLogRepository : IBaseRepository<AuditLog>
{
    Task LogAsync(long? actorId, string action, string entityType, string entityId,
        string? oldValues = null, string? newValues = null,
        string? ipAddress = null, CancellationToken ct = default);

    /// <summary>Trang nhật ký thao tác (mới nhất trước) kèm bộ lọc.</summary>
    Task<(IReadOnlyList<AuditLog> Items, int TotalCount)> GetPagedAsync(
        string? action, string? entityType, long? actorId, string? keyword,
        DateTimeOffset? from, DateTimeOffset? to,
        int page, int pageSize, CancellationToken ct = default);

    /// <summary>Tra cứu nhanh họ tên người thao tác theo danh sách actor id.</summary>
    Task<IReadOnlyDictionary<long, string>> GetActorNamesAsync(
        IReadOnlyCollection<long> actorIds, CancellationToken ct = default);
}
