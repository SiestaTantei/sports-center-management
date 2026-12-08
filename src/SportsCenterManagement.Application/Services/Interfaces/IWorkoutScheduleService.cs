using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Coach;

namespace SportsCenterManagement.Application.Services.Interfaces;

/// <summary>Trải giáo án theo ngày trong tuần thành lịch tập thực tế cho từng học viên.</summary>
public interface IWorkoutScheduleService
{
    /// <summary>Lịch tập của một học viên trong khoảng ngày (gồm giáo án cá nhân + giáo án lớp học viên tham gia).</summary>
    Task<ServiceResult<IReadOnlyList<WorkoutScheduleDayResponse>>> GetForMemberAsync(
        long memberId, DateOnly from, DateOnly to, CancellationToken ct = default);
}
