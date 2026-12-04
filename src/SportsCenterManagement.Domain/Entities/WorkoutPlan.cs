namespace SportsCenterManagement.Domain.Entities;

/// <summary>Kế hoạch tập luyện do Huấn luyện viên tạo cho một học viên hoặc cho một lớp.</summary>
public class WorkoutPlan
{
    public long Id { get; set; }
    public long CoachId { get; set; }          // HLV tạo kế hoạch
    public long? MemberId { get; set; }        // null => kế hoạch theo lớp
    public int? ClassId { get; set; }           // null => kế hoạch cá nhân
    public string Title { get; set; } = default!;
    public string? Description { get; set; }
    public string Exercises { get; set; } = "[]";   // JSONB: mảng bài tập
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public string Status { get; set; } = "DRAFT";   // DRAFT | ACTIVE | COMPLETED | ARCHIVED
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
