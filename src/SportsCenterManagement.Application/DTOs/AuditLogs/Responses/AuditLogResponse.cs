namespace SportsCenterManagement.Application.DTOs.AuditLogs.Responses;

/// <summary>Một dòng nhật ký thao tác trả về cho màn hình Audit Log.</summary>
public sealed class AuditLogResponse
{
    public long Id { get; init; }
    public long? ActorId { get; init; }
    public string? ActorName { get; init; }
    public string Action { get; init; } = default!;
    public string EntityType { get; init; } = default!;
    public string EntityId { get; init; } = default!;
    public string? OldValues { get; init; }
    public string? NewValues { get; init; }
    public string? IpAddress { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}
