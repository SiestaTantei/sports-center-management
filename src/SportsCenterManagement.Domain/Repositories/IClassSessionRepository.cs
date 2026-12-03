using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Domain.Repositories;

public interface IClassSessionRepository : IBaseRepository<ClassSession>
{
    Task<ClassSession?> LockByIdAsync(long sessionId, CancellationToken ct = default);
    Task<ClassSession?> GetByIdWithDetailsAsync(long sessionId, CancellationToken ct = default);
    Task<ClassSession?> GetByIdWithBookingsAsync(long sessionId, CancellationToken ct = default);
    Task<(IReadOnlyList<ClassSession> Items, int TotalCount)> GetPagedAsync(
        int? classId,
        int? sportId,
        int? roomId,
        long? coachId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        string? status,
        int page,
        int pageSize,
        CancellationToken ct = default);
    Task<bool> HasRoomConflictAsync(
        int roomId,
        DateTimeOffset start,
        DateTimeOffset end,
        long? excludeSessionId = null,
        CancellationToken ct = default);
    Task<bool> HasCoachConflictAsync(
        long coachId,
        DateTimeOffset start,
        DateTimeOffset end,
        long? excludeSessionId = null,
        CancellationToken ct = default);
}
