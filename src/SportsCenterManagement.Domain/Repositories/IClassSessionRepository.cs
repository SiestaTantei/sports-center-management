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

    /// <summary>Kiểm tra học viên có ít nhất một lần đặt chỗ trong lớp do HLV phụ trách.</summary>
    Task<bool> HasMemberInCoachSessionsAsync(long coachId, long memberId, CancellationToken ct = default);

    /// <summary>Danh sách ID học viên (distinct) đã từng đặt chỗ trong các buổi do HLV phụ trách.</summary>
    Task<IReadOnlyList<long>> GetCoachMemberIdsAsync(long coachId, CancellationToken ct = default);

    /// <summary>
    /// Học viên (distinct) đã đặt chỗ trong các buổi thuộc MỘT lớp do HLV phụ trách, kèm buổi sắp tới gần nhất
    /// (buổi chưa huỷ, chưa kết thúc tại <paramref name="nowUtc"/>) và buổi đã qua gần nhất.
    /// <c>NextSessionAt == null</c> nghĩa là học viên chỉ đặt các buổi đã qua.
    /// </summary>
    Task<IReadOnlyList<(long MemberId, DateTimeOffset? NextSessionAt, DateTimeOffset? LastSessionAt)>> GetCoachClassMemberActivityAsync(
        long coachId, int classId, DateTimeOffset nowUtc, CancellationToken ct = default);

    /// <summary>
    /// Giờ bắt đầu các buổi sắp tới (chưa huỷ, chưa kết thúc tại <paramref name="nowUtc"/>) mà từng học viên
    /// đã đặt chỗ (booking chưa huỷ) trong MỘT lớp do HLV phụ trách. Học viên không có buổi sắp tới không có trong kết quả.
    /// </summary>
    Task<IReadOnlyDictionary<long, IReadOnlyList<DateTimeOffset>>> GetCoachClassMemberUpcomingStartsAsync(
        long coachId, int classId, DateTimeOffset nowUtc, CancellationToken ct = default);

    /// <summary>
    /// Các lớp HLV đang dạy (kể cả tuần không có buổi) kèm số học viên từng đặt chỗ (<c>MemberCount</c>),
    /// số học viên có buổi sắp tới (<c>UpcomingMemberCount</c>) và số buổi sắp tới do HLV dạy (<c>UpcomingSessionCount</c>).
    /// </summary>
    Task<IReadOnlyList<(int ClassId, string ClassName, int MemberCount, int UpcomingMemberCount, int UpcomingSessionCount, string SportName, string Level)>> GetCoachClassesAsync(
        long coachId, DateTimeOffset nowUtc, CancellationToken ct = default);

    /// <summary>Các lớp mà học viên đã đặt chỗ (không tính lượt đã huỷ) — dùng để ghép giáo án theo lớp.</summary>
    Task<IReadOnlyList<int>> GetClassIdsForMemberAsync(long memberId, CancellationToken ct = default);

    /// <summary>ID các lớp (trong <paramref name="classIds"/>) đã có ít nhất một buổi học, kể cả buổi đã huỷ.</summary>
    Task<IReadOnlyList<int>> GetClassIdsWithSessionsAsync(
        IReadOnlyCollection<int> classIds, CancellationToken ct = default);

    /// <summary>Các buổi SCHEDULED của lớp bắt đầu từ <paramref name="fromUtc"/> (tracked, kèm Room) — dùng khi chuyển phòng cả lớp.</summary>
    /// <summary>Buổi SCHEDULED của phòng bắt đầu từ <paramref name="fromUtc"/> — kèm Class (tracked).</summary>
    Task<IReadOnlyList<ClassSession>> GetUpcomingScheduledByRoomAsync(
        int roomId, DateTimeOffset fromUtc, CancellationToken ct = default);

    /// <summary>Buổi SCHEDULED do HLV dạy bắt đầu từ <paramref name="fromUtc"/> — kèm Class, Room.</summary>
    Task<IReadOnlyList<ClassSession>> GetUpcomingScheduledByCoachAsync(
        long coachId, DateTimeOffset fromUtc, CancellationToken ct = default);

    Task<IReadOnlyList<ClassSession>> GetUpcomingScheduledByClassAsync(
        int classId, DateTimeOffset fromUtc, CancellationToken ct = default);

    /// <summary>Giờ bắt đầu các buổi chưa huỷ của các lớp, từ <paramref name="fromUtc"/> trở đi — dùng suy ra lịch cố định.</summary>
    Task<IReadOnlyList<(int ClassId, DateTimeOffset StartTime)>> GetSessionStartsAsync(
        IReadOnlyCollection<int> classIds, DateTimeOffset fromUtc, CancellationToken ct = default);
}
