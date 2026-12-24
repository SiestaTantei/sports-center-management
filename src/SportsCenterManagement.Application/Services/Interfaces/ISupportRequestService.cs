using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.SupportRequests;

namespace SportsCenterManagement.Application.Services.Interfaces;

public interface ISupportRequestService
{
    Task<ServiceResult<PagedResult<SupportRequestResponse>>> GetPagedAsync(SupportRequestFilterQuery query, CancellationToken ct = default);
    Task<ServiceResult<SupportRequestResponse>>              GetByIdAsync(long id, CancellationToken ct = default);
    Task<ServiceResult<SupportRequestResponse>>              CreateAsync(CreateSupportRequestDto request, long staffId, CancellationToken ct = default);
    Task<ServiceResult<PagedResult<SupportRequestResponse>>> GetMineAsync(long memberId, SupportRequestFilterQuery query, CancellationToken ct = default);
    Task<ServiceResult<SupportRequestResponse>>              CreateByMemberAsync(long memberId, CreateSupportRequestDto request, CancellationToken ct = default);
    Task<ServiceResult<SupportRequestResponse>>              UpdateAsync(long id, UpdateSupportRequestDto request, long staffId, CancellationToken ct = default);
    Task<ServiceResult<SupportRequestResponse>>              UpdateStatusAsync(long id, UpdateSupportStatusRequest request, long staffId, CancellationToken ct = default);
}
