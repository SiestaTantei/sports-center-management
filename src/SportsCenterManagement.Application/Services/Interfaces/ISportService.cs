using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Sports.Queries;
using SportsCenterManagement.Application.DTOs.Sports.Requests;
using SportsCenterManagement.Application.DTOs.Sports.Responses;

namespace SportsCenterManagement.Application.Services.Interfaces;

public interface ISportService
{
    Task<ServiceResult<IReadOnlyList<SportResponse>>> GetAllAsync(SportFilterQuery query, CancellationToken ct = default);
    Task<ServiceResult<SportResponse>> GetByIdAsync(int sportId, CancellationToken ct = default);
    Task<ServiceResult<SportResponse>> CreateAsync(CreateSportRequest request, long actorId, CancellationToken ct = default);
    Task<ServiceResult<SportResponse>> UpdateAsync(int sportId, UpdateSportRequest request, long actorId, CancellationToken ct = default);
    Task<ServiceResult> DeactivateAsync(int sportId, long actorId, CancellationToken ct = default);
}
