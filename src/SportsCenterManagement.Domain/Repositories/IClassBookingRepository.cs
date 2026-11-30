using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Domain.Repositories;

public interface IClassBookingRepository : IBaseRepository<ClassBooking>
{
    Task<ClassBooking?> GetActiveBookingAsync(long sessionId, long memberId, CancellationToken ct = default);
    Task<(IReadOnlyList<ClassBooking> Items, int TotalCount)> GetPagedAsync(
        long? memberId, long? sessionId, string? status,
        int page, int pageSize, CancellationToken ct = default);
}
