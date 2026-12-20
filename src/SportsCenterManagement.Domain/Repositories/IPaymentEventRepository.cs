using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Domain.Repositories;

public interface IPaymentEventRepository : IBaseRepository<PaymentEvent>
{
    /// <summary>Các mốc sự kiện của 1 đơn, sắp theo thời gian tăng dần.</summary>
    Task<IReadOnlyList<PaymentEvent>> GetByPaymentIdAsync(long paymentId, CancellationToken ct = default);
}
