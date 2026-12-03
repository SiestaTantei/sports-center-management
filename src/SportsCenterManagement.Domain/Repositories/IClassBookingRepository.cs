using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Domain.Repositories;

public interface IClassBookingRepository : IBaseRepository<ClassBooking>
{
    Task<ClassBooking?> GetByIdWithDetailsAsync(long bookingId, CancellationToken ct = default);
    Task<bool> HasActiveBookingAsync(long sessionId, long memberId, CancellationToken ct = default);
    Task<bool> HasMemberTimeConflictAsync(long memberId, DateTimeOffset startUtc, DateTimeOffset endUtc, CancellationToken ct = default);
    Task<IReadOnlyList<ClassBooking>> GetMemberBookingsForDateRangeAsync(
        long memberId, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct = default);
    Task<(IReadOnlyList<ClassBooking> Items, int TotalCount)> GetPagedAsync(
        long? sessionId,
        long? memberId,
        string? status,
        DateTimeOffset? fromUtc,
        DateTimeOffset? toUtc,
        int page,
        int pageSize,
        CancellationToken ct = default);
}
