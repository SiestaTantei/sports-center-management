using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Repositories;

public sealed class InvoiceRepository(SportsCenterDbContext db)
    : BaseRepository<Invoice>(db), IInvoiceRepository
{
    public async Task<Invoice?> GetByPaymentIdAsync(long paymentId, CancellationToken ct = default) =>
        await Set
            .Include(i => i.Payment)
            .FirstOrDefaultAsync(i => i.PaymentId == paymentId, ct);
}
