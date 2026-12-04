using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Domain.Repositories;

public interface IInvoiceRepository : IBaseRepository<Invoice>
{
    /// <summary>Hoá đơn của 1 payment, kèm Payment và người xuất hoá đơn.</summary>
    Task<Invoice?> GetByPaymentIdAsync(long paymentId, CancellationToken ct = default);
}
