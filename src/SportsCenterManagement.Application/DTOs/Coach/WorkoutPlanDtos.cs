using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Coach;

/// <summary>Một bài tập trong kế hoạch tập luyện.</summary>
public sealed class WorkoutPlanExerciseDto
{
    public string? DayOfWeek { get; init; }            // MON | TUE | ... hoặc "Ngày 1"
    /// <summary>Ngày cụ thể của buổi tập. Có ngày thì buổi tập chỉ rơi đúng ngày này (dùng cho tập bù/đổi lịch).</summary>
    public DateOnly? Date { get; init; }
    /// <summary>Giờ bắt đầu buổi tập (VD 18:00).</summary>
    public TimeOnly? StartTime { get; init; }
    /// <summary>Ghi chú cho riêng buổi tập/ngày này (nghỉ lễ, tập bù, đổi phòng…).</summary>
    public string? DayNote { get; init; }
    [Required]
    public string ExerciseName { get; init; } = default!;
    public int? Sets { get; init; }
    public int? Reps { get; init; }
    public int? DurationMinutes { get; init; }
    public string? Notes { get; init; }
}

/// <summary>
/// Tạo kế hoạch tập luyện.
/// <list type="bullet">
/// <item>Chỉ <c>ClassId</c> (không học viên): 1 kế hoạch chung cho cả lớp, gồm cả học viên vào lớp sau.</item>
/// <item>Có học viên (<c>MemberIds</c> và/hoặc <c>MemberId</c>): mỗi học viên 1 kế hoạch riêng;
/// <c>ClassId</c> (nếu có) chỉ ghi nhận lớp gốc, không làm kế hoạch hiện cho cả lớp.</item>
/// </list>
/// </summary>
public sealed class CreateWorkoutPlanRequest
{
    /// <summary>Một học viên (giữ cho tương thích). Gộp chung với <see cref="MemberIds"/>.</summary>
    public long? MemberId { get; init; }
    /// <summary>Danh sách học viên nhận kế hoạch; mỗi người một bản riêng.</summary>
    public List<long>? MemberIds { get; init; }
    /// <summary>Lớp HLV dạy. Không có học viên => kế hoạch cả lớp.</summary>
    public int? ClassId { get; init; }
    [Required]
    public string Title { get; init; } = default!;
    public string? Description { get; init; }
    public DateOnly? StartDate { get; init; }
    public DateOnly? EndDate { get; init; }
    /// <summary>Trạng thái ban đầu (mặc định DRAFT). Gửi ACTIVE để áp dụng ngay lên lịch.</summary>
    public string? Status { get; init; }
    public List<WorkoutPlanExerciseDto> Exercises { get; init; } = [];
}

/// <summary>Cập nhật kế hoạch tập luyện.</summary>
public sealed class UpdateWorkoutPlanRequest
{
    public string? Title { get; init; }
    public string? Description { get; init; }
    public string? Status { get; init; }
    public DateOnly? StartDate { get; init; }
    public DateOnly? EndDate { get; init; }
    public List<WorkoutPlanExerciseDto>? Exercises { get; init; }
}

/// <summary>Phản hồi kế hoạch tập luyện.</summary>
public sealed class WorkoutPlanResponse
{
    public long PlanId { get; init; }
    public long CoachId { get; init; }
    public long? MemberId { get; init; }
    public int? ClassId { get; init; }
    public string Title { get; init; } = default!;
    public string? Description { get; init; }
    public IReadOnlyList<WorkoutPlanExerciseDto> Exercises { get; init; } = [];
    public DateOnly? StartDate { get; init; }
    public DateOnly? EndDate { get; init; }
    public string Status { get; init; } = default!;
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
}

/// <summary>Một ngày có bài tập theo giáo án (đã trải lịch theo ngày trong tuần).</summary>
public sealed class WorkoutScheduleDayResponse
{
    public DateOnly Date { get; init; }
    public string DayOfWeek { get; init; } = default!;   // MON | TUE | ...
    public IReadOnlyList<WorkoutScheduleItemResponse> Plans { get; init; } = [];
}

/// <summary>Giáo án áp dụng trong một ngày cụ thể của lịch tập.</summary>
public sealed class WorkoutScheduleItemResponse
{
    public long PlanId { get; init; }
    public string Title { get; init; } = default!;
    public long CoachId { get; init; }
    public int? ClassId { get; init; }
    /// <summary>Giờ bắt đầu buổi tập (nếu có).</summary>
    public TimeOnly? StartTime { get; init; }
    /// <summary>Ghi chú của buổi/ngày này (nghỉ lễ, tập bù…).</summary>
    public string? Note { get; init; }
    public IReadOnlyList<WorkoutPlanExerciseDto> Exercises { get; init; } = [];
}
