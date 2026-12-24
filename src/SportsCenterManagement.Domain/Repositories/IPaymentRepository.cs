using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Domain.Repositories;

public interface IPaymentRepository : IBaseRepository<Payment>
{
    /// <summary>Cấp trước Id từ sequence của bảng payments — dùng để sinh payment_code theo Id.</summary>
    Task<long> NextIdAsync(CancellationToken ct = default);

    Task<Payment?> GetByCodeAsync(string paymentCode, CancellationToken ct = default);

    /// <summary>Payment kèm Member, Subscription.Plan, Invoice — dùng để trả response.</summary>
    Task<Payment?> GetByIdWithDetailsAsync(long paymentId, CancellationToken ct = default);

    /// <summary>Payment PENDING (mới nhất) của 1 subscription.</summary>
    Task<Payment?> GetPendingBySubscriptionIdAsync(long subscriptionId, CancellationToken ct = default);

    /// <summary>Tất cả payment PENDING của 1 subscription (để huỷ khi huỷ gói).</summary>
    Task<IReadOnlyList<Payment>> GetAllPendingBySubscriptionIdAsync(long subscriptionId, CancellationToken ct = default);

    /// <summary>Subscription đã có giao dịch bị hoàn tiền chưa.</summary>
    Task<bool> HasRefundedForSubscriptionAsync(long subscriptionId, CancellationToken ct = default);

    /// <summary>Subscription có giao dịch đã thanh toán và chưa bị hoàn (status PAID).</summary>
    Task<bool> HasPaidForSubscriptionAsync(long subscriptionId, CancellationToken ct = default);

    /// <summary>Các đơn online PENDING của member (để tái sử dụng / huỷ khi checkout lại).</summary>
    Task<IReadOnlyList<Payment>> GetPendingOnlineByMemberIdAsync(long memberId, CancellationToken ct = default);

    /// <summary>Id các đơn online PENDING đã tạo trước <paramref name="createdBefore"/> (quá hạn thanh toán).</summary>
    Task<IReadOnlyList<long>> GetStalePendingOnlineIdsAsync(
        DateTimeOffset createdBefore, int take, CancellationToken ct = default);

    Task<(IReadOnlyList<Payment> Items, int TotalCount)> GetPagedAsync(
        long? memberId, string? code, string? status, string? paymentMethod,
        DateTimeOffset? from, DateTimeOffset? to,
        int page, int pageSize, CancellationToken ct = default);
}
