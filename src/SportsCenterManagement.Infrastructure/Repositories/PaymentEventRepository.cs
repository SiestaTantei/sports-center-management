using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Repositories;

public sealed class PaymentEventRepository(SportsCenterDbContext db)
    : BaseRepository<PaymentEvent>(db), IPaymentEventRepository
{
    public async Task<IReadOnlyList<PaymentEvent>> GetByPaymentIdAsync(long paymentId, CancellationToken ct = default) =>
        await Set
            .Where(e => e.PaymentId == paymentId)
            .OrderBy(e => e.CreatedAt).ThenBy(e => e.Id)
            .ToListAsync(ct);
}
