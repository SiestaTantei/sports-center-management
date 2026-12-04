using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Checkins;

namespace SportsCenterManagement.Application.Services.Interfaces;

public interface ICheckinService
{
    Task<ServiceResult<CheckinLookupResponse>>    LookupMemberAsync(string identifier, CancellationToken ct = default);
    Task<ServiceResult<CheckinResponse>>          CreateCheckinAsync(CreateCheckinRequest request, long staffId, CancellationToken ct = default);
    Task<ServiceResult<CheckinResponse>>          CheckoutAsync(long checkinId, long staffId, CancellationToken ct = default);
    Task<ServiceResult<TodayCheckinListResponse>> GetCheckinsByDateAsync(CheckinFilterQuery query, CancellationToken ct = default);
}
