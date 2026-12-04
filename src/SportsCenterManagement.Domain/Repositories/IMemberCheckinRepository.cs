using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Domain.Repositories;

public interface IMemberCheckinRepository : IBaseRepository<MemberCheckin>
{
    Task<MemberCheckin?> GetByIdWithDetailsAsync(long id, CancellationToken ct = default);
    Task<MemberCheckin?> GetLatestByMemberSinceAsync(long memberId, DateTimeOffset sinceUtc, CancellationToken ct = default);
    Task<(IReadOnlyList<MemberCheckin> Items, int TotalCount, int WarningCount)> GetByDateRangePagedAsync(
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        string? keyword,
        string? status,
        int page,
        int pageSize,
        CancellationToken ct = default);
}
