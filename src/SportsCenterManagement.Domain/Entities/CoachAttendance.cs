namespace SportsCenterManagement.Domain.Entities;

/// <summary>Điểm danh HLV cho một buổi dạy (mỗi buổi tối đa 1 bản ghi). Lễ tân / Quản lý ghi nhận.</summary>
public class CoachAttendance
{
    public long Id { get; set; }
    public long SessionId { get; set; }
    public long CoachId { get; set; }
    public string Status { get; set; } = "PRESENT";   // PRESENT | LATE | ABSENT
    public DateTimeOffset? CheckedInAt { get; set; }
    public long RecordedBy { get; set; }
    public string? Note { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    // Navigation
    public ClassSession Session { get; set; } = default!;
    public User Coach { get; set; } = default!;
    public User RecordedByStaff { get; set; } = default!;
}
