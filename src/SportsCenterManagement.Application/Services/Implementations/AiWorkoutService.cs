using System.Text.Json;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Ai;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Domain.Entities;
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
    IClassBookingRepository bookingRepo,
    IWorkoutPlanRepository planRepo,
    IGeminiAiClient gemini) : IAiWorkoutService
{
    private const string Disclaimer =
        "Gợi ý do AI tạo ra chỉ mang tính tham khảo, không thay thế tư vấn của chuyên gia y tế. " +
        "Hội viên có bệnh lý hoặc chấn thương cần hỏi ý kiến bác sĩ trước khi tập.";

    private static readonly JsonSerializerOptions JSON_OPTS = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString,
        Converters = { new FlexibleTimeOnlyConverter() },
    };

    /// <summary>Nhận startTime "HH:mm" hoặc "HH:mm:ss" (Gemini hay trả "HH:mm") để không vỡ parse.</summary>
    private sealed class FlexibleTimeOnlyConverter : System.Text.Json.Serialization.JsonConverter<TimeOnly?>
    {
        public override TimeOnly? Read(ref System.Text.Json.Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == System.Text.Json.JsonTokenType.Null) return null;
            if (reader.TokenType != System.Text.Json.JsonTokenType.String) return null;
            var s = reader.GetString();
            if (string.IsNullOrWhiteSpace(s)) return null;
            s = s.Trim();
            if (s.Length == 5) s += ":00"; // "HH:mm" -> "HH:mm:ss"
            return TimeOnly.TryParse(s, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var v)
                ? v
                : TimeOnly.TryParse(s, out v) ? v : null;
        }

        public override void Write(System.Text.Json.Utf8JsonWriter writer, TimeOnly? value, JsonSerializerOptions options)
        {
            if (value is null) writer.WriteNullValue();
            else writer.WriteStringValue(value.Value.ToString("HH:mm:ss"));
        }
    }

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

    // ── Gợi ý cho CẢ LỚP ────────────────────────────────────────────────────

    public async Task<ServiceResult<AiClassRecommendationResponse>> RecommendForClassAsync(
        long coachId, int classId, AiClassRecommendationRequest request, CancellationToken ct = default)
    {
        var cls = await classRepo.GetByIdWithDetailsAsync(classId, ct);
        if (cls is null)
            return ServiceResult<AiClassRecommendationResponse>.Failure(
                ErrorCodes.ClassNotFound, "Không tìm thấy lớp.");

        var memberIds = await sessionRepo.GetCoachClassMemberIdsAsync(coachId, classId, ct);

        var days = Math.Clamp(request.DaysPerWeek, 1, 7);
        var focus = (request.Focus ?? "MIXED").Trim().ToUpperInvariant();
        var level = cls.Level == "ALL" ? "BEGINNER" : cls.Level;
        var sport = cls.Sport?.Name ?? "tổng hợp";

        var todayStart = VietnamClock.StartOfDay(VietnamClock.Today);
        var rangeEnd = todayStart.AddDays(8);

        // Phân tích từng học viên: số buổi đã đăng ký, đã có kế hoạch riêng chưa, có trùng giờ không.
        var infos = new List<(long MemberId, string FullName, string Goal, string Level, int Reg, int Plans, int Conflict)>();
        foreach (var mid in memberIds)
        {
            var u = await userRepo.GetByIdWithProfileAsync(mid, ct);
            if (u is null) continue;
            var bookings = await bookingRepo.GetMemberBookingsForDateRangeAsync(mid, todayStart, rangeEnd, ct);
            var plans = await planRepo.GetByMemberAsync(mid, ct);
            infos.Add((
                mid,
                u.FullName,
                u.MemberProfile?.FitnessGoal ?? "GENERAL_FITNESS",
                u.MemberProfile?.ExperienceLevel ?? "BEGINNER",
                bookings.Count,
                plans.Count(p => p.Status is "ACTIVE" or "DRAFT"),
                CountOverlaps(bookings)));
        }

        var students = await BuildPerStudentPlansAsync(
            cls.Name, sport, level, focus, days, request.Notes, infos, ct);

        return ServiceResult<AiClassRecommendationResponse>.Success(new AiClassRecommendationResponse
        {
            ClassId = cls.Id,
            ClassName = cls.Name,
            Sport = cls.Sport?.Name,
            Level = level,
            DaysPerWeek = days,
            Summary = students.Count > 0 ? students[0].Rationale : $"Giáo án cả lớp {cls.Name} ({sport}, {level}) — {days} buổi/tuần.",
            Rationale = string.Join(" ", students.Where(s => !string.IsNullOrWhiteSpace(s.Rationale)).Select(s => s.Rationale).Take(5)),
            Disclaimer = Disclaimer,
            Students = students,
            GeneratedAt = DateTimeOffset.UtcNow,
        });
    }

    private static int CountOverlaps(IReadOnlyList<ClassBooking> bookings)
    {
        var arr = bookings.OrderBy(b => b.Session.StartTime).ToList();
        var count = 0;
        for (var i = 1; i < arr.Count; i++)
            if (arr[i].Session.StartTime < arr[i - 1].Session.EndTime) count++;
        return count;
    }

    private async Task<List<AiStudentPlanDto>> BuildPerStudentPlansAsync(
        string className, string sport, string clsLevel, string focus, int days, string? notes,
        List<(long MemberId, string FullName, string Goal, string Level, int Reg, int Plans, int Conflict)> infos, CancellationToken ct)
    {
        var avoidMon = AvoidMonday(notes);

        if (gemini.IsConfigured && infos.Count > 0)
        {
            try
            {
                var prompt = BuildClassPlansPrompt(className, sport, clsLevel, focus, days, notes, infos);
                var text = await gemini.GenerateTextAsync(prompt, ct);
                var parsed = ParseGeminiClassPlans(text);
                if (parsed is { Count: > 0 })
                {
                    var byIdMap = parsed.GroupBy(p => p.MemberId).ToDictionary(g => g.Key, g => g.First());
                    var result = new List<AiStudentPlanDto>();
                    foreach (var info in infos)
                    {
                        if (byIdMap.TryGetValue(info.MemberId, out var sp) && sp.Exercises is { Count: > 0 })
                        {
                            result.Add(new AiStudentPlanDto
                            {
                                MemberId = info.MemberId,
                                FullName = info.FullName,
                                RegisteredSessions = info.Reg,
                                ExistingPlans = info.Plans,
                                ConflictCount = info.Conflict,
                                Rationale = string.IsNullOrWhiteSpace(sp.Rationale)
                                    ? "AI điều chỉnh theo yêu cầu HLV."
                                    : sp.Rationale,
                                Exercises = NormalizeDays(sp.Exercises, avoidMon),
                            });
                        }
                        else
                        {
                            result.Add(FallbackStudent(info, focus, days, notes, avoidMon));
                        }
                    }
                    return result;
                }
            }
            catch { /* rơi về engine luật */ }
        }

        var fallback = new List<AiStudentPlanDto>();
        foreach (var info in infos)
            fallback.Add(FallbackStudent(info, focus, days, notes, avoidMon));
        return fallback;
    }

    private static AiStudentPlanDto FallbackStudent(
        (long MemberId, string FullName, string Goal, string Level, int Reg, int Plans, int Conflict) info,
        string focus, int days, string? notes, bool avoidMonday)
    {
        var studentDays = info.Reg > 0 ? Math.Clamp(info.Reg, 1, 7) : days;
        var (ex, _, _) = BuildPlan(info.Goal ?? "GENERAL_FITNESS", info.Level, focus, studentDays, null, notes);
        return new AiStudentPlanDto
        {
            MemberId = info.MemberId,
            FullName = info.FullName,
            RegisteredSessions = info.Reg,
            ExistingPlans = info.Plans,
            ConflictCount = info.Conflict,
            Rationale = "Kế hoạch mẫu (chưa có điều chỉnh riêng).",
            Exercises = NormalizeDays(ex, avoidMonday),
        };
    }

    private static List<AiExerciseDto> NormalizeDays(IEnumerable<AiExerciseDto> exercises, bool avoidMonday)
    {
        var outList = new List<AiExerciseDto>();
        foreach (var e in exercises)
        {
            var day = string.IsNullOrWhiteSpace(e.DayOfWeek) ? "MON" : e.DayOfWeek.Trim().ToUpperInvariant();
            if (avoidMonday && day == "MON") day = "TUE";
            outList.Add(new AiExerciseDto
            {
                DayOfWeek = day,
                StartTime = e.StartTime,
                ExerciseName = string.IsNullOrWhiteSpace(e.ExerciseName) ? "Tập cơ bản" : e.ExerciseName,
                Sets = e.Sets <= 0 ? null : e.Sets,
                Reps = e.Reps <= 0 ? null : e.Reps,
                DurationMinutes = e.DurationMinutes <= 0 ? null : e.DurationMinutes,
                Note = e.Note,
            });
        }
        return outList;
    }

    private static bool AvoidMonday(string? notes)
    {
        if (string.IsNullOrWhiteSpace(notes)) return false;
        var n = notes.ToLowerInvariant();
        var hasMonday = n.Contains("thứ 2") || n.Contains("thứ hai") || n.Contains("t2");
        var hasAvoid = n.Contains("đừng") || n.Contains("không") || n.Contains("tránh") ||
                       n.Contains("không xếp") || n.Contains("đừng xếp");
        return hasMonday && hasAvoid;
    }

    private static List<AiStudentPlanDto> ParseGeminiClassPlans(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var json = text.Trim();
        var start = json.IndexOf('[');
        var end = json.LastIndexOf(']');
        if (start < 0 || end <= start) return null;
        var slice = json[start..(end + 1)];
        try
        {
            return JsonSerializer.Deserialize<List<AiStudentPlanDto>>(slice, JSON_OPTS);
        }
        catch
        {
            // JSON có thể bị cắt cụt (hết token): cắt tới object hoàn chỉnh cuối cùng rồi đóng mảng.
            try
            {
                var lastBrace = slice.LastIndexOf('}');
                if (lastBrace > start)
                {
                    var repaired = slice[..(lastBrace - start + 1)] + "]";
                    return JsonSerializer.Deserialize<List<AiStudentPlanDto>>(repaired, JSON_OPTS);
                }
            }
            catch { }
            return null;
        }
    }

    private static string BuildClassPlansPrompt(
        string className, string sport, string clsLevel, string focus, int days, string? notes,
        List<(long MemberId, string FullName, string Goal, string Level, int Reg, int Plans, int Conflict)> infos)
    {
        var note = string.IsNullOrWhiteSpace(notes) ? "(không)" : notes!.Trim();
        var memberLines = string.Join("\n", infos.Select(m =>
            $"- ID {m.MemberId}: {m.FullName} ({m.Reg} buổi/tuần, đã có {m.Plans} KH riêng)" +
            (m.Conflict > 0 ? $", {m.Conflict} trùng giờ" : "") +
            (m.Reg > 0 ? $", mục tiêu:{m.Goal}, trình độ:{m.Level}" : "")));
        return
$@"Bạn là huấn luyện viên thể hình chuyên nghiệp. Tạo kế hoạch tập RIÊNG cho TỪNG học viên trong 1 lớp bằng TIẾNG VIỆT.
Lớp: {className} | Môn: {sport} | Trình độ lớp: {clsLevel} | Trọng tâm: {focus} | Số buổi/tuần gợi ý: {days}.
Học viên trong lớp (mỗi dòng 1 học viên, số ngay sau chữ ID là ID thật của họ):
{memberLines}
YÊU CẦU RIÊNG CỦA HLV (áp dụng theo TÊN học viên): {note}

CHỈ trả về một MẢNG JSON hợp lệ (không kèm chữ nào khác) theo đúng cấu trúc mỗi phần tử:
{{""memberId"":123,""rationale"":""tại sao chọn bài này"",""exercises"":[{{""dayOfWeek"":""TUE"",""startTime"":""18:00"",""exerciseName"":""Squat"",""sets"":3,""reps"":12,""durationMinutes"":null,""note"":""...""}}]}}
Quy tắc:
- memberId PHẢI đúng số ID (số ngay sau chữ ID) của từng học viên ở trên. Đừng bịa ID.
- exerciseName: tên bài tập/động tác ngắn gọn bằng tiếng Việt (có thể là tên tư thế yoga, động tác gym...).
- PHẢI tạo 1 phần tử cho TỪNG học viên, áp dụng riêng yêu cầu HLV vào đúng tên (vd: Vy giảm 20% reps, Hưng tập gấp đôi, đừng xếp vào thứ 2 nghĩa là không dùng MON).
- Mỗi học viên có exercises rải theo số buổi tương ứng của mình; cardio/khởi động/thư giãn dùng durationMinutes, bài sức mạnh dùng sets/reps; mỗi buổi 3-5 bài. Mỗi bài chỉ điền MỘT kiểu: hoặc sets+reps, hoặc durationMinutes.
- dayOfWeek thuộc MON,TUE,WED,THU,FRI,SAT,SUN.";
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
Quy tắc: dayOfWeek thuộc MON,TUE,WED,THU,FRI,SAT,SUN; rải {days} ngày; bài cardio/khởi động/thư giãn dùng durationMinutes, bài sức mạnh dùng sets/reps (mỗi bài chỉ điền một kiểu); mỗi buổi 3-5 bài; exerciseName ngắn gọn bằng tiếng Việt.";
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
            return JsonSerializer.Deserialize<List<AiExerciseDto>>(json, JSON_OPTS);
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
