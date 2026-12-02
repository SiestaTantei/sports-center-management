using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.AuditLogs.Queries;
using SportsCenterManagement.Application.DTOs.AuditLogs.Responses;

namespace SportsCenterManagement.Application.Services.Interfaces;

public interface IAuditLogService
{
    Task<ServiceResult<PagedResult<AuditLogResponse>>> GetPagedAsync(
        AuditLogFilterQuery query, CancellationToken ct = default);
}
