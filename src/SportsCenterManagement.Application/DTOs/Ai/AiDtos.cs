using System.ComponentModel.DataAnnotations;
using SportsCenterManagement.Application.DTOs.Coach;

namespace SportsCenterManagement.Application.DTOs.Ai;

/// <summary>Yêu cầu gợi ý kế hoạch tập luyện bằng AI (dùng cho HLV hoặc chính hội viên).</summary>
public sealed class AiWorkoutRecommendationRequest
{
    /// <summary>ID hội viên cần được gợi ý. Khi gọi dưới bề mặt chính mình (me) thì bỏ trống.</summary>
    public long? MemberId { get; init; }

    /// <summary>Ghi đè mục tiêu tập luyện (nếu muốn thử giả định khác).</summary>
    public string? Goal { get; init; }

    /// <summary>Ghi đè trình độ (nếu muốn thử giả định khác).</summary>
    public string? Level { get; init; }

    [Range(1, 7)]
    public int DaysPerWeek { get; init; } = 3;

    /// <summary>Tập trung: STRENGTH | CARDIO | FLEXIBILITY | BALANCE | MIXED.</summary>
    [RegularExpression("^(STRENGTH|CARDIO|FLEXIBILITY|BALANCE|MIXED)$")]
    public string? Focus { get; init; }

    public string? Notes { get; init; }

    /// <summary>Hệ số cường độ áp dụng cho kế hoạch (0.5–2.0). 1 = bình thường; "gấp đôi" → 2, "giảm một nửa" → 0.5.</summary>
    [Range(0.5, 2.0)]
    public double? IntensityMultiplier { get; init; }
}

/// <summary>Một bài tập được AI đề xuất.</summary>
public sealed class AiExerciseDto
{
    public string DayOfWeek { get; init; } = default!;   // MON | TUE | ...
    public TimeOnly? StartTime { get; init; }
    public string ExerciseName { get; init; } = default!;
    public int? Sets { get; init; }
    public int? Reps { get; init; }
    public int? DurationMinutes { get; init; }
    public string? Note { get; init; }
}

/// <summary>Một khung buổi cố định của lớp (thứ + giờ bắt đầu, giờ Việt Nam).</summary>
public sealed class AiScheduleSlotDto
{
    public string DayOfWeek { get; init; } = default!;   // MON | TUE | ...
    public TimeOnly StartTime { get; init; }
}

/// <summary>Yêu cầu gợi ý kế hoạch cho CẢ LỚP (HLV).</summary>
public sealed class AiClassRecommendationRequest
{
    [Range(1, int.MaxValue)]
    public int ClassId { get; init; }

    /// <summary>Không còn dùng: số buổi/tuần lấy từ lịch thật của lớp.</summary>
    [Range(1, 7)]
    public int DaysPerWeek { get; init; } = 3;
    /// <summary>Ghi đè trọng tâm (MIXED|STRENGTH|CARDIO|FLEXIBILITY). Bỏ trống = suy ra từ mục tiêu trong hồ sơ.</summary>
    public string? Focus { get; init; }
    /// <summary>Yêu cầu thêm của HLV (có thể nêu riêng từng học viên, vd "Vy 2 buổi, reps giảm 20%").</summary>
    public string? Notes { get; init; }
    /// <summary>Chỉ gợi ý cho các học viên này (phải thuộc lớp). Bỏ trống = mọi học viên của lớp.</summary>
    public List<long>? MemberIds { get; init; }
    /// <summary>true = một giáo án CHUNG cho cả lớp (trả về 1 phần tử với MemberId = 0).</summary>
    public bool Shared { get; init; }
}

/// <summary>Thông tin một học viên trong lớp (để HLV cân nhắc khi lên kế hoạch cả lớp).</summary>
public sealed class AiClassMemberDto
{
    public long MemberId { get; init; }
    public string FullName { get; init; } = default!;
    /// <summary>Số buổi học viên đã đăng ký trong 7 ngày tới.</summary>
    public int RegisteredSessions { get; init; }
    /// <summary>Số kế hoạch riêng HLV đã tạo (ACTIVE/DRAFT) cho học viên này.</summary>
    public int ExistingPlans { get; init; }
    /// <summary>Số cặp buổi bị trùng giờ (cảnh báo để HLV xử lý).</summary>
    public int ConflictCount { get; init; }
}

/// <summary>Kế hoạch riêng cho MỘT học viên trong lớp, do AI sinh (đã cân nhắc prompt HLV).</summary>
public sealed class AiStudentPlanDto
{
    public long MemberId { get; init; }
    public string FullName { get; init; } = default!;
    public int RegisteredSessions { get; init; }
    public int ExistingPlans { get; init; }
    public int ConflictCount { get; init; }
    /// <summary>Lý do/điều chỉnh AI áp dụng riêng cho học viên này (vd "Vy giảm 20% reps").</summary>
    public string Rationale { get; init; } = default!;
    public List<AiExerciseDto> Exercises { get; init; } = [];
}

