using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Domain.Repositories;

public interface IWorkoutPlanRepository : IBaseRepository<WorkoutPlan>
{
    Task<IReadOnlyList<WorkoutPlan>> GetByCoachAsync(long coachId, CancellationToken ct = default);
    Task<IReadOnlyList<WorkoutPlan>> GetByMemberAsync(long memberId, CancellationToken ct = default);

    /// <summary>Giáo án đang áp dụng cho một học viên: giáo án cá nhân + giáo án của các lớp học viên tham gia.</summary>
    Task<IReadOnlyList<WorkoutPlan>> GetActiveForMemberAsync(
        long memberId, IReadOnlyCollection<int> classIds, CancellationToken ct = default);
}
