namespace SportsCenterManagement.Domain.Entities;

public class AuditLog
{
    public long Id { get; set; }
    public long? ActorId { get; set; }
    public string Action { get; set; } = default!;
    public string EntityType { get; set; } = default!;
    public string EntityId { get; set; } = default!;
    public string? OldValues { get; set; }               // JSONB
    public string? NewValues { get; set; }               // JSONB
    public string? IpAddress { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
