using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Domain.Repositories;

public interface IWorkoutPlanRepository : IBaseRepository<WorkoutPlan>
{
    Task<IReadOnlyList<WorkoutPlan>> GetByCoachAsync(long coachId, CancellationToken ct = default);
    Task<IReadOnlyList<WorkoutPlan>> GetByMemberAsync(long memberId, CancellationToken ct = default);
}
