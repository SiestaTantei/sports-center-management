using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Coach;

namespace SportsCenterManagement.Application.Services.Interfaces;

public interface ISessionResultService
{
    Task<ServiceResult<SessionResultResponse>> RecordAsync(long sessionId, CreateSessionResultRequest request, long coachId, CancellationToken ct = default);
    Task<ServiceResult<IReadOnlyList<SessionResultResponse>>> GetBySessionAsync(long sessionId, long coachId, CancellationToken ct = default, string? actorRole = null);
    Task<ServiceResult<IReadOnlyList<SessionResultResponse>>> GetByMemberAsync(long memberId, CancellationToken ct = default);
}
