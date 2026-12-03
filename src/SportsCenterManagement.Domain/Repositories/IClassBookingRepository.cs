using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Domain.Repositories;

public interface IClassBookingRepository : IBaseRepository<ClassBooking>
{
    Task<IBookingTransaction> BeginTransactionAsync(CancellationToken ct = default);
    Task<ClassBooking?> LockByIdAsync(long bookingId, CancellationToken ct = default);
    Task<bool> HasActiveBookingAsync(long sessionId, long memberId, CancellationToken ct = default);
    Task<bool> HasOverlappingBookingAsync(long memberId, DateTimeOffset start, DateTimeOffset end, CancellationToken ct = default);
    Task<ClassBooking?> GetActiveBookingAsync(long sessionId, long memberId, CancellationToken ct = default);
    Task<(IReadOnlyList<ClassBooking> Items, int TotalCount)> GetPagedAsync(
        long? memberId, long? sessionId, long? coachId, string? status,
        int page, int pageSize, CancellationToken ct = default);
}
