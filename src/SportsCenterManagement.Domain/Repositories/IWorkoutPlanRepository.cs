using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Domain.Repositories;

public interface IWorkoutPlanRepository : IBaseRepository<WorkoutPlan>
{
    Task<IReadOnlyList<WorkoutPlan>> GetByCoachAsync(long coachId, CancellationToken ct = default);
    Task<IReadOnlyList<WorkoutPlan>> GetByMemberAsync(long memberId, CancellationToken ct = default);

    /// <summary>Giáo án đang áp dụng cho một học viên: giáo án cá nhân + giáo án của các lớp học viên tham gia.</summary>
    Task<IReadOnlyList<WorkoutPlan>> GetActiveForMemberAsync(
        long memberId, IReadOnlyCollection<int> classIds, CancellationToken ct = default);

    /// <summary>
    /// Các kế hoạch ACTIVE cùng lớp, có khoảng ngày chồng lên [start, end] (ngày null = không giới hạn):
    /// kế hoạch riêng của các học viên trong <paramref name="memberIds"/>, hoặc kế hoạch cả lớp khi danh sách rỗng.
    /// </summary>
    /// <summary>Mọi kế hoạch học viên được xem: kế hoạch riêng + kế hoạch chung của các lớp học viên tham gia (mọi trạng thái).</summary>
    Task<IReadOnlyList<WorkoutPlan>> GetForMemberIncludingClassesAsync(
        long memberId, IReadOnlyCollection<int> classIds, CancellationToken ct = default);

    Task<IReadOnlyList<WorkoutPlan>> GetActiveOverlappingAsync(
        int classId, IReadOnlyCollection<long> memberIds, DateOnly? start, DateOnly? end, CancellationToken ct = default);
}
