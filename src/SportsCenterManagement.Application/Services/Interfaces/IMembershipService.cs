using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Memberships.Requests;
using SportsCenterManagement.Application.DTOs.Memberships.Responses;

namespace SportsCenterManagement.Application.Services.Interfaces;

public interface IMembershipService
{
    // Plans
    Task<ServiceResult<IReadOnlyList<MembershipPlanResponse>>> GetAllActivePlansAsync(CancellationToken ct = default);
    Task<ServiceResult<PagedResult<MembershipPlanResponse>>>   GetPlansPagedAsync(int page, int pageSize, bool? isActive, CancellationToken ct = default);
    Task<ServiceResult<MembershipPlanResponse>>                GetPlanByIdAsync(int planId, CancellationToken ct = default);
    Task<ServiceResult<MembershipPlanResponse>>                CreatePlanAsync(CreatePlanRequest request, CancellationToken ct = default);
    Task<ServiceResult<MembershipPlanResponse>>                UpdatePlanAsync(int planId, UpdatePlanRequest request, CancellationToken ct = default);
    Task<ServiceResult>                                        DeletePlanAsync(int planId, long actorId, CancellationToken ct = default);

    // Subscriptions
    Task<ServiceResult<SubscriptionResponse>>                  CreateSubscriptionAsync(CreateSubscriptionRequest request, long createdBy, CancellationToken ct = default);
    Task<ServiceResult<SubscriptionResponse>>                  SubscribeSelfAsync(long memberId, int planId, CancellationToken ct = default);
    Task<ServiceResult<SubscriptionResponse>>                  GetSubscriptionByIdAsync(long subscriptionId, CancellationToken ct = default);
    Task<ServiceResult<SubscriptionResponse>>                  GetActiveSubscriptionAsync(long memberId, CancellationToken ct = default);
    Task<ServiceResult<PagedResult<SubscriptionResponse>>>     GetSubscriptionsPagedAsync(long? memberId, string? status, int page, int pageSize, CancellationToken ct = default);
    Task<ServiceResult<SubscriptionResponse>>                  FreezeSubscriptionAsync(long subscriptionId, FreezeSubscriptionRequest request, long actorId, CancellationToken ct = default);
    Task<ServiceResult<SubscriptionResponse>>                  UnfreezeSubscriptionAsync(long subscriptionId, long actorId, CancellationToken ct = default);
    /// <summary>Job: mở lại các gói đã tới ngày kết thúc bảo lưu.</summary>
    Task<int> UnfreezeDueAsync(CancellationToken ct = default);
    Task<ServiceResult>                                        CancelSubscriptionAsync(long subscriptionId, long actorId, CancellationToken ct = default);

    /// <summary>Tổng quan các gói đã thanh toán còn hạn của hội viên (đang dùng / hết buổi / chờ tới lượt).</summary>
    Task<ServiceResult<MemberPackageSummaryResponse>>          GetPackageSummaryAsync(long memberId, CancellationToken ct = default);

    // Nâng cấp gói: chuyển sang IPaymentService.CreateUpgradeOrderAsync (gói cũ chỉ huỷ khi đã thanh toán chênh lệch).
}
