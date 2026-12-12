using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Repositories;

public sealed class WorkoutPlanRepository(SportsCenterDbContext db)
    : BaseRepository<WorkoutPlan>(db), IWorkoutPlanRepository
{
    public async Task<IReadOnlyList<WorkoutPlan>> GetByCoachAsync(long coachId, CancellationToken ct = default) =>
        await Set.AsNoTracking()
            .Where(x => x.CoachId == coachId)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<WorkoutPlan>> GetByMemberAsync(long memberId, CancellationToken ct = default) =>
        await Set.AsNoTracking()
            .Where(x => x.MemberId == memberId)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<WorkoutPlan>> GetActiveForMemberAsync(
        long memberId,
        IReadOnlyCollection<int> classIds,
        CancellationToken ct = default)
    {
        var query = Set.AsNoTracking().Where(x => x.Status == "ACTIVE");
        var ids = classIds.ToArray();

        query = ids.Length > 0
            // Kế hoạch cả lớp = có ClassId nhưng không gắn học viên. Kế hoạch cá nhân có ghi ClassId
            // (lớp gốc) vẫn chỉ hiện cho đúng học viên đó.
            ? query.Where(x => x.MemberId == memberId || (x.MemberId == null && x.ClassId != null && ids.Contains(x.ClassId.Value)))
            : query.Where(x => x.MemberId == memberId);

        return await query
            .OrderBy(x => x.StartDate)
            .ThenBy(x => x.CreatedAt)
            .ToListAsync(ct);
    }
}
