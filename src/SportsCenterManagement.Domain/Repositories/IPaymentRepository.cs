using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Domain.Repositories;

public interface IPaymentRepository : IBaseRepository<Payment>
{
    Task<Payment?> GetByCodeAsync(string paymentCode, CancellationToken ct = default);
    Task<(IReadOnlyList<Payment> Items, int TotalCount)> GetPagedAsync(
        long? memberId, string? status, DateOnly? from, DateOnly? to,
        int page, int pageSize, CancellationToken ct = default);
}
