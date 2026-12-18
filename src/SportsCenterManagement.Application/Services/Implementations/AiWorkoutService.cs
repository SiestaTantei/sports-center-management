using System.Text.Json;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Ai;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Application.Services.Implementations;

/// <summary>
/// Flow 5 — Gợi ý kế hoạch tập luyện.
///
/// Cá nhân hóa kế hoạch từ hồ sơ hội viên, mục tiêu, trình độ, sở thích và kết quả các buổi gần đây.
/// Ưu tiên Gemini khi được cấu hình; nếu không, dùng bộ luật nội bộ. Cả hai nhánh đều chỉ dùng
/// danh sách bài tập được lọc theo các lưu ý an toàn và giới hạn đầu ra của mô hình.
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
        var recentHistory = history.Take(8).ToList();
        var scored = recentHistory.Where(r => r.PerformanceScore.HasValue).ToList();
        var avgPerformance = scored.Count > 0 ? scored.Average(r => r.PerformanceScore!.Value) : (double?)null;

        var age = GetAge(user.DateOfBirth);
        var pool = ApplyMemberPreferencesAndSafety(ExercisePool(goal, focus), profile);
        var intensityFactor = request.IntensityMultiplier is { } mult ? Math.Clamp(mult, 0.5, 2.0) : 1.0;
        var (exercises, summary, rationale) = await BuildPlanAsync(
            goal, level, focus, days, avgPerformance, request.Notes, profile, age, recentHistory, pool, intensityFactor, ct);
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

        var nowUtc = DateTimeOffset.UtcNow;
        var myClasses = await sessionRepo.GetCoachClassesAsync(coachId, nowUtc, ct);
        if (myClasses.All(c => c.ClassId != classId))
            return ServiceResult<AiClassRecommendationResponse>.Failure(
                ErrorCodes.Forbidden, "Bạn không phụ trách lớp này.");

        var todayStart = VietnamClock.StartOfDay(VietnamClock.Today);

        // Lịch thật của lớp quyết định thứ + giờ tập: AI chỉ được xếp bài vào các buổi này.
        var slots = await GetClassSlotsAsync(classId, todayStart, ct);
        if (slots.Count == 0)
            return ServiceResult<AiClassRecommendationResponse>.Failure(
                ErrorCodes.ValidationError,
                "Lớp chưa có buổi học nào sắp tới. Hãy nhờ quản lý xếp lịch trước khi tạo kế hoạch.");

        // Chỉ học viên còn buổi sắp tới mới được tính: người chỉ học các buổi đã qua sẽ không đi các buổi gắn giáo án.
        var activity = await sessionRepo.GetCoachClassMemberActivityAsync(coachId, classId, nowUtc, ct);
        var inClass = activity.Select(a => a.MemberId).ToHashSet();
        var upcomingMemberIds = activity.Where(a => a.NextSessionAt is not null).Select(a => a.MemberId).ToList();
        var requested = (request.MemberIds ?? []).Distinct().ToList();
        if (requested.Any(id => !inClass.Contains(id)))
            return ServiceResult<AiClassRecommendationResponse>.Failure(
                ErrorCodes.Forbidden, "Có học viên không thuộc lớp đã chọn.");
        if (requested.Any(id => !upcomingMemberIds.Contains(id)))
            return ServiceResult<AiClassRecommendationResponse>.Failure(
                ErrorCodes.ValidationError, "Có học viên không còn buổi sắp tới nào trong lớp này (chỉ đặt các buổi đã qua).");
        var memberIds = requested.Count > 0 ? requested : upcomingMemberIds;

        var days = slots.Select(s => s.DayOfWeek).Distinct().Count();
        var focusOverride = string.IsNullOrWhiteSpace(request.Focus) ? null : request.Focus.Trim().ToUpperInvariant();
        var level = cls.Level == "ALL" ? "BEGINNER" : cls.Level;
        var sport = cls.Sport?.Name ?? "tổng hợp";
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

        // Giáo án chung: 1 "học viên đại diện" (ID 0) mang mục tiêu phổ biến nhất của lớp + trình độ lớp.
        var targets = infos;
        if (request.Shared)
        {
            var topGoal = infos.GroupBy(i => i.Goal).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault()
                ?? "GENERAL_FITNESS";
            targets = [(0L, "Cả lớp", topGoal, level, days, 0, 0)];
        }

        var students = await BuildPerStudentPlansAsync(
            cls.Name, sport, level, focusOverride, slots, cls.DurationMinutes, request.Notes,
            targets, request.Shared ? infos : null, ct);

        return ServiceResult<AiClassRecommendationResponse>.Success(new AiClassRecommendationResponse
        {
            ClassId = cls.Id,
            ClassName = cls.Name,
            Sport = cls.Sport?.Name,
            Level = level,
            DaysPerWeek = days,
            DurationMinutes = cls.DurationMinutes,
            ScheduleSlots = slots,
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

    /// <summary>
    /// Các khung buổi cố định của lớp (thứ + giờ VN) lấy từ buổi SCHEDULED trong 4 tuần tới,
    /// mỗi (thứ, giờ) một lần, sắp theo thứ trong tuần.
    /// </summary>
    private async Task<List<AiScheduleSlotDto>> GetClassSlotsAsync(int classId, DateTimeOffset fromUtc, CancellationToken ct)
    {
        var sessions = await sessionRepo.GetUpcomingScheduledByClassAsync(classId, fromUtc, ct);
        var until = fromUtc.AddDays(28);
        return sessions
            .Where(s => s.StartTime < until)
            .Select(s =>
            {
                var local = s.StartTime.ToOffset(VietnamClock.Offset);
                return new AiScheduleSlotDto
                {
                    DayOfWeek = DayCode(local.DayOfWeek),
                    StartTime = TimeOnly.FromTimeSpan(local.TimeOfDay),
                };
            })
            .DistinctBy(s => (s.DayOfWeek, s.StartTime))
            .OrderBy(s => Array.IndexOf(DayOrder, s.DayOfWeek))
            .ThenBy(s => s.StartTime)
            .ToList();
    }

    private static readonly string[] DayOrder = ["MON", "TUE", "WED", "THU", "FRI", "SAT", "SUN"];

    private static string DayCode(DayOfWeek d) => DayOrder[((int)d + 6) % 7];

    /// <summary>
    /// Ép bài tập về đúng các buổi của lớp: thứ nằm ngoài lịch lớp được dồn lần lượt sang các thứ
    /// của lớp chưa dùng (theo thứ tự xuất hiện), giờ tập luôn là giờ bắt đầu buổi học.
    /// </summary>
    private static List<AiExerciseDto> FitToSlots(IEnumerable<AiExerciseDto> exercises, IReadOnlyList<AiScheduleSlotDto> slots)
    {
        var slotDays = slots.Select(s => s.DayOfWeek).Distinct().ToList();
        var timeOf = slots.GroupBy(s => s.DayOfWeek).ToDictionary(g => g.Key, g => g.First().StartTime);
        var dayMap = new Dictionary<string, string>();
        var next = 0;
        var outList = new List<AiExerciseDto>();
        foreach (var e in exercises)
        {
            var raw = string.IsNullOrWhiteSpace(e.DayOfWeek) ? "" : e.DayOfWeek.Trim().ToUpperInvariant();
            if (!dayMap.TryGetValue(raw, out var day))
            {
                if (slotDays.Contains(raw)) day = raw;
                else
                {
                    var unused = slotDays.Where(d => !dayMap.ContainsValue(d)).ToList();
                    day = unused.Count > 0 ? unused[0] : slotDays[next++ % slotDays.Count];
                }
                dayMap[raw] = day;
            }
            outList.Add(new AiExerciseDto
            {
                DayOfWeek = day,
                StartTime = timeOf[day],
                ExerciseName = string.IsNullOrWhiteSpace(e.ExerciseName) ? "Tập cơ bản" : e.ExerciseName.Trim(),
                Sets = e.Sets is > 0 ? e.Sets : null,
                Reps = e.Reps is > 0 ? e.Reps : null,
                DurationMinutes = e.DurationMinutes is > 0 ? e.DurationMinutes : null,
                Note = e.Note,
            });
        }
        return outList;
    }

    /// <summary>Trọng tâm suy ra từ mục tiêu trong hồ sơ (dùng chung quy ước với giao diện).</summary>
    private static string FocusFromGoal(string? goal) => goal switch
    {
        "WEIGHT_LOSS" or "ENDURANCE" => "CARDIO",
        "MUSCLE_GAIN" or "STRENGTH" => "STRENGTH",
        "FLEXIBILITY" or "REHAB" => "FLEXIBILITY",
        _ => "MIXED",
    };

    private async Task<List<AiStudentPlanDto>> BuildPerStudentPlansAsync(
        string className, string sport, string clsLevel, string? focusOverride,
        IReadOnlyList<AiScheduleSlotDto> slots, int durationMinutes, string? notes,
        List<(long MemberId, string FullName, string Goal, string Level, int Reg, int Plans, int Conflict)> infos,
        List<(long MemberId, string FullName, string Goal, string Level, int Reg, int Plans, int Conflict)>? classMembersForShared,
        CancellationToken ct)
    {
        if (gemini.IsConfigured && infos.Count > 0)
        {
            try
            {
                var prompt = BuildClassPlansPrompt(className, sport, clsLevel, focusOverride, slots, durationMinutes, notes, infos, classMembersForShared);
                var text = await gemini.GenerateTextAsync(prompt, ct, jsonOutput: true);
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
                                Exercises = FitToSlots(sp.Exercises, slots),
                            });
                        }
                        else
                        {
                            result.Add(FallbackStudent(info, focusOverride ?? FocusFromGoal(info.Goal), slots, notes));
                        }
                    }
                    return result;
                }
            }
            catch { /* rơi về engine luật */ }
        }

        var fallback = new List<AiStudentPlanDto>();
        foreach (var info in infos)
            fallback.Add(FallbackStudent(info, focusOverride ?? FocusFromGoal(info.Goal), slots, notes));
        return fallback;
    }

    private static AiStudentPlanDto FallbackStudent(
        (long MemberId, string FullName, string Goal, string Level, int Reg, int Plans, int Conflict) info,
        string focus, IReadOnlyList<AiScheduleSlotDto> slots, string? notes)
    {
        var studentDays = Math.Clamp(slots.Select(s => s.DayOfWeek).Distinct().Count(), 1, 7);
        var goal = info.Goal ?? "GENERAL_FITNESS";
        var (ex, _, _) = BuildPlan(goal, info.Level, focus, studentDays, null, notes,
            [], null, null, ExercisePool(goal, focus));
        return new AiStudentPlanDto
        {
            MemberId = info.MemberId,
            FullName = info.FullName,
            RegisteredSessions = info.Reg,
            ExistingPlans = info.Plans,
            ConflictCount = info.Conflict,
            Rationale = "Kế hoạch mẫu (chưa có điều chỉnh riêng).",
            Exercises = FitToSlots(ex, slots),
        };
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
        string className, string sport, string clsLevel, string? focusOverride,
        IReadOnlyList<AiScheduleSlotDto> slots, int durationMinutes, string? notes,
        List<(long MemberId, string FullName, string Goal, string Level, int Reg, int Plans, int Conflict)> infos,
        List<(long MemberId, string FullName, string Goal, string Level, int Reg, int Plans, int Conflict)>? classMembersForShared)
    {
        var note = string.IsNullOrWhiteSpace(notes) ? "(không)" : notes!.Trim();
        var slotText = string.Join(", ", slots.Select(s => $"{s.DayOfWeek} {s.StartTime:HH\\:mm}"));
        var dayCodes = string.Join(",", slots.Select(s => s.DayOfWeek).Distinct());
        string Line((long MemberId, string FullName, string Goal, string Level, int Reg, int Plans, int Conflict) m) =>
            $"- ID {m.MemberId}: {m.FullName} | mục tiêu: {m.Goal} | trình độ: {m.Level} | trọng tâm: {focusOverride ?? FocusFromGoal(m.Goal)}" +
            (m.MemberId != 0 ? $" | đã đặt {m.Reg} buổi trong tuần tới" : "");
        var memberLines = string.Join("\n", infos.Select(Line));

        var header = classMembersForShared is null
            ? $@"Tạo kế hoạch tập RIÊNG cho TỪNG học viên trong 1 lớp bằng TIẾNG VIỆT.
Học viên cần lên kế hoạch (mỗi dòng 1 học viên, số ngay sau chữ ID là ID thật của họ):
{memberLines}"
            : $@"Tạo MỘT giáo án CHUNG cho cả lớp bằng TIẾNG VIỆT, an toàn và phù hợp với mọi học viên trong lớp.
Đối tượng (trả về đúng 1 phần tử với memberId 0):
{memberLines}
Học viên hiện có trong lớp (chỉ để tham khảo, KHÔNG tạo phần tử riêng cho họ):
{(classMembersForShared.Count == 0 ? "(chưa có)" : string.Join("\n", classMembersForShared.Select(m => $"- {m.FullName}: mục tiêu {m.Goal}, trình độ {m.Level}")))}";

        return
$@"Bạn là huấn luyện viên thể hình chuyên nghiệp. {header}
Lớp: {className} | Bộ môn: {sport} | Trình độ lớp: {clsLevel}.
Trọng tâm của mỗi người ghi ở dòng của họ, nhưng bài tập LUÔN phải thuộc bộ môn {sport} (VD lớp Yoga chỉ dùng tư thế/bài thở/giãn cơ của Yoga).
LỊCH CỐ ĐỊNH CỦA LỚP (chỉ tập vào các buổi này): {slotText}. Mỗi buổi dài {durationMinutes} phút.
YÊU CẦU CỦA HLV (ưu tiên cao nhất; nếu nêu tên học viên thì áp dụng riêng cho người đó): {note}

CHỈ trả về một MẢNG JSON hợp lệ (không kèm chữ nào khác) theo đúng cấu trúc mỗi phần tử:
{{""memberId"":123,""rationale"":""tại sao chọn bài này"",""exercises"":[{{""dayOfWeek"":""TUE"",""startTime"":""18:00"",""exerciseName"":""Squat"",""sets"":3,""reps"":12,""durationMinutes"":null,""note"":""...""}}]}}
Quy tắc:
- memberId PHẢI đúng số ID (số ngay sau chữ ID) của từng học viên ở trên. Đừng bịa ID.
- exerciseName: tên bài tập/động tác ngắn gọn bằng tiếng Việt (có thể là tên tư thế yoga, động tác gym...).
- PHẢI tạo đúng 1 phần tử cho mỗi ID trong danh sách đối tượng, áp dụng riêng yêu cầu HLV vào đúng tên (vd: Vy giảm 20% reps).
- dayOfWeek CHỈ được là một trong: {dayCodes}. Tạo bài cho MỌI thứ đó (mỗi thứ là 1 buổi của lớp). startTime = giờ bắt đầu buổi của thứ đó.
- Mỗi buổi 3-6 bài, tổng thời lượng các bài không vượt {durationMinutes} phút. Cardio/khởi động/thư giãn dùng durationMinutes, bài sức mạnh dùng sets/reps. Mỗi bài chỉ điền MỘT kiểu: hoặc sets+reps, hoặc durationMinutes.";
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
        string goal, string level, string focus, int days, double? avgPerformance, string? notes,
        MemberProfile? profile, int? age, IReadOnlyList<SessionResult> recentHistory,
        IReadOnlyList<Exercise> exercisePool, double intensityFactor, CancellationToken ct)
    {
        // Ưu tiên gọi Gemini nếu đã cấu hình; lỗi/không có key ⇒ rơi về engine luật bên dưới.
        if (gemini.IsConfigured)
        {
            try
            {
                var prompt = BuildGeminiPrompt(
                    goal, level, focus, days, avgPerformance, notes, profile, age, recentHistory, exercisePool, intensityFactor);
                var text = await gemini.GenerateTextAsync(prompt, ct, jsonOutput: true);
                var parsed = ParseGeminiPlan(text);
                var validated = parsed is null ? [] : ValidateGeminiPlan(parsed, exercisePool, days, goal);
                if (validated.Count > 0)
                {
                    var levelLabel = LevelLabel(level);
                    var goalLabel = GoalText(goal);
                    var intensityNote = intensityFactor > 1.01 ? $" Cường độ tăng ×{intensityFactor:0.##}." : intensityFactor < 0.99 ? $" Cường độ giảm ×{intensityFactor:0.##}." : "";
                    return (validated,
                        $"Kế hoạch {days} buổi/tuần do AI (Gemini) tạo cho mục tiêu {goalLabel} (trình độ {levelLabel}, hướng {FocusLabel(focus)}).{intensityNote}",
                        BuildRationale(goal, level, avgPerformance, recentHistory, profile, age, notes, true) +
                        "HLV nên xem lại và điều chỉnh trước khi áp dụng.");
                }
            }
            catch
            {
                // Bỏ qua, dùng engine luật.
            }
        }

        return BuildPlan(goal, level, focus, days, avgPerformance, notes, recentHistory, profile, age, exercisePool, intensityFactor);
    }

    private static string BuildGeminiPrompt(
        string goal, string level, string focus, int days, double? avgPerformance, string? notes,
        MemberProfile? profile, int? age, IReadOnlyList<SessionResult> recentHistory, IReadOnlyList<Exercise> pool,
        double intensityFactor = 1.0)
    {
        var history = avgPerformance is { } ap ? $"{ap:0.0}/5 (điểm hiệu suất gần đây)" : "chưa có dữ liệu";
        var note = string.IsNullOrWhiteSpace(notes) ? "(không)" : notes!.Trim();
        var measurements = profile is null ? "chưa có" :
            $"chiều cao {profile.HeightCm?.ToString("0.#") ?? "chưa có"} cm, cân nặng {profile.WeightKg?.ToString("0.#") ?? "chưa có"} kg";
        var performanceTrail = recentHistory.Count == 0 ? "chưa có" : string.Join(", ", recentHistory.Select(x =>
            $"{x.AttendanceStatus}: {(x.PerformanceScore is { } score ? $"{score}/5" : "chưa chấm")}"));
        var allowedExercises = string.Join("\n", pool.Select(x =>
            $"- {x.Name}: {(x.IsCardio ? $"cardio, khoảng {x.Duration} phút" : $"{x.Sets} hiệp x {x.Reps} lần")}; {x.Note ?? "không có lưu ý"}"));
        var goalSpecific = GoalSpecificExercises(goal);
        var preferences = GetPreferenceTerms(profile?.AiPreferences, "preferredExercises", "preferredActivities");
        return
$@"Bạn là huấn luyện viên thể hình chuyên nghiệp. Tạo kế hoạch tập luyện {days} buổi/tuần bằng TIẾNG VIỆT.
Mục tiêu: {goal}
Trình độ: {level}
Trọng tâm: {focus}
Đặc điểm hội viên: {measurements}; nhóm tuổi {(age is null ? "chưa có" : age < 18 ? "dưới 18" : age < 40 ? "18-39" : age < 60 ? "40-59" : "từ 60")}.
Lịch sử 8 buổi gần nhất (mới trước): {performanceTrail}; điểm hiệu suất trung bình: {history}.
Sở thích bài tập: {(preferences.Count == 0 ? "chưa ghi nhận" : string.Join(", ", preferences))}
Ghi chú: {note}
Cường độ yêu cầu: nhân hệ số ×{intensityFactor:0.##} cho sets/reps (bài sức mạnh) và durationMinutes (bài cardio) so với mức thông thường; vẫn giữ trong giới hạn an toàn.

Chỉ chọn tên bài tập trong danh sách được phép dưới đây. Không tự tạo bài khác.
Với mục tiêu này, bắt buộc chọn ít nhất một bài đặc trưng: {(goalSpecific.Length == 0 ? "không có" : string.Join(", ", goalSpecific))}.
{allowedExercises}
Không chẩn đoán y khoa. Dùng chiều cao/cân nặng làm ngữ cảnh nhẹ, không kết luận sức khỏe hay tăng cường độ chỉ từ cân nặng.
CHỈ trả về một MẢNG JSON hợp lệ (không kèm chữ nào khác) theo đúng cấu trúc mỗi phần tử:
{{""dayOfWeek"":""MON"",""startTime"":""18:00"",""exerciseName"":""Tên bài tập"",""sets"":3,""reps"":12,""durationMinutes"":null,""note"":""hướng dẫn ngắn""}}
Quy tắc: dayOfWeek thuộc MON,TUE,WED,THU,FRI,SAT,SUN; rải {days} ngày; bài cardio/khởi động/thư giãn dùng durationMinutes, bài sức mạnh dùng sets/reps (mỗi bài chỉ điền một kiểu); mỗi buổi 3-5 bài; exerciseName ngắn gọn bằng tiếng Việt.";
    }

    private static List<AiExerciseDto> ValidateGeminiPlan(
        IReadOnlyList<AiExerciseDto> generated, IReadOnlyList<Exercise> pool, int days, string goal)
    {
        var allowedDays = WeekSplits[days - 1].ToHashSet(StringComparer.OrdinalIgnoreCase);
        var allowedExercises = pool.ToDictionary(x => x.Name, StringComparer.OrdinalIgnoreCase);
        var result = new List<AiExerciseDto>();
        foreach (var item in generated)
        {
            if (item is null || string.IsNullOrWhiteSpace(item.ExerciseName)
                || !allowedDays.Contains(item.DayOfWeek)
                || !allowedExercises.TryGetValue(item.ExerciseName.Trim(), out var exercise)) continue;
            if (result.Count(x => x.DayOfWeek == item.DayOfWeek
                    && x.ExerciseName.Equals(exercise.Name, StringComparison.OrdinalIgnoreCase)) > 0
                || result.Count(x => x.DayOfWeek == item.DayOfWeek) >= 5) continue;
            result.Add(new AiExerciseDto
            {
                DayOfWeek = item.DayOfWeek,
                StartTime = item.StartTime,
                ExerciseName = exercise.Name,
                Sets = exercise.IsCardio ? null : Math.Clamp(item.Sets ?? exercise.Sets, 1, 6),
                Reps = exercise.IsCardio ? null : Math.Clamp(item.Reps ?? exercise.Reps, 1, 50),
                DurationMinutes = exercise.IsCardio ? Math.Clamp(item.DurationMinutes ?? exercise.Duration, 5, 60) : null,
                Note = string.IsNullOrWhiteSpace(item.Note) ? exercise.Note : item.Note.Trim()[..Math.Min(item.Note.Trim().Length, 180)],
            });
        }
        var goalSpecific = GoalSpecificExercises(goal);
        return goalSpecific.Length == 0 || result.Any(x =>
            goalSpecific.Contains(x.ExerciseName, StringComparer.OrdinalIgnoreCase)) ? result : [];
    }

    private static string[] GoalSpecificExercises(string goal) => goal switch
    {
        "WEIGHT_LOSS" => ["Đạp xe tại chỗ", "HIIT đạp xe/leo dốc"],
        "MUSCLE_GAIN" or "STRENGTH" => ["Barbell bench press", "Barbell squat", "Romanian deadlift"],
        "ENDURANCE" => ["Đạp xe tại chỗ", "Đi bộ nhanh / chạy bộ", "Nhảy dây / tại chỗ"],
        "FLEXIBILITY" => ["Yoga flow", "Giãn cơ chủ động"],
        "REHAB" => ["Bird-dog", "Đạp xe tại chỗ", "Giãn cơ chủ động"],
        _ => [],
    };

    private static List<Exercise> ApplyMemberPreferencesAndSafety(IReadOnlyList<Exercise> pool, MemberProfile? profile)
    {
        var notes = profile?.MedicalNotes?.ToLowerInvariant() ?? "";
        var knee = ContainsAny(notes, "gối", "khớp gối", "knee");
        var back = ContainsAny(notes, "lưng", "cột sống", "back");
        var shoulder = ContainsAny(notes, "vai", "shoulder");
        var wrist = ContainsAny(notes, "cổ tay", "wrist");
        var cardio = ContainsAny(notes, "tim mạch", "huyết áp", "hen", "asthma", "cardiac");
        var avoid = GetPreferenceTerms(profile?.AiPreferences, "avoidExercises", "excludedExercises");
        var preferred = GetPreferenceTerms(profile?.AiPreferences, "preferredExercises", "preferredActivities");
        var filtered = pool.Where(x =>
            !(knee && (x.TargetAreas.Contains("KNEE", StringComparison.Ordinal) || x.HighImpact))
            && !(back && x.TargetAreas.Contains("BACK", StringComparison.Ordinal))
            && !(shoulder && x.TargetAreas.Contains("SHOULDER", StringComparison.Ordinal))
            && !(wrist && x.TargetAreas.Contains("WRIST", StringComparison.Ordinal))
            && !(cardio && x.HighImpact)
            && !avoid.Any(term => x.Name.Contains(term, StringComparison.OrdinalIgnoreCase))).ToList();
        if (filtered.Count == 0)
            filtered = pool.Where(x => x.Name.Contains("Khởi động", StringComparison.OrdinalIgnoreCase)
                || x.Name.Contains("Giãn cơ", StringComparison.OrdinalIgnoreCase)).ToList();
        return filtered.OrderByDescending(x => preferred.Any(term => x.Name.Contains(term, StringComparison.OrdinalIgnoreCase))).ToList();
    }

    private static List<string> GetPreferenceTerms(string? json, params string[] keys)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object) return [];
            var terms = new List<string>();
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (!keys.Contains(property.Name, StringComparer.OrdinalIgnoreCase)) continue;
                if (property.Value.ValueKind == JsonValueKind.String && property.Value.GetString() is { } value)
                    terms.Add(value.Trim());
                else if (property.Value.ValueKind == JsonValueKind.Array)
                    terms.AddRange(property.Value.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String)
                        .Select(x => x.GetString()?.Trim()).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!));
            }
            return terms.Where(x => x.Length is > 0 and <= 80).Distinct(StringComparer.OrdinalIgnoreCase).Take(12).ToList();
        }
        catch (JsonException) { return []; }
    }

    private static bool ContainsAny(string value, params string[] terms) =>
        terms.Any(term => value.Contains(term, StringComparison.OrdinalIgnoreCase));

    private static int? GetAge(DateOnly? dateOfBirth)
    {
        if (dateOfBirth is null) return null;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var age = today.Year - dateOfBirth.Value.Year;
        if (dateOfBirth.Value > today.AddYears(-age)) age--;
        return age is >= 0 and <= 120 ? age : null;
    }

    private static string BuildRationale(string goal, string level, double? avg, IReadOnlyList<SessionResult> history,
        MemberProfile? profile, int? age, string? notes, bool usedGemini)
    {
        var text = $"Dựa trên mục tiêu {GoalText(goal)}, trình độ {LevelLabel(level)}";
        if (profile?.HeightCm is not null || profile?.WeightKg is not null)
            text += $"; tham khảo chiều cao {profile.HeightCm?.ToString("0.#") ?? "chưa cập nhật"} cm và cân nặng {profile.WeightKg?.ToString("0.#") ?? "chưa cập nhật"} kg";
        if (age is not null) text += $"; nhóm tuổi {(age < 18 ? "dưới 18" : age < 40 ? "18-39" : age < 60 ? "40-59" : "từ 60")}";
        if (avg is { } score) text += $"; điểm hiệu suất trung bình {score:0.0}/5 trong {history.Count} buổi gần nhất";
        var preferences = GetPreferenceTerms(profile?.AiPreferences, "preferredExercises", "preferredActivities");
        if (preferences.Count > 0) text += $"; ưu tiên bài tập {string.Join(", ", preferences)}";
        if (!string.IsNullOrWhiteSpace(profile?.MedicalNotes)) text += "; đã áp dụng lọc thận trọng theo ghi chú sức khỏe (không gửi ghi chú sang Gemini)";
        if (!string.IsNullOrWhiteSpace(notes)) text += $". Ghi chú bổ sung: {notes.Trim()}";
        text += usedGemini ? ". AI chỉ chọn từ danh sách bài tập đã lọc." : ". Dùng danh sách bài tập nội bộ đã lọc.";
        return text + " ";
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
        "REHAB" => "phục hồi vận động",
        _ => "thể lực tổng hợp",
    };

    private static (List<AiExerciseDto> Exercises, string Summary, string Rationale) BuildPlan(
        string goal, string level, string focus, int days, double? avgPerformance, string? notes,
        IReadOnlyList<SessionResult> recentHistory, MemberProfile? profile, int? age, IReadOnlyList<Exercise> pool,
        double intensityFactor = 1.0)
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
        if (age is < 18 or >= 60) intensity = Math.Min(intensity, 1.0);
        // Áp dụng hệ số do người dùng yêu cầu (vd "gấp đôi cường độ" = 2.0) — ưu tiên ý người dùng.
        intensity = Math.Clamp(intensity * intensityFactor, 0.5, 3.5);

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
        var rationale = BuildRationale(goal, level, avgPerformance, recentHistory, profile, age, notes, false) +
                        "Mỗi buổi gồm bài chính, nghỉ giữa hiệp; xen kẽ sức mạnh và cardio để có thời gian hồi phục.";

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

    private readonly record struct Exercise(string Name, int Sets, int Reps, int Duration, bool IsCardio, string? Note,
        string TargetAreas = "", bool HighImpact = false);

    private static List<Exercise> ExercisePool(string goal, string focus)
    {
        var squat = new Exercise("Squat (thân trọng lượng)", 3, 12, 0, false, "Gối hướng theo mũi chân", "KNEE");
        var pushUp = new Exercise("Push-up (chống đẩy)", 3, 10, 0, false, "Hạ ngực gần sàn", "WRIST,SHOULDER");
        var lunge = new Exercise("Lunge tại chỗ", 3, 10, 0, false, "Mỗi bên 10 bước", "KNEE");
        var plank = new Exercise("Plank", 3, 0, 30, false, "Giữ lưng thẳng, thở đều", "WRIST,BACK");
        var bridge = new Exercise("Glute bridge", 3, 15, 0, false, "Siết mông ở đỉnh");
        var row = new Exercise("Dumbbell row", 3, 12, 0, false, "Kéo cùi chỏ sát thân", "BACK");
        var press = new Exercise("Overhead press", 3, 10, 0, false, "Không ưỡn lưng", "SHOULDER,BACK");
        var deadBug = new Exercise("Dead-bug", 3, 12, 0, false, "Giữ lưng dưới áp sàn", "BACK");
        var warmup = new Exercise("Khởi động toàn thân", 0, 0, 8, true, "Xoay khớp, nâng nhịp tim");
        var bike = new Exercise("Đạp xe tại chỗ", 0, 0, 20, true, "Nhịp độ vừa; điều chỉnh kháng lực thoải mái");
        var walk = new Exercise("Đi bộ nhanh / chạy bộ", 0, 0, 20, true, "Giữ nhịp thở đều", "", true);
        var rope = new Exercise("Nhảy dây / tại chỗ", 0, 0, 15, true, "Nhịp độ vừa", "", true);
        var hiit = new Exercise("HIIT đạp xe/leo dốc", 0, 0, 15, true, "30s nhanh / 30s chậm", "", true);
        var burpee = new Exercise("Burpee", 0, 0, 12, true, "Điều chỉnh theo sức", "", true);
        var jumpingJack = new Exercise("Jumping jack", 0, 0, 10, true, null, "", true);
        var cooldown = new Exercise("Giãn cơ & hạ nhiệt", 0, 0, 8, true, "Kéo giãn 15–30s mỗi động tác");
        var yoga = new Exercise("Yoga flow", 0, 0, 20, true, "Chú ý hơi thở và biên độ thoải mái");
        var mobility = new Exercise("Giãn cơ chủ động", 0, 0, 12, true, "Di chuyển chậm trong biên độ không đau");
        var birdDog = new Exercise("Bird-dog", 3, 10, 0, false, "Giữ thân người ổn định, đổi bên", "BACK");
        var bench = new Exercise("Barbell bench press", 4, 8, 0, false, "Cần người hỗ trợ ở hiệp nặng", "SHOULDER");
        var barbellSquat = new Exercise("Barbell squat", 4, 8, 0, false, "Giữ core chắc", "KNEE");
        var deadlift = new Exercise("Romanian deadlift", 3, 10, 0, false, "Giữ lưng trung lập", "BACK");

        var strength = new List<Exercise> { squat, pushUp, lunge, plank, bridge, row, press, deadBug };
        var cardio = new List<Exercise> { warmup, rope, walk, burpee, jumpingJack, cooldown };

        // Mỗi mục tiêu có nhóm bài riêng đứng đầu pool để không bị các bài phổ thông che mất.
        switch (goal)
        {
            case "WEIGHT_LOSS":
                strength = [squat, row, bridge, deadBug, plank];
                cardio = [warmup, bike, hiit, walk, cooldown];
                break;
            case "MUSCLE_GAIN":
            case "STRENGTH":
                strength = [bench, barbellSquat, deadlift, row, press, bridge];
                cardio = [warmup, bike, cooldown];
                break;
            case "ENDURANCE":
                strength = [bridge, row, deadBug, squat];
                cardio = [warmup, bike, walk, rope, cooldown];
                break;
            case "FLEXIBILITY":
                strength = [birdDog, bridge, deadBug];
                cardio = [warmup, yoga, mobility, cooldown];
                break;
            case "REHAB":
                strength = [birdDog, bridge, deadBug];
                cardio = [warmup, bike, mobility, cooldown];
                break;
        }

        // Điều chỉnh theo focus.
        if (focus == "BALANCE")
            return [birdDog, deadBug, bridge, warmup, mobility, cooldown];
        if (focus == "FLEXIBILITY")
            return cardio.Where(e => e.Name.Contains("Giãn") || e.Name.Contains("Yoga")).Concat(strength.Take(3)).ToList();
        if (focus == "CARDIO")
            return cardio.Concat(strength.Take(2)).ToList();
        if (focus == "STRENGTH")
            return strength.Concat(cardio.Where(e => e.Name.Contains("Khởi động") || e.Name.Contains("Giãn"))).ToList();

        return strength.Concat(cardio).ToList();
    }
}
