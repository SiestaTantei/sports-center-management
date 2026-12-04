using SportsCenterManagement.Application.DTOs.AuditLogs.Responses;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Application.Mappers;

public static class AuditLogMapper
{
    public static AuditLogResponse ToResponse(AuditLog log, string? actorName) => new()
    {
        Id        = log.Id,
        ActorId   = log.ActorId,
        ActorName = actorName,
        Action    = log.Action,
        EntityType = log.EntityType,
        EntityId  = log.EntityId,
        OldValues = log.OldValues,
        NewValues = log.NewValues,
        IpAddress = log.IpAddress,
        CreatedAt = log.CreatedAt,
    };
}
