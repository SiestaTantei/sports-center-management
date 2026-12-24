using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Repositories;

public sealed class PaymentRepository(SportsCenterDbContext db)
    : BaseRepository<Payment>(db), IPaymentRepository
{
    public async Task<long> NextIdAsync(CancellationToken ct = default) =>
        await Db.Database
            .SqlQueryRaw<long>("SELECT nextval(pg_get_serial_sequence('payments', 'id')) AS \"Value\"")
            .SingleAsync(ct);

    public async Task<Payment?> GetByCodeAsync(string paymentCode, CancellationToken ct = default) =>
        await WithDetails().FirstOrDefaultAsync(p => p.PaymentCode == paymentCode, ct);

    public async Task<Payment?> GetByIdWithDetailsAsync(long paymentId, CancellationToken ct = default) =>
        await WithDetails().FirstOrDefaultAsync(p => p.Id == paymentId, ct);

    public async Task<Payment?> GetPendingBySubscriptionIdAsync(long subscriptionId, CancellationToken ct = default) =>
        await Set
            .Where(p => p.SubscriptionId == subscriptionId && p.Status == PaymentStatus.Pending)
            .OrderByDescending(p => p.CreatedAt)
            .FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<Payment>> GetAllPendingBySubscriptionIdAsync(long subscriptionId, CancellationToken ct = default) =>
        await Set
            .Where(p => p.SubscriptionId == subscriptionId && p.Status == PaymentStatus.Pending)
            .OrderBy(p => p.Id)
            .ToListAsync(ct);

    public async Task<bool> HasRefundedForSubscriptionAsync(long subscriptionId, CancellationToken ct = default) =>
        await Set.AnyAsync(p => p.SubscriptionId == subscriptionId && p.Status == PaymentStatus.Refunded, ct);

    public async Task<bool> HasPaidForSubscriptionAsync(long subscriptionId, CancellationToken ct = default) =>
        await Set.AnyAsync(p => p.SubscriptionId == subscriptionId && p.Status == PaymentStatus.Paid, ct);

    public async Task<IReadOnlyList<Payment>> GetPendingOnlineByMemberIdAsync(long memberId, CancellationToken ct = default) =>
        await Set
            .Include(p => p.Subscription)
            .Where(p => p.MemberId == memberId
                     && p.Status == PaymentStatus.Pending
                     && p.PaymentMethod == PaymentMethod.OnlineGateway)
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<long>> GetStalePendingOnlineIdsAsync(
        DateTimeOffset createdBefore, int take, CancellationToken ct = default) =>
        await Set
            .Where(p => p.Status == PaymentStatus.Pending
                     && p.PaymentMethod == PaymentMethod.OnlineGateway
                     && p.CreatedAt < createdBefore)
            .OrderBy(p => p.CreatedAt)
            .Select(p => p.Id)
            .Take(take)
            .ToListAsync(ct);

    public async Task<(IReadOnlyList<Payment> Items, int TotalCount)> GetPagedAsync(
        long? memberId, string? code, string? status, string? paymentMethod,
        DateTimeOffset? from, DateTimeOffset? to,
        int page, int pageSize, CancellationToken ct = default)
    {
        var query = WithDetails().AsNoTracking();

        if (memberId.HasValue)
            query = query.Where(p => p.MemberId == memberId.Value);
        if (!string.IsNullOrWhiteSpace(code))
        {
            var pattern = "%" + EscapeLike(code.Trim()) + "%";
            query = query.Where(p => EF.Functions.ILike(p.PaymentCode, pattern, @"\"));
        }
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(p => p.Status == status);
        if (!string.IsNullOrWhiteSpace(paymentMethod))
            query = query.Where(p => p.PaymentMethod == paymentMethod);
        if (from.HasValue)
            query = query.Where(p => p.CreatedAt >= from.Value);
        if (to.HasValue)
            query = query.Where(p => p.CreatedAt < to.Value);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(p => p.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    private static string EscapeLike(string value) =>
        value.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");

    private IQueryable<Payment> WithDetails() =>
        Set
            .Include(p => p.Member)
            .Include(p => p.Subscription).ThenInclude(s => s.Plan)
            .Include(p => p.Invoice);
}
