using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Domain.Repositories;

public interface ICoachAttendanceRepository : IBaseRepository<CoachAttendance>
{
    /// <summary>
    /// Các buổi dạy (chưa huỷ) bắt đầu trong [from, to) kèm Class/Room/Coach,
    /// lọc theo tên HLV / tên lớp / SĐT HLV nếu có <paramref name="keyword"/>.
    /// </summary>
    Task<IReadOnlyList<ClassSession>> GetSessionsInRangeAsync(
        DateTimeOffset from, DateTimeOffset to, string? keyword, CancellationToken ct = default);

    /// <summary>Bản ghi điểm danh HLV của các buổi (kèm người ghi nhận).</summary>
    Task<IReadOnlyList<CoachAttendance>> GetBySessionIdsAsync(
        IReadOnlyCollection<long> sessionIds, CancellationToken ct = default);

    Task<CoachAttendance?> GetBySessionIdAsync(long sessionId, CancellationToken ct = default);
}
