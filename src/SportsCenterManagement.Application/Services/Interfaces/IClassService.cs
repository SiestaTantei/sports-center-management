using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Classes.Queries;
using SportsCenterManagement.Application.DTOs.Classes.Requests;
using SportsCenterManagement.Application.DTOs.Classes.Responses;

namespace SportsCenterManagement.Application.Services.Interfaces;

public interface IClassService
{
    Task<ServiceResult<PagedResult<ClassSessionResponse>>> GetSessionsAsync(SessionFilterQuery query, CancellationToken ct = default);
    Task<ServiceResult<ClassSessionResponse>> GetSessionByIdAsync(long sessionId, CancellationToken ct = default);
    Task<ServiceResult<ClassSessionResponse>> CreateSessionAsync(CreateSessionRequest request, long createdBy, CancellationToken ct = default);
    Task<ServiceResult> CancelSessionAsync(long sessionId, long actorId, CancellationToken ct = default);
}
