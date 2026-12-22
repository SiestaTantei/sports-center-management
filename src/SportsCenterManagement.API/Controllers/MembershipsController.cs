using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Application.DTOs.Memberships.Queries;
using SportsCenterManagement.Application.DTOs.Memberships.Requests;
using SportsCenterManagement.Application.DTOs.Memberships.Responses;
using SportsCenterManagement.Application.Services.Interfaces;

namespace SportsCenterManagement.API.Controllers;

/// <summary>
/// Flow 1 — Gói thành viên và đăng ký gói.
/// </summary>
[Route("api/v1/memberships")]
public sealed class MembershipsController(IMembershipService membershipService, IPaymentService paymentService) : BaseApiController
{
    // =========================================================================
    // PLANS
    // =========================================================================

    // ─────────────────────────────────────────────────────────────────────────
    // GET /api/v1/memberships/plans  — public list (tất cả role + anonymous)
    // ─────────────────────────────────────────────────────────────────────────
    [HttpGet("plans")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<MembershipPlanResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPlans(CancellationToken ct)
    {
        var result = await membershipService.GetAllActivePlansAsync(ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // GET /api/v1/memberships/plans/paged  — phân trang (STAFF)
    // ─────────────────────────────────────────────────────────────────────────
    [HttpGet("plans/paged")]
    [Authorize(Policy = "RequireStaff")]
    [ProducesResponseType(typeof(MembershipPlanResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPlansPaged(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] bool? isActive = null,
        CancellationToken ct = default)
    {
        var result = await membershipService.GetPlansPagedAsync(page, pageSize, isActive, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // POST /api/v1/memberships/plans  — tạo gói mới (CENTER_MANAGER)
    // ─────────────────────────────────────────────────────────────────────────
    [HttpPost("plans")]
    [Authorize(Policy = "RequireCenterManager")]
    [ProducesResponseType(typeof(MembershipPlanResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreatePlan([FromBody] CreatePlanRequest request, CancellationToken ct)
    {
        var result = await membershipService.CreatePlanAsync(request, ct, CurrentUserId);
        if (!result.IsSuccess) return ServiceError(result.ErrorCode!, result.ErrorMessage);

        return CreatedResult("GetPlanById", new { id = result.Data!.PlanId }, result.Data!);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // GET /api/v1/memberships/plans/{id}  — chi tiết gói
    // ─────────────────────────────────────────────────────────────────────────
    [HttpGet("plans/{id:int}", Name = "GetPlanById")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(MembershipPlanResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPlanById(int id, CancellationToken ct)
    {
        var result = await membershipService.GetPlanByIdAsync(id, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // PUT /api/v1/memberships/plans/{id}  — cập nhật gói (CENTER_MANAGER)
    // ─────────────────────────────────────────────────────────────────────────
    [HttpPut("plans/{id:int}")]
    [Authorize(Policy = "RequireCenterManager")]
    [ProducesResponseType(typeof(MembershipPlanResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdatePlan(int id, [FromBody] UpdatePlanRequest request, CancellationToken ct)
    {
        var result = await membershipService.UpdatePlanAsync(id, request, ct, CurrentUserId);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // DELETE /api/v1/memberships/plans/{id} — xóa vĩnh viễn gói (CENTER_MANAGER)
    [HttpDelete("plans/{id:int}")]
    [Authorize(Policy = "RequireCenterManager")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeletePlan(int id, CancellationToken ct)
    {
        var result = await membershipService.DeletePlanAsync(id, CurrentUserId, ct);
        return result.IsSuccess ? NoContentResult() : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // =========================================================================
    // SUBSCRIPTIONS
    // =========================================================================

    // ─────────────────────────────────────────────────────────────────────────
    // GET /api/v1/memberships/subscriptions  — danh sách (STAFF)
    // ─────────────────────────────────────────────────────────────────────────
    [HttpGet("subscriptions")]
    [Authorize(Policy = "RequireStaff")]
    [ProducesResponseType(typeof(SubscriptionResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSubscriptions(
        [FromQuery] SubscriptionFilterQuery query, CancellationToken ct)
    {
        var result = await membershipService.GetSubscriptionsPagedAsync(
            query.MemberId, query.Status, query.Page, query.PageSize, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // GET /api/v1/memberships/subscriptions/{id}  — chi tiết (STAFF)
    // ─────────────────────────────────────────────────────────────────────────
    [HttpGet("subscriptions/{id:long}", Name = "GetSubscriptionById")]
    [Authorize(Policy = "RequireStaff")]
    [ProducesResponseType(typeof(SubscriptionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetSubscriptionById(long id, CancellationToken ct)
    {
        var result = await membershipService.GetSubscriptionByIdAsync(id, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // GET /api/v1/memberships/my-subscription  — subscription active của tôi (MEMBER)
    // ─────────────────────────────────────────────────────────────────────────
    [HttpGet("my-subscription")]
    [Authorize(Policy = "RequireMember")]
    [ProducesResponseType(typeof(SubscriptionResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMySubscription(CancellationToken ct)
    {
        var result = await membershipService.GetActiveSubscriptionAsync(CurrentUserId, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // GET /api/v1/memberships/my-package-summary — tổng quan mọi gói đã thanh toán còn hạn (MEMBER)
    // ─────────────────────────────────────────────────────────────────────────
    [HttpGet("my-package-summary")]
    [Authorize(Policy = "RequireMember")]
    [ProducesResponseType(typeof(MemberPackageSummaryResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyPackageSummary(CancellationToken ct)
    {
        var result = await membershipService.GetPackageSummaryAsync(CurrentUserId, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // GET /api/v1/memberships/my-subscriptions  — toàn bộ lịch sử gói đã mua của tôi (MEMBER)
    // ─────────────────────────────────────────────────────────────────────────
    [HttpGet("my-subscriptions")]
    [Authorize(Policy = "RequireMember")]
    [ProducesResponseType(typeof(SubscriptionResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMySubscriptions(
        [FromQuery] string? status = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await membershipService.GetSubscriptionsPagedAsync(
            CurrentUserId, status, Math.Max(1, page), Math.Clamp(pageSize, 1, 100), ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // POST /api/v1/memberships/subscriptions  — đăng ký gói (STAFF)
    // ─────────────────────────────────────────────────────────────────────────
    [HttpPost("subscriptions")]
    [Authorize(Policy = "RequireStaff")]
    [ProducesResponseType(typeof(SubscriptionResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateSubscription(
        [FromBody] CreateSubscriptionRequest request, CancellationToken ct)
    {
        var result = await membershipService.CreateSubscriptionAsync(request, CurrentUserId, ct);
        if (!result.IsSuccess) return ServiceError(result.ErrorCode!, result.ErrorMessage);

        return CreatedAtRoute("GetSubscriptionById", new { id = result.Data!.SubscriptionId }, result.Data);
    }

    // Kích hoạt subscription KHÔNG còn endpoint riêng: gói chỉ ACTIVE khi thanh toán thành công
    // (POST /api/v1/payments/counter tại quầy, hoặc checkout online) — xem PaymentsController.

    // ─────────────────────────────────────────────────────────────────────────
    // POST /api/v1/memberships/subscriptions/{id}/freeze  — bảo lưu gói (STAFF)
    // ─────────────────────────────────────────────────────────────────────────
    [HttpPost("subscriptions/{id:long}/freeze")]
    [Authorize(Policy = "RequireStaff")]
    [ProducesResponseType(typeof(SubscriptionResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> FreezeSubscription(
        long id, [FromBody] FreezeSubscriptionRequest? request, CancellationToken ct)
    {
        var result = await membershipService.FreezeSubscriptionAsync(
            id, request ?? new FreezeSubscriptionRequest(), CurrentUserId, ct);
        return result.IsSuccess
            ? OkResult(result.Data!, "Đã bảo lưu gói tập thành công.")
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // POST /api/v1/memberships/subscriptions/{id}/unfreeze  — mở lại gói bảo lưu (STAFF)
    // ─────────────────────────────────────────────────────────────────────────
    [HttpPost("subscriptions/{id:long}/unfreeze")]
    [Authorize(Policy = "RequireStaff")]
    [ProducesResponseType(typeof(SubscriptionResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> UnfreezeSubscription(long id, CancellationToken ct)
    {
        var result = await membershipService.UnfreezeSubscriptionAsync(id, CurrentUserId, ct);
        return result.IsSuccess
            ? OkResult(result.Data!, "Đã kích hoạt lại gói tập sau thời gian bảo lưu.")
            : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // POST /api/v1/memberships/subscriptions/{id}/cancel  — huỷ (STAFF)
    // ─────────────────────────────────────────────────────────────────────────
    [HttpPost("subscriptions/{id:long}/cancel")]
    [Authorize(Policy = "RequireStaff")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> CancelSubscription(long id, CancellationToken ct)
    {
        var result = await membershipService.CancelSubscriptionAsync(id, CurrentUserId, ct);
        return result.IsSuccess ? NoContentResult() : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // =========================================================================
    // NÂNG CẤP GÓI (UPGRADE)
    // =========================================================================

    // POST /api/v1/memberships/subscriptions/upgrade — hội viên tự nâng cấp gói của mình
    [HttpPost("subscriptions/upgrade")]
    [Authorize(Policy = "RequireMember")]
    [ProducesResponseType(typeof(UpgradeSubscriptionResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpgradeMySubscription(
        [FromBody] UpgradeSubscriptionRequest request, CancellationToken ct)
    {
        var result = await paymentService.CreateUpgradeOrderAsync(CurrentUserId, request.NewPlanId, CurrentUserId, buildCheckout: true, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }

    // POST /api/v1/memberships/subscriptions/{id}/upgrade — nhân viên nâng cấp gói cho hội viên
    [HttpPost("subscriptions/{id:long}/upgrade")]
    [Authorize(Policy = "RequireStaff")]
    [ProducesResponseType(typeof(UpgradeSubscriptionResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpgradeSubscription(
        long id, [FromBody] UpgradeSubscriptionRequest request, CancellationToken ct)
    {
        var sub = await membershipService.GetSubscriptionByIdAsync(id, ct);
        if (!sub.IsSuccess) return ServiceError(sub.ErrorCode!, sub.ErrorMessage);

        // Nhân viên tạo đơn nâng cấp ⇒ thu phần chênh lệch tại quầy (POST /payments/counter với subscriptionId).
        var result = await paymentService.CreateUpgradeOrderAsync(sub.Data!.MemberId, request.NewPlanId, CurrentUserId, buildCheckout: false, ct);
        return result.IsSuccess ? OkResult(result.Data!) : ServiceError(result.ErrorCode!, result.ErrorMessage);
    }
}
