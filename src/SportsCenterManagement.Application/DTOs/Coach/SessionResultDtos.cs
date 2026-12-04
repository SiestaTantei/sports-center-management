using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Coach;

/// <summary>Ghi nhận kết quả & đánh giá buổi tập của một học viên.</summary>
public sealed class CreateSessionResultRequest
{
    [Required]
    public long MemberId { get; init; }
    public string? AttendanceStatus { get; init; }      // BOOKED | ATTENDED | NO_SHOW
    [Range(1, 5)]
    public int? PerformanceScore { get; init; }
    [MaxLength(1000)]
    public string? CoachFeedback { get; init; }
    [MaxLength(1000)]
    public string? ProgressNote { get; init; }
}

/// <summary>Phản hồi kết quả buổi tập.</summary>
public sealed class SessionResultResponse
{
    public long ResultId { get; init; }
    public long SessionId { get; init; }
    public DateTimeOffset? SessionStartTime { get; init; }
    public long MemberId { get; init; }
    public string? MemberName { get; init; }
    public long CoachId { get; init; }
    public string AttendanceStatus { get; init; } = default!;
    public int? PerformanceScore { get; init; }
    public string? CoachFeedback { get; init; }
    public string? ProgressNote { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}
