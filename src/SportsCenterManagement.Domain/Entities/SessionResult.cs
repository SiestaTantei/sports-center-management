namespace SportsCenterManagement.Domain.Entities;

/// <summary>Kết quả & đánh giá một buổi tập của một học viên do Huấn luyện viên ghi nhận.</summary>
public class SessionResult
{
    public long Id { get; set; }
    public long SessionId { get; set; }
    public long MemberId { get; set; }
    public long CoachId { get; set; }
    public string AttendanceStatus { get; set; } = "ATTENDED";  // BookingStatus
    public int? PerformanceScore { get; set; }                   // 1..5
    public string? CoachFeedback { get; set; }                   // nhận xét
    public string? ProgressNote { get; set; }                    // ghi nhận tiến độ
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
