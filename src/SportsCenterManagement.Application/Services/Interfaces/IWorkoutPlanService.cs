using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Coach;

namespace SportsCenterManagement.Application.Services.Interfaces;

public interface IWorkoutPlanService
{
    /// <summary>Tạo kế hoạch: 1 bản cho cả lớp, hoặc 1 bản riêng cho mỗi học viên được chọn.</summary>
    Task<ServiceResult<IReadOnlyList<WorkoutPlanResponse>>> CreateAsync(CreateWorkoutPlanRequest request, long coachId, CancellationToken ct = default);
    Task<ServiceResult<IReadOnlyList<WorkoutPlanResponse>>> GetMineAsync(long coachId, CancellationToken ct = default);
    Task<ServiceResult<WorkoutPlanResponse>> GetByIdAsync(long planId, long coachId, CancellationToken ct = default);
    Task<ServiceResult<WorkoutPlanResponse>> UpdateAsync(long planId, UpdateWorkoutPlanRequest request, long coachId, CancellationToken ct = default);
    Task<ServiceResult<IReadOnlyList<WorkoutPlanResponse>>> GetByMemberAsync(long memberId, CancellationToken ct = default);
    /// <summary>Kế hoạch học viên tự xem: bỏ kế hoạch nháp và đã lưu trữ.</summary>
    Task<ServiceResult<IReadOnlyList<WorkoutPlanResponse>>> GetVisibleToMemberAsync(long memberId, CancellationToken ct = default);
    /// <summary>Xoá hẳn kế hoạch của chính HLV; chỉ cho kế hoạch đã lưu trữ.</summary>
    Task<ServiceResult> DeleteAsync(long planId, long coachId, CancellationToken ct = default);
}
