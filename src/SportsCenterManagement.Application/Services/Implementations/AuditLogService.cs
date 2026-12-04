using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.AuditLogs.Queries;
using SportsCenterManagement.Application.DTOs.AuditLogs.Responses;
using SportsCenterManagement.Application.Mappers;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Application.Services.Implementations;

public sealed class AuditLogService(IAuditLogRepository auditLogRepo) : IAuditLogService
{
    public async Task<ServiceResult<PagedResult<AuditLogResponse>>> GetPagedAsync(
        AuditLogFilterQuery query, CancellationToken ct = default)
    {
        DateTimeOffset? from = query.FromDate is { } f
            ? new DateTimeOffset(f.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero)
            : null;

        DateTimeOffset? to = query.ToDate is { } t
            ? new DateTimeOffset(t.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero)
            : null;

        var (items, total) = await auditLogRepo.GetPagedAsync(
            query.Action, query.EntityType, query.ActorId, query.Keyword,
            from, to, query.Page, query.PageSize, ct);

        var actorIds = items
            .Where(x => x.ActorId.HasValue)
            .Select(x => x.ActorId!.Value)
            .Distinct()
            .ToList();

        var names = await auditLogRepo.GetActorNamesAsync(actorIds, ct);

        var responses = items
            .Select(log => AuditLogMapper.ToResponse(
                log,
                log.ActorId.HasValue && names.TryGetValue(log.ActorId.Value, out var name)
                    ? name
                    : null))
            .ToList();

        return ServiceResult<PagedResult<AuditLogResponse>>.Success(
            PagedResult<AuditLogResponse>.From(responses, total, query.Page, query.PageSize));
    }
}
