using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Memberships.Requests;
using SportsCenterManagement.Application.DTOs.Memberships.Responses;

namespace SportsCenterManagement.Application.Services.Interfaces;

public interface IMembershipService
{
    Task<ServiceResult<IReadOnlyList<MembershipPlanResponse>>> GetAllActivePlansAsync(CancellationToken ct = default);
    Task<ServiceResult<MembershipPlanResponse>> CreatePlanAsync(CreatePlanRequest request, CancellationToken ct = default);
    Task<ServiceResult<SubscriptionResponse>> CreateSubscriptionAsync(CreateSubscriptionRequest request, long createdBy, CancellationToken ct = default);
    Task<ServiceResult<SubscriptionResponse>> GetActiveSubscriptionAsync(long memberId, CancellationToken ct = default);
}
