using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Coach;

/// <summary>Một bài tập trong kế hoạch tập luyện.</summary>
public sealed class WorkoutPlanExerciseDto
{
    public string? DayOfWeek { get; init; }            // MON | TUE | ... hoặc "Ngày 1"
    [Required]
    public string ExerciseName { get; init; } = default!;
    public int? Sets { get; init; }
    public int? Reps { get; init; }
    public int? DurationMinutes { get; init; }
    public string? Notes { get; init; }
}

/// <summary>Tạo kế hoạch tập luyện (cho học viên hoặc cho lớp).</summary>
public sealed class CreateWorkoutPlanRequest
{
    public long? MemberId { get; init; }               // null => kế hoạch theo lớp
    public int? ClassId { get; init; }                  // null => kế hoạch cá nhân
    [Required]
    public string Title { get; init; } = default!;
    public string? Description { get; init; }
    public DateOnly? StartDate { get; init; }
    public DateOnly? EndDate { get; init; }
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
