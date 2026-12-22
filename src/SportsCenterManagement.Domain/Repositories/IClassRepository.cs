using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Domain.Repositories;

public interface IClassRepository : IBaseRepository<Class>
{
    Task<IReadOnlyList<Class>> GetAllActiveAsync(CancellationToken ct = default);

    /// <summary>Các lớp lấy phòng này làm phòng mặc định (tracked).</summary>
    Task<IReadOnlyList<Class>> GetByDefaultRoomAsync(int roomId, CancellationToken ct = default);

    /// <summary>Các lớp lấy HLV này làm HLV mặc định (tracked).</summary>
    Task<IReadOnlyList<Class>> GetByDefaultCoachAsync(long coachId, CancellationToken ct = default);
    Task<Class?> GetByCodeAsync(string code, CancellationToken ct = default);
    Task<Class?> GetByIdWithDetailsAsync(int classId, CancellationToken ct = default);
    Task<(IReadOnlyList<Class> Items, int TotalCount)> GetPagedAsync(
        int? sportId,
        long? coachId,
        string? level,
        string? status,
        string? keyword,
        int page,
        int pageSize,
        CancellationToken ct = default);
}
