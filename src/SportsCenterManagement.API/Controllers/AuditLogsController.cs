using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.AuditLogs.Queries;
using SportsCenterManagement.Application.DTOs.AuditLogs.Responses;
using SportsCenterManagement.Application.Services.Interfaces;

namespace SportsCenterManagement.API.Controllers;

/// <summary>
/// Flow 1 — Nhật ký thao tác quan trọng (Audit Log) cho CENTER_MANAGER.
/// </summary>
[Route("api/v1/audit-logs")]
[Authorize(Policy = "RequireCenterManager")]
public sealed class AuditLogsController(IAuditLogService auditLogService) : BaseApiController
{
    // GET /api/v1/audit-logs?action=&entityType=&actorId=&keyword=&fromDate=&toDate=&page=&pageSize=
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<AuditLogResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPaged([FromQuery] AuditLogFilterQuery query, CancellationToken ct)
    {
        var result = await auditLogService.GetPagedAsync(query, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }
}