/// <summary>Gợi ý kế hoạch tập cho cả lớp — kèm kế hoạch riêng từng học viên để HLV chỉnh &amp; lưu.</summary>
public sealed class AiClassRecommendationResponse
{
    public int ClassId { get; init; }
    public string ClassName { get; init; } = default!;
    public string? Sport { get; init; }
    public string Level { get; init; } = default!;
    /// <summary>Số thứ trong tuần có buổi học — lấy từ lịch thật của lớp.</summary>
    public int DaysPerWeek { get; init; }
    /// <summary>Thời lượng mỗi buổi của lớp (phút).</summary>
    public int DurationMinutes { get; init; }
    /// <summary>Lịch cố định của lớp (thứ + giờ) mà bài tập đã được xếp vào.</summary>
    public List<AiScheduleSlotDto> ScheduleSlots { get; init; } = [];
    public string Summary { get; init; } = default!;
    public string Rationale { get; init; } = default!;
    public string Disclaimer { get; init; } = default!;
    /// <summary>Kế hoạch riêng từng học viên (đã áp dụng prompt HLV).</summary>
    public List<AiStudentPlanDto> Students { get; init; } = [];
    public DateTimeOffset GeneratedAt { get; init; }
}

/// <summary>Lớp mà học viên đã đăng ký (dùng để HLV tham khảo/auto-fill).</summary>
public sealed class AiEnrolledClassDto
{
    public int ClassId { get; init; }
    public string ClassName { get; init; } = default!;
    public string Code { get; init; } = default!;
    public string? Sport { get; init; }
    public string? Level { get; init; }
}

/// <summary>Kết quả gợi ý kế hoạch tập luyện từ AI (trước khi HLV xem xét &amp; lưu thành kế hoạch thật).</summary>
public sealed class AiWorkoutRecommendationResponse
{
    public long MemberId { get; init; }
    public string MemberName { get; init; } = default!;
    public string Goal { get; init; } = default!;
    public string Level { get; init; } = default!;
    public int RecommendedDaysPerWeek { get; init; }
    public List<AiExerciseDto> Exercises { get; init; } = [];
    public string Summary { get; init; } = default!;
    public string Rationale { get; init; } = default!;
    public string Disclaimer { get; init; } = default!;
    /// <summary>Các lớp hội viên đã đăng ký — để HLV tham khảo và auto-fill, HLV tự quyết.</summary>
    public List<AiEnrolledClassDto> EnrolledClasses { get; init; } = [];
    public DateTimeOffset GeneratedAt { get; init; }
}

/// <summary>Một lượt hội thoại trước đó (dùng làm ngữ cảnh cho AI).</summary>
public sealed class AiChatTurn
{
    /// <summary>user | ai</summary>
    public string Role { get; init; } = "user";
    public string Content { get; init; } = default!;
}

/// <summary>Yêu cầu hỏi trợ lý AI.</summary>
public sealed class AiAssistantRequest
{
    [Required]
    public string Message { get; init; } = default!;

    /// <summary>Lịch sử hội thoại gần đây (tối đa vài lượt) để AI hiểu câu nối tiếp như "giảm cường độ".</summary>
    public IReadOnlyList<AiChatTurn>? History { get; init; }
}

/// <summary>Câu trả lời từ trợ lý AI.</summary>
public sealed class AiAssistantResponse
{
    public string Answer { get; init; } = default!;
    public string Intent { get; init; } = default!;        // MEMBERSHIP | SCHEDULE | WORKOUT | CENTER | ESCALATE | UNKNOWN
    public string AnsweredBy { get; init; } = "AI";        // AI | AI_SUGGESTED_SUPPORT
    public bool CanEscalate { get; init; }
    public object? GroundingData { get; init; }
    /// <summary>Nút hành động bấm được kèm theo câu trả lời (đăng ký lớp / xem lịch / gia hạn…).</summary>
    public IReadOnlyList<AiActionDto> Actions { get; init; } = [];
    public DateTimeOffset GeneratedAt { get; init; }
}

/// <summary>Một hành động gợi ý kèm câu trả lời AI.</summary>
public sealed class AiActionDto
{
    public string Label { get; init; } = default!;
    /// <summary>NAVIGATE (đi tới <see cref="Url"/>) hoặc REGISTER_CLASS (đăng ký buổi <see cref="SessionId"/>).</summary>
    public string Kind { get; init; } = "NAVIGATE";
    public long? SessionId { get; init; }
    public string? Url { get; init; }
    /// <summary>primary | secondary — gợi ý kiểu hiển thị nút.</summary>
    public string? Tone { get; init; }
}
