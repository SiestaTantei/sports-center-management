using System.Text.Json;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Ai;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Application.Services.Implementations;

/// <summary>
/// Flow 5 — Gợi ý kế hoạch tập luyện.
///
/// Đây là một "AI engine" dạng luật (rule-based) chạy offline, không phụ thuộc dịch vụ ngoài:
/// dựa trên mục tiêu (FitnessGoal), trình độ (ExperienceLevel), focus và lịch sử tập luyện
/// (điểm hiệu suất trung bình của các buổi gần đây) để dựng một tuần tập mẫu.
/// Có thể thay phần lõi <see cref="BuildPlan"/> bằng lời gọi LLM sau này mà không đổi API.
/// </summary>
public sealed class AiWorkoutService(
    IUserRepository userRepo,
    ISessionResultRepository resultRepo,
    IClassSessionRepository sessionRepo,
    IClassRepository classRepo,
    IGeminiAiClient gemini) : IAiWorkoutService
{
    private const string Disclaimer =
        "Gợi ý do AI tạo ra chỉ mang tính tham khảo, không thay thế tư vấn của chuyên gia y tế. " +
        "Hội viên có bệnh lý hoặc chấn thương cần hỏi ý kiến bác sĩ trước khi tập.";

    public Task<ServiceResult<AiWorkoutRecommendationResponse>> RecommendForMemberAsync(
        long memberId, AiWorkoutRecommendationRequest request, CancellationToken ct = default) =>
        BuildAsync(memberId, request, ct);

    public Task<ServiceResult<AiWorkoutRecommendationResponse>> RecommendForSelfAsync(
        long memberId, AiWorkoutRecommendationRequest request, CancellationToken ct = default) =>
        BuildAsync(memberId, request, ct);

    private async Task<ServiceResult<AiWorkoutRecommendationResponse>> BuildAsync(
        long memberId, AiWorkoutRecommendationRequest request, CancellationToken ct)
    {
        var user = await userRepo.GetByIdWithProfileAsync(memberId, ct);
        if (user is null)
            return ServiceResult<AiWorkoutRecommendationResponse>.Failure(
                ErrorCodes.UserNotFound, "Không tìm thấy hội viên.");
        if (user.Role?.Code != RoleCodes.Member)
            return ServiceResult<AiWorkoutRecommendationResponse>.Failure(
                ErrorCodes.UserRoleMismatch, "Chỉ hội viên (MEMBER) mới có thể được gợi ý kế hoạch tập.");

        var profile = user.MemberProfile;
        var goal = (request.Goal ?? profile?.FitnessGoal ?? "GENERAL_FITNESS").Trim().ToUpperInvariant();
        var level = (request.Level ?? profile?.ExperienceLevel ?? "BEGINNER").Trim().ToUpperInvariant();
        var focus = (request.Focus ?? "MIXED").Trim().ToUpperInvariant();
        var days = Math.Clamp(request.DaysPerWeek, 1, 7);

        // Lịch sử tập: điểm hiệu suất trung bình (1..5) của các buổi gần đây để điều chỉnh cường độ.
        var history = await resultRepo.GetByMemberAsync(memberId, ct);
        var scored = history.Where(r => r.PerformanceScore.HasValue).ToList();
        var avgPerformance = scored.Count > 0 ? scored.Average(r => r.PerformanceScore!.Value) : (double?)null;

        var (exercises, summary, rationale) = await BuildPlanAsync(goal, level, focus, days, avgPerformance, request.Notes, ct);
        var enrolled = await LoadEnrolledClassesAsync(memberId, ct);

        return ServiceResult<AiWorkoutRecommendationResponse>.Success(new AiWorkoutRecommendationResponse
        {
            MemberId = memberId,
            MemberName = user.FullName,
            Goal = goal,
            Level = level,
            RecommendedDaysPerWeek = days,
            Exercises = exercises,
            Summary = summary,
            Rationale = rationale,
            Disclaimer = Disclaimer,
            EnrolledClasses = enrolled,
            GeneratedAt = DateTimeOffset.UtcNow,
        });
    }

    /// <summary>Lấy danh sách lớp hội viên đã đăng ký để HLV tham khảo/auto-fill.</summary>
    private async Task<List<AiEnrolledClassDto>> LoadEnrolledClassesAsync(long memberId, CancellationToken ct)
    {
        var ids = await sessionRepo.GetClassIdsForMemberAsync(memberId, ct);
        var result = new List<AiEnrolledClassDto>();
        foreach (var id in ids.Distinct().Take(12))
        {
            var c = await classRepo.GetByIdWithDetailsAsync(id, ct);
            if (c is null) continue;
            result.Add(new AiEnrolledClassDto
            {
                ClassId = c.Id,
                ClassName = c.Name,
                Code = c.Code,
                Sport = c.Sport?.Name,
                Level = c.Level,
            });
        }
        return result;
    }

    // ── Lõi sinh kế hoạch (rule-based) ──────────────────────────────────────

    private static readonly string[][] WeekSplits =
    [
        ["MON"],
        ["MON", "THU"],
        ["MON", "WED", "FRI"],
        ["MON", "TUE", "THU", "FRI"],
        ["MON", "TUE", "WED", "THU", "FRI"],
        ["MON", "TUE", "WED", "THU", "FRI", "SAT"],
        ["MON", "TUE", "WED", "THU", "FRI", "SAT", "SUN"],
    ];

    private async Task<(List<AiExerciseDto> Exercises, string Summary, string Rationale)> BuildPlanAsync(
        string goal, string level, string focus, int days, double? avgPerformance, string? notes, CancellationToken ct)
    {
        // Ưu tiên gọi Gemini nếu đã cấu hình; lỗi/không có key ⇒ rơi về engine luật bên dưới.
        if (gemini.IsConfigured)
        {
            try
            {
                var prompt = BuildGeminiPrompt(goal, level, focus, days, avgPerformance, notes);
                var text = await gemini.GenerateTextAsync(prompt, ct);
                var parsed = ParseGeminiPlan(text);
                if (parsed is { Count: > 0 })
                {
                    var levelLabel = LevelLabel(level);
                    var goalLabel = GoalText(goal);
                    return (parsed,
                        $"Kế hoạch {days} buổi/tuần do AI (Gemini) tạo cho mục tiêu {goalLabel} (trình độ {levelLabel}, hướng {FocusLabel(focus)}).",
                        "Kế hoạch được sinh bởi mô hình AI Gemini dựa trên mục tiêu, trình độ, số buổi/tuần và lịch sử tập luyện. " +
                        "HLV nên xem lại và điều chỉnh trước khi áp dụng.");
                }
            }
            catch
            {
                // Bỏ qua, dùng engine luật.
            }
        }

        return BuildPlan(goal, level, focus, days, avgPerformance, notes);
    }

    private static string BuildGeminiPrompt(
        string goal, string level, string focus, int days, double? avgPerformance, string? notes)
    {
        var history = avgPerformance is { } ap ? $"{ap:0.0}/5 (điểm hiệu suất gần đây)" : "chưa có dữ liệu";
        var note = string.IsNullOrWhiteSpace(notes) ? "(không)" : notes!.Trim();
        return
$@"Bạn là huấn luyện viên thể hình chuyên nghiệp. Tạo kế hoạch tập luyện {days} buổi/tuần bằng TIẾNG VIỆT.
Mục tiêu: {goal}
Trình độ: {level}
Trọng tâm: {focus}
Lịch sử tập: {history}
Ghi chú: {note}

CHỈ trả về một MẢNG JSON hợp lệ (không kèm chữ nào khác) theo đúng cấu trúc mỗi phần tử:
{{""dayOfWeek"":""MON"",""startTime"":""18:00"",""exerciseName"":""Tên bài tập"",""sets"":3,""reps"":12,""durationMinutes"":null,""note"":""hướng dẫn ngắn""}}
Quy tắc: dayOfWeek thuộc MON,TUE,WED,THU,FRI,SAT,SUN; rải {days} ngày; bài cardio dùng durationMinutes, bài sức mạnh dùng sets/reps; mỗi buổi 3-5 bài.";
    }

    private static List<AiExerciseDto>? ParseGeminiPlan(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var json = text.Trim();
        // Bỏ khối markdown ```json ... ``` nếu model lỡ bọc.
        var fence = json.IndexOf('[');
        var end = json.LastIndexOf(']');
        if (fence < 0 || end <= fence) return null;
        json = json[fence..(end + 1)];
        try
        {
            return JsonSerializer.Deserialize<List<AiExerciseDto>>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
            });
        }
        catch { return null; }
    }

    private static string GoalText(string goal) => goal switch
    {
        "WEIGHT_LOSS" => "giảm cân / đốt mỡ",
        "MUSCLE_GAIN" => "tăng cơ",
        "STRENGTH" => "tăng sức mạnh",
        "ENDURANCE" => "tăng sức bền",
        "FLEXIBILITY" => "tăng độ dẻo dai",
        _ => "thể lực tổng hợp",
    };

    private static (List<AiExerciseDto> Exercises, string Summary, string Rationale) BuildPlan(
        string goal, string level, string focus, int days, double? avgPerformance, string? notes)
    {
        var dayLabels = WeekSplits[days - 1];

        // Cường độ cơ bản theo trình độ; tăng nếu hiệu suất gần đây tốt, giảm nếu yếu.
        var intensity = level switch
        {
            "ADVANCED" => 1.25,
            "INTERMEDIATE" => 1.1,
            _ => 1.0,
        };
        if (avgPerformance is >= 4.0) intensity += 0.1;     // tập tốt → tăng nhẹ
        else if (avgPerformance is <= 2.0) intensity -= 0.15; // mệt/chưa theo được → giảm

        var pool = ExercisePool(goal, focus);
        var exercises = new List<AiExerciseDto>();
        var startTimes = new[] { "18:00", "18:00", "07:00", "18:00", "18:00", "08:00", "09:00" };

        for (var d = 0; d < dayLabels.Length; d++)
        {
            // Mỗi buổi lấy luân phiên các bài trong pool để tránh trùng lặp nhàm chán.
            var isCardioDay = pool.Count > 0 && (d % 2 == 1 || focus == "CARDIO");
            var block = isCardioDay ? pool.Where(e => e.IsCardio).ToList() : pool.Where(e => !e.IsCardio).ToList();
            if (block.Count == 0) block = pool.ToList();

            foreach (var ex in block.Take(5))
            {
                exercises.Add(new AiExerciseDto
                {
                    DayOfWeek = dayLabels[d],
                    StartTime = TimeOnly.TryParse(startTimes[d % startTimes.Length], out var t) ? t : null,
                    ExerciseName = ex.Name,
                    Sets = ex.IsCardio ? null : Math.Max(2, (int)Math.Round(ex.Sets * intensity)),
                    Reps = ex.IsCardio ? null : ex.Reps,
                    DurationMinutes = ex.IsCardio ? Math.Max(10, (int)Math.Round(ex.Duration * intensity)) : null,
                    Note = ex.Note,
                });
            }
        }

        var goalLabel = goal switch
        {
            "WEIGHT_LOSS" => "giảm cân / đốt mỡ",
            "MUSCLE_GAIN" => "tăng cơ",
            "STRENGTH" => "tăng sức mạnh",
            "ENDURANCE" => "tăng sức bền",
            "FLEXIBILITY" => "tăng độ dẻo dai",
            _ => "thể lực tổng hợp",
        };
        var summary = $"Kế hoạch {days} buổi/tuần cho mục tiêu {goalLabel} (trình độ {LevelLabel(level)}, " +
                      $"hướng {FocusLabel(focus)}).";
        var rationale =
            $"Dựa trên mục tiêu {goalLabel}, trình độ {LevelLabel(level)}" +
            (avgPerformance is { } ap ? $", điểm hiệu suất gần đây trung bình {ap:0.0}/5" : "") +
            ". Mỗi buổi gồm các bài chính + nghỉ giữa hiệp; xen kẽ ngày sức mạnh và ngày cardio để cơ thể hồi phục." +
            (string.IsNullOrWhiteSpace(notes) ? "" : $" Ghi chú của bạn: {notes!.Trim()}.");

        return (exercises, summary, rationale);
    }

    private static string LevelLabel(string level) => level switch
    {
        "INTERMEDIATE" => "trung cấp",
        "ADVANCED" => "nâng cao",
        _ => "mới bắt đầu",
    };

    private static string FocusLabel(string focus) => focus switch
    {
        "STRENGTH" => "sức mạnh",
        "CARDIO" => "cardio",
        "FLEXIBILITY" => "dẻo dai",
        "BALANCE" => "thăng bằng",
        _ => "tổng hợp",
    };

    private readonly record struct Exercise(string Name, int Sets, int Reps, int Duration, bool IsCardio, string? Note);

    private static List<Exercise> ExercisePool(string goal, string focus)
    {
        // Bài "không cardio" (sức mạnh) + bài cardio; kết hợp theo goal + focus.
        var strength = new List<Exercise>
        {
            new("Squat (thân trọng lượng)", 3, 12, 0, false, "Gối hướng theo mũi chân"),
            new("Push-up (chống đẩy)", 3, 10, 0, false, "Hạ ngực gần sàn" ),
            new("Lunge tại chỗ", 3, 10, 0, false, "Mỗi bên 10 bước"),
            new("Plank", 3, 0, 30, false, "Giữ lưng thẳng, thở đều"),
            new("Glute bridge", 3, 15, 0, false, "Siết mông ở đỉnh"),
            new("Dumbbell row", 3, 12, 0, false, "Kéo cùi chỏ sát thân"),
            new("Overhead press", 3, 10, 0, false, "Không ưỡn lưng"),
            new("Dead-bug", 3, 12, 0, false, "Giữ lưng dưới áp sàn"),
        };
        var cardio = new List<Exercise>
        {
            new("Khởi động toàn thân", 0, 0, 8, true, "Xoay khớp, nâng nhịp tim"),
            new("Nhảy dây / tại chỗ", 0, 0, 15, true, "Nhịp độ vừa"),
            new("Đi bộ nhanh / chạy bộ", 0, 0, 20, true, "Vùng nhịp tim 2"),
            new("Burpee", 0, 0, 12, true, "Điều chỉnh theo sức"),
            new("Jumping jack", 0, 0, 10, true, null),
            new("Giãn cơ & hạ nhiệt", 0, 0, 8, true, "Kéo giãn 15–30s mỗi động tác"),
        };

        // Điều chỉnh theo mục tiêu.
        switch (goal)
        {
            case "WEIGHT_LOSS":
                cardio.AddRange([new("HIIT đạp xe/leo dốc", 0, 0, 15, true, "30s nhanh / 30s chậm")]);
                break;
            case "MUSCLE_GAIN":
                strength.AddRange([
                    new("Barbell bench press", 4, 8, 0, false, "Cần người hỗ trợ ở hiệp nặng"),
                    new("Barbell squat", 4, 8, 0, false, "Giữ core chắc"),
                ]);
                break;
            case "FLEXIBILITY":
                cardio.AddRange([new("Yoga flow", 0, 0, 20, true, "Chú ý hơi thở")]);
                break;
        }

        // Điều chỉnh theo focus.
        if (focus == "FLEXIBILITY")
            return cardio.Where(e => e.Name.Contains("Giãn") || e.Name.Contains("Yoga")).Concat(strength.Take(3)).ToList();
        if (focus == "CARDIO")
            return cardio.Concat(strength.Take(2)).ToList();
        if (focus == "STRENGTH")
            return strength.Concat(cardio.Where(e => e.Name.Contains("Khởi động") || e.Name.Contains("Giãn"))).ToList();

        return strength.Concat(cardio).ToList();
    }
}
