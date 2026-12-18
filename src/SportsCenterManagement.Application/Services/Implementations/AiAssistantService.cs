using System.Text.Json;
using System.Text.RegularExpressions;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Ai;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Application.Services.Implementations;

/// <summary>
/// Flow 6 — Trợ lý AI cho hội viên.
///
/// Phát hiện ý định từ câu hỏi tự nhiên và trả lời dựa trên dữ liệu thực của hội viên
/// (gói tập đang dùng, lượt đặt chỗ sắp tới, lớp còn chỗ). Kèm "card hành động" bấm được
/// (đăng ký lớp / xem lịch / gia hạn). Câu hỏi mở được LLM (Gemini) trả lời dựa trên ngữ cảnh thật.
/// </summary>
public sealed class AiAssistantService(
    ISubscriptionRepository subRepo,
    IClassBookingRepository bookingRepo,
    IClassSessionRepository sessionRepo,
    IAiWorkoutService workoutService,
    IGeminiAiClient gemini) : IAiAssistantService
{
    private sealed record Reply(
        string Intent, string Answer, object? Grounding, bool CanEscalate, List<AiActionDto> Actions);

    public async Task<ServiceResult<AiAssistantResponse>> AskAsync(
        long userId, string roleCode, AiAssistantRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Message))
            return ServiceResult<AiAssistantResponse>.Failure(
                ErrorCodes.ValidationError, "Vui lòng nhập câu hỏi.");

        var message = request.Message.Trim();
        var lower = message.ToLowerInvariant();

        var a = lower switch
        {
            // Khiếu nại / lỗi / hoàn tiền: ưu tiên cao nhất, không để "dịch vụ"/"trung tâm" nuốt mất.
            var _ when IsUrgentSupport(lower)    => EscalateAnswer(),
            var _ when IsMembership(lower)       => await MembershipAnswer(userId, ct),
            var _ when IsAvailableClasses(lower) => await AvailableClassesAnswer(userId, ct),
            // Workout ưu tiên trước Schedule: tránh câu "tăng cường độ ... 3 buổi/tuần" bị hiểu nhầm là lịch tập.
            var _ when IsWorkout(lower)          => await WorkoutAnswerAsync(userId, message, request.History, ct),
            var _ when IsSchedule(lower)         => await ScheduleAnswer(userId, ct),
            var _ when IsCenter(lower)           => CenterAnswer(),
            var _ when IsEscalate(lower)         => EscalateAnswer(),
            _                                    => UnknownAnswer(),
        };

        var finalAnswer = a.Answer;
        var usedGemini = false;
        // WORKOUT đã sinh kế hoạch (có thể qua Gemini 1 lần) — không gọi LLM lần 2 để tránh chậm.
        if (gemini.IsConfigured && a.Intent != "WORKOUT")
        {
            try
            {
                // Cho LLM toàn bộ ngữ cảnh thật + lịch sử hội thoại + gợi ý chính xác để trả lời tự do,
                // hiểu câu nối tiếp ("giảm cường độ", "đổi sang tăng cơ"...) mà không bịa.
                var facts = await BuildContextSummaryAsync(userId, ct);
                var prompt = BuildUniversalPrompt(message, facts, a.Answer, request.History);
                var llm = await gemini.GenerateTextAsync(prompt, ct);
                if (!string.IsNullOrWhiteSpace(llm)) { finalAnswer = llm.Trim(); usedGemini = true; }
            }
            catch { /* giữ câu trả lời theo luật */ }
        }

        return ServiceResult<AiAssistantResponse>.Success(new AiAssistantResponse
        {
            Answer = finalAnswer,
            Intent = a.Intent,
            AnsweredBy = usedGemini ? "GEMINI" : (a.CanEscalate ? "AI_SUGGESTED_SUPPORT" : "AI"),
            CanEscalate = a.CanEscalate,
            GroundingData = a.Grounding,
            Actions = a.Actions,
            GeneratedAt = DateTimeOffset.UtcNow,
        });
    }

    private static string BuildUniversalPrompt(
        string question, string facts, string suggestedAnswer, IReadOnlyList<AiChatTurn>? history)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("Bạn là trợ lý AI của trung tâm thể thao Nexus Sports. Trả lời bằng TIẾNG VIỆT, thân thiện, ngắn gọn.");
        sb.AppendLine("DỮ LIỆU THỰC CỦA HỘI VIÊN (nguồn sự thật — không bịa số liệu khác):");
        sb.AppendLine(facts);
        sb.AppendLine();
        if (history is { Count: > 0 })
        {
            sb.AppendLine("HỘI THOẠI TRƯỚC ĐÓ:");
            foreach (var t in history.TakeLast(10))
                sb.AppendLine($"{(t.Role == "user" ? "Hội viên" : "Trợ lý")}: {t.Content}");
            sb.AppendLine();
        }
        if (!string.IsNullOrWhiteSpace(suggestedAnswer))
        {
            sb.AppendLine("GỢI Ý NỘI DUNG CHÍNH XÁC (tham khảo, được phép dùng/đổi cách diễn đạt nhưng GIỮ NGUYÊN số liệu):");
            sb.AppendLine(suggestedAnswer);
            sb.AppendLine();
        }
        sb.AppendLine($"CÂU HỎI MỚI: {question}");
        sb.AppendLine();
        sb.AppendLine("Quy tắc:");
        sb.AppendLine("- Ưu tiên dùng đúng số liệu trong DỮ LIỆU THỰC; không bịa.");
        sb.AppendLine("- Nếu người dùng muốn ĐIỀU CHỈNH (tăng/giảm cường độ, đổi mục tiêu, tăng/giảm số buổi, đổi giờ/buổi tập...) thì cập nhật lại cho phù hợp, giữ kế hoạch hợp lý và an toàn.");
        sb.AppendLine("- Nếu là câu nối tiếp, dựa vào HỘI THOẠI TRƯỚC ĐÓ để hiểu ý (vd vừa gợi ý kế hoạch rồi nói \"giảm cường độ\" nghĩa là làm nhẹ kế hoạch đó).");
        sb.AppendLine("- Nếu có sẵn KẾ HOẠCH TẬP, giữ cấu trúc theo ngày/buổi và chỉ chỉnh khi được yêu cầu.");
        sb.AppendLine("- Không trả lời ngoài chủ đề thể thao/dịch vụ trung tâm; nếu thiếu thông tin hãy hỏi lại.");
        return sb.ToString();
    }

    // ── Tiện ích tạo action ──────────────────────────────────────────────

    private static AiActionDto Nav(string label, string url, string tone = "secondary") =>
        new() { Label = label, Kind = "NAVIGATE", Url = url, Tone = tone };

    private static AiActionDto Register(string label, long sessionId) =>
        new() { Label = label, Kind = "REGISTER_CLASS", SessionId = sessionId, Tone = "primary" };

    // ── Phát hiện ý định ──────────────────────────────────────────────────

    /// <summary>Khiếu nại / lỗi / hoàn tiền — cần chuyển nhân viên, ưu tiên cao nhất.</summary>
    private static bool IsUrgentSupport(string s) =>
        s.Contains("khiếu nại") || s.Contains("khiếu kiện") || s.Contains("phàn nàn") ||
        s.Contains("hoàn tiền") || s.Contains("hoàn lại tiền") || s.Contains("refund") ||
        s.Contains("lỗi") || s.Contains("sai sót") || s.Contains("trục trặc") ||
        s.Contains("không hài lòng") || s.Contains("đền bù") || s.Contains("bị trừ") ||
        s.Contains("mất tiền") || s.Contains("tố cáo");

    private static bool IsMembership(string s) =>
        s.Contains("gói") || s.Contains("membership") || s.Contains("gia hạn") ||
        s.Contains("hết hạn") || s.Contains("hạn sử dụng") || s.Contains("còn hạn") || s.Contains("hạn dùng") ||
        s.Contains("lượt tập") || s.Contains("remaining") || s.Contains("thành viên") ||
        s.Contains("còn mấy buổi") || s.Contains("còn bao nhiêu buổi") || s.Contains("buổi còn lại") ||
        s.Contains("số buổi còn") || s.Contains("còn lại bao nhiêu") ||
        s.Contains("thanh toán") || s.Contains("hoá đơn") || s.Contains("hóa đơn") || s.Contains("lịch sử thanh toán");

    /// <summary>Hỏi về LỚP/KHÓA có thể đăng ký (còn chỗ) — khác với lịch tập của chính hội viên.</summary>
    private static bool IsAvailableClasses(string s) =>
        s.Contains("đăng ký") || s.Contains("đăng kí") || s.Contains("còn chỗ") ||
        s.Contains("còn trống") || s.Contains("lớp nào") || s.Contains("khóa nào") ||
        s.Contains("khoá nào") || s.Contains("mở lớp") || s.Contains("lớp trống") ||
        s.Contains("các khóa") || s.Contains("các lớp") || s.Contains("khóa học") ||
        s.Contains("khoá học") || s.Contains("lịch lớp") || s.Contains("danh sách lớp") ||
        s.Contains("lớp còn") || s.Contains("có lớp") || s.Contains("lớp mới") ||
        s.Contains("đặt lớp") || s.Contains("đặt chỗ") || s.Contains("book lớp") || s.Contains("gợi ý lớp");

    private static bool IsWorkout(string s) =>
        s.Contains("bài tập") || s.Contains("gợi ý") || s.Contains("đề xuất") ||
        s.Contains("tập luyện") || s.Contains("giảm cân") || s.Contains("tăng cơ") ||
        s.Contains("cardio") || s.Contains("sức bền") || s.Contains("sức mạnh") ||
        s.Contains("dẻo dai") || s.Contains("phục hồi") || s.Contains("cường độ") ||
        s.Contains("tập gì") || s.Contains("nên tập") || s.Contains("giáo án") ||
        s.Contains("workout") || s.Contains("exercise") || s.Contains("thể hình");

    private static bool IsSchedule(string s) =>
        s.Contains("lịch tập") || s.Contains("buổi tập") || s.Contains("lịch của tôi") ||
        s.Contains("tôi có buổi") || s.Contains("tôi học") || s.Contains("đã đặt") ||
        s.Contains("lịch hôm nay") || s.Contains("lịch tuần") || s.Contains("lịch cá nhân") ||
        s.Contains("session") || s.Contains("giờ học") || s.Contains("sắp tới") ||
        s.Contains("lịch") || s.Contains("buổi") || s.Contains("ca học") || s.Contains("ca tập") ||
        s.Contains("hủy lớp") || s.Contains("huỷ lớp") || s.Contains("hủy buổi") || s.Contains("huỷ buổi") ||
        s.Contains("đổi lịch") || s.Contains("dời lịch") || s.Contains("hủy ca") || s.Contains("huỷ ca");

    private static bool IsCenter(string s) =>
        s.Contains("giờ mở") || s.Contains("mở cửa") || s.Contains("địa chỉ") || s.Contains("địa điểm") ||
        s.Contains("phí") || s.Contains("dịch vụ") || s.Contains("liên hệ") || s.Contains("trung tâm") || s.Contains("ở đâu");

    private static bool IsEscalate(string s) =>
        s.Contains("hỗ trợ") || s.Contains("cần giúp") || s.Contains("giúp đỡ") || s.Contains("tư vấn viên");

    // ── Câu trả lời ───────────────────────────────────────────────────────

    private static Reply UnknownAnswer() =>
        new("UNKNOWN",
            "Tôi chưa hiểu rõ câu hỏi. Bạn có thể hỏi tôi về: gói tập/hạn sử dụng, lịch tập sắp tới, " +
            "lớp có thể đăng ký, gợi ý bài tập, hoặc thông tin trung tâm.",
            null, true,
            [Nav("Xem lịch lớp", "/app/schedule"), Nav("Xem gói tập", "/app/plans")]);

    private static Reply EscalateAnswer() =>
        new("ESCALATE",
            "Mình sẽ chuyển yêu cầu này sang nhân viên trung tâm xử lý trực tiếp. " +
            "Bạn có thể để lại nội dung chi tiết ở trang hỗ trợ để nhân viên phản hồi nhanh nhất.",
            null, true,
            [Nav("Liên hệ nhân viên", "/app/notifications", "primary")]);

    private static Reply CenterAnswer() =>
        new("CENTER",
            "Trung tâm Nexus Sports hỗ trợ: đăng ký gói tập, đặt lớp, điểm danh QR, HLV cá nhân và hỗ trợ hội viên. " +
            "Bạn muốn xem gói tập hay lớp đang mở?",
            null, false,
            [Nav("Xem gói tập", "/app/plans", "primary"), Nav("Xem lịch lớp", "/app/schedule")]);

    private async Task<Reply> WorkoutAnswerAsync(
        long memberId, string message, IReadOnlyList<AiChatTurn>? history, CancellationToken ct)
    {
        // Nhu cầu nêu trong câu hỏi hiện tại được ưu tiên; câu nối tiếp kế thừa mục tiêu từ lượt hội viên gần nhất.
        var goal = ResolveWorkoutValue(message, history, ResolveGoalFromText);
        var focus = ResolveWorkoutValue(message, history, ResolveFocusFromText);
        var level = ResolveWorkoutValue(message, history, ResolveLevelFromText);
        var days = ResolveDaysPerWeek(message, history) ?? 3;
        var intensity = ResolveIntensityMultiplier(message, history);

        // Flow 6 dùng cùng bộ sinh kế hoạch cá nhân hóa của Flow 5.
        var rec = await workoutService.RecommendForSelfAsync(
            memberId, new AiWorkoutRecommendationRequest
            {
                Goal = goal,
                Focus = focus,
                Level = level,
                DaysPerWeek = days,
                Notes = message,
                IntensityMultiplier = intensity,
            }, ct);

        if (!rec.IsSuccess || rec.Data is null)
            return new("WORKOUT",
                "Tôi chưa tạo được gợi ý bài tập lúc này. Bạn thử lại sau, hoặc cho tôi biết mục tiêu " +
                "(ví dụ: giảm cân, tăng cơ) để gợi ý phù hợp hơn.",
                null, false, [Nav("Xem lịch lớp", "/app/schedule")]);

        var r = rec.Data;
        string DayLabel(string d) => d switch
        {
            "MON" => "Thứ 2", "TUE" => "Thứ 3", "WED" => "Thứ 4", "THU" => "Thứ 5",
            "FRI" => "Thứ 6", "SAT" => "Thứ 7", "SUN" => "Chủ nhật", _ => d,
        };
        static string Meta(AiExerciseDto e)
        {
            var parts = new List<string>();
            if (e.Sets is > 0) parts.Add($"{e.Sets} hiệp");
            if (e.Reps is > 0) parts.Add($"{e.Reps} lần");
            if (e.DurationMinutes is > 0) parts.Add($"{e.DurationMinutes} phút");
            return parts.Count > 0 ? string.Join(" × ", parts) : "";
        }

        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Đây là gợi ý {r.RecommendedDaysPerWeek} buổi/tuần cho bạn " +
                      $"(mục tiêu: {GoalText(r.Goal)}, trình độ: {LevelText(r.Level)}):");
        foreach (var g in r.Exercises.GroupBy(e => e.DayOfWeek))
        {
            sb.AppendLine().AppendLine($"• {DayLabel(g.Key)}:");
            foreach (var e in g)
            {
                var meta = Meta(e);
                var note = string.IsNullOrWhiteSpace(e.Note) ? "" : $" ({e.Note})";
                sb.AppendLine($"   - {e.ExerciseName}{(meta.Length > 0 ? $" — {meta}" : "")}{note}");
            }
        }
        if (!string.IsNullOrWhiteSpace(r.Rationale))
            sb.AppendLine().AppendLine($"Vì sao phù hợp: {r.Rationale}");
        if (intensity is { } iv && Math.Abs(iv - 1) > 0.01)
            sb.AppendLine().AppendLine(iv > 1
                ? $"Đã tăng cường độ ×{iv:0.##} so với mức thường (số hiệp & thời lượng đã tăng tương ứng). Muốn mạnh hơn hoặc nhẹ lại thì cứ nói nhé."
                : $"Đã giảm cường độ ×{iv:0.##} (nhẹ hơn mức thường). Muốn tăng lại thì cứ nói nhé.");
        sb.AppendLine().Append("Muốn đổi mục tiêu hoặc số buổi/tuần thì cứ nói với tôi nhé.");

        return new("WORKOUT", sb.ToString().TrimEnd(), null, false,
            [Nav("Xem tiến độ tập", "/app/progress", "primary"), Nav("Xem lịch lớp", "/app/schedule")]);
    }

    private static string? ResolveWorkoutValue(
        string currentMessage, IReadOnlyList<AiChatTurn>? history, Func<string, string?> resolver)
    {
        var value = resolver(currentMessage.ToLowerInvariant());
        if (value is not null) return value;
        return history?.Where(turn => turn.Role.Equals("user", StringComparison.OrdinalIgnoreCase))
            .TakeLast(6)
            .Reverse()
            .Select(turn => resolver(turn.Content.ToLowerInvariant()))
            .FirstOrDefault(resolved => resolved is not null);
    }

    private static string? ResolveGoalFromText(string text)
    {
        if (text.Contains("giảm cân") || text.Contains("đốt mỡ") || text.Contains("weight loss")) return "WEIGHT_LOSS";
        if (text.Contains("tăng cơ") || text.Contains("muscle gain")) return "MUSCLE_GAIN";
        if (text.Contains("sức bền") || text.Contains("endurance")) return "ENDURANCE";
        if (text.Contains("dẻo dai") || text.Contains("linh hoạt") || text.Contains("flexibility")) return "FLEXIBILITY";
        if (text.Contains("phục hồi") || text.Contains("rehab")) return "REHAB";
        if (text.Contains("sức mạnh") || text.Contains("strength")) return "STRENGTH";
        if (text.Contains("thể lực chung") || text.Contains("general fitness")) return "GENERAL_FITNESS";
        return null;
    }

    private static string? ResolveFocusFromText(string text)
    {
        if (text.Contains("cardio") || text.Contains("tim mạch")) return "CARDIO";
        if (text.Contains("sức mạnh") || text.Contains("tạ")) return "STRENGTH";
        if (text.Contains("dẻo dai") || text.Contains("giãn cơ") || text.Contains("yoga")) return "FLEXIBILITY";
        if (text.Contains("thăng bằng") || text.Contains("balance")) return "BALANCE";
        return null;
    }

    private static string? ResolveLevelFromText(string text)
    {
        if (text.Contains("mới bắt đầu") || text.Contains("beginner")) return "BEGINNER";
        if (text.Contains("trung cấp") || text.Contains("intermediate")) return "INTERMEDIATE";
        if (text.Contains("nâng cao") || text.Contains("advanced")) return "ADVANCED";
        return null;
    }

    private static int? ResolveDaysPerWeek(string currentMessage, IReadOnlyList<AiChatTurn>? history)
    {
        var messages = new[] { currentMessage }
            .Concat(history?.Where(turn => turn.Role.Equals("user", StringComparison.OrdinalIgnoreCase))
                .TakeLast(6).Reverse().Select(turn => turn.Content) ?? []);
        foreach (var message in messages)
        {
            var match = Regex.Match(message, @"\b([1-7])\s*(?:buổi|ngày)(?:\s*/\s*tuần)?\b", RegexOptions.IgnoreCase);
            if (match.Success && int.TryParse(match.Groups[1].Value, out var days)) return days;
        }
        return null;
    }

    /// <summary>Nhận diện yêu cầu tăng/giảm cường độ ("gấp đôi", "giảm một nửa"...). Ưu tiên câu hiện tại, rồi tới lịch sử.</summary>
    private static double? ResolveIntensityMultiplier(string currentMessage, IReadOnlyList<AiChatTurn>? history)
    {
        IEnumerable<string> texts = new[] { currentMessage }
            .Concat(history?.Where(t => t.Role.Equals("user", StringComparison.OrdinalIgnoreCase))
                .TakeLast(6).Reverse().Select(t => t.Content) ?? []);
        foreach (var raw in texts)
        {
            var t = raw.ToLowerInvariant();
            if (t.Contains("gấp đôi") || t.Contains("gấp 2") || t.Contains("gấp hai")
                || t.Contains("nhân đôi") || t.Contains("x2") || t.Contains("×2") || t.Contains("double")) return 2.0;
            if (t.Contains("gấp ba") || t.Contains("gấp 3") || t.Contains("x3") || t.Contains("×3") || t.Contains("triple")) return 2.0;
            if (t.Contains("gấp rưỡi") || t.Contains("x1.5") || t.Contains("×1.5") || t.Contains("1.5 lần")) return 1.5;
            if (t.Contains("giảm một nửa") || t.Contains("giảm nửa") || t.Contains("một nửa cường độ")
                || t.Contains("giảm 50") || t.Contains("nhẹ bằng một nửa")) return 0.5;
            if (t.Contains("tăng cường độ") || t.Contains("tăng gấp")) return 1.25;
            if (t.Contains("giảm cường độ") || t.Contains("nhẹ lại") || t.Contains("giảm nhẹ")) return 0.75;
        }
        return null;
    }

    private static string GoalText(string goal) => goal switch
    {
        "WEIGHT_LOSS" => "giảm cân",
        "MUSCLE_GAIN" => "tăng cơ",
        "STRENGTH" => "tăng sức mạnh",
        "ENDURANCE" => "tăng sức bền",
        "FLEXIBILITY" => "dẻo dai",
        "REHAB" => "phục hồi vận động",
        _ => "thể lực tổng hợp",
    };

    private static string LevelText(string level) => level switch
    {
        "INTERMEDIATE" => "trung cấp",
        "ADVANCED" => "nâng cao",
        _ => "mới bắt đầu",
    };

    private async Task<Reply> MembershipAnswer(long memberId, CancellationToken ct)
    {
        var today = VietnamClock.Today;
        var subs = (await subRepo.GetByMemberIdAsync(memberId, ct))
            .Where(s => s.Status == SubscriptionStatus.Active && s.EndDate >= today)
            .OrderByDescending(s => s.EndDate)
            .ToList();

        if (subs.Count == 0)
        {
            return new("MEMBERSHIP",
                "Bạn hiện chưa có gói tập đang hoạt động. Bạn có thể chọn gói và thanh toán bằng QR trên trang \"Gói tập\".",
                new { HasActive = false }, false,
                [Nav("Chọn gói tập", "/app/plans", "primary")]);
        }

        var sub = subs[0];
        var plan = sub.Plan;
        var daysLeft = sub.EndDate >= today ? sub.EndDate.DayNumber - today.DayNumber + 1 : 0;

        var data = new
        {
            PlanName = plan?.Name ?? "Gói tập",
            PlanCode = plan?.Code,
            StartDate = sub.StartDate,
            EndDate = sub.EndDate,
            DaysLeft = daysLeft,
            RemainingClasses = sub.RemainingClasses,
            Status = sub.Status,
        };

        var clsLabel = plan?.MaxClasses is null ? "không giới hạn số buổi" : $"{sub.RemainingClasses} lượt còn lại";
        var actions = new List<AiActionDto> { Nav("Gia hạn gói", "/app/plans", "primary") };
        if (daysLeft <= 7) actions.Add(Nav("Lịch sử thanh toán", "/app/payments"));
        else actions.Add(Nav("Xem lịch lớp", "/app/schedule"));

        return new("MEMBERSHIP",
            $"Gói tập hiện tại của bạn là {plan?.Name} (mã {plan?.Code}), hiệu lực từ " +
            $"{sub.StartDate:dd/MM/yyyy} đến {sub.EndDate:dd/MM/yyyy} · còn {daysLeft} ngày · {clsLabel}. " +
            $"Gói đang hoạt động.",
            data, false, actions);
    }

    private async Task<Reply> AvailableClassesAnswer(long memberId, CancellationToken ct)
    {
        var todayStart = VietnamClock.StartOfDay(VietnamClock.Today);
        var rangeEnd = todayStart.AddDays(8);
        var (sessions, _) = await sessionRepo.GetPagedAsync(
            null, null, null, null, todayStart, rangeEnd, SessionStatus.Scheduled, 1, 200, ct);

        var bookedIds = (await bookingRepo.GetMemberBookingsForDateRangeAsync(memberId, todayStart, rangeEnd, ct))
            .Select(b => b.SessionId).ToHashSet();

        var open = sessions
            .Where(s => s.Status == SessionStatus.Scheduled &&
                        s.EnrolledCount < s.MaxCapacity && !bookedIds.Contains(s.Id))
            .OrderBy(s => s.StartTime)
            .ToList();

        var data = new
        {
            Kind = "AVAILABLE",
            Count = open.Count,
            Items = open.Select(s => new
            {
                ClassName = s.Class?.Name,
                StartTime = s.StartTime,
                Room = s.Room?.Name,
                Coach = s.Coach?.FullName,
                SlotsLeft = s.MaxCapacity - s.EnrolledCount,
            }),
        };

        if (open.Count == 0)
            return new("AVAILABLE_CLASSES",
                "Hiện chưa có buổi nào còn chỗ để đăng ký trong 7 ngày tới. Bạn thử xem lại sau hoặc liên hệ lễ tân nhé.",
                data, false, [Nav("Xem lịch lớp", "/app/schedule", "primary")]);

        // Nút "Đăng ký" cho tối đa 5 buổi gần nhất + nút xem lịch.
        var actions = open.Take(5).Select(s =>
        {
            var t = s.StartTime.ToOffset(VietnamClock.Offset);
            return Register($"Đăng ký {t:HH:mm dd/MM} · {s.Class?.Name ?? "Lớp"}", s.Id);
        }).ToList();
        actions.Add(Nav("Xem lịch lớp", "/app/schedule"));

        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Có {open.Count} buổi còn chỗ đăng ký trong 7 ngày tới:");
        foreach (var g in open.GroupBy(s => DateOnly.FromDateTime(s.StartTime.ToOffset(VietnamClock.Offset).DateTime)))
        {
            sb.AppendLine().AppendLine($"• {g.Key:dd/MM} ({DayName(g.Key)}):");
            foreach (var s in g)
            {
                var t = s.StartTime.ToOffset(VietnamClock.Offset);
                sb.AppendLine(
                    $"   - {t:HH:mm} · {s.Class?.Name ?? "Lớp tập"}" +
                    (s.Room is not null ? $", phòng {s.Room.Name}" : "") +
                    (s.Coach is not null ? $", HLV {s.Coach.FullName}" : "") +
                    $" — còn {s.MaxCapacity - s.EnrolledCount} chỗ");
            }
        }
        sb.AppendLine().Append("Bấm \"Đăng ký\" bên dưới để đặt chỗ nhanh.");

        return new("AVAILABLE_CLASSES", sb.ToString().TrimEnd(), data, false, actions);
    }

    private static string DayName(DateOnly d) => d.DayOfWeek switch
    {
        DayOfWeek.Monday => "Thứ 2",
        DayOfWeek.Tuesday => "Thứ 3",
        DayOfWeek.Wednesday => "Thứ 4",
        DayOfWeek.Thursday => "Thứ 5",
        DayOfWeek.Friday => "Thứ 6",
        DayOfWeek.Saturday => "Thứ 7",
        _ => "Chủ nhật",
    };

    private async Task<Reply> ScheduleAnswer(long memberId, CancellationToken ct)
    {
        // Lấy TẤT CẢ buổi từ đầu HÔM NAY đến hết 7 ngày tới (giờ VN) — kể cả buổi đã bắt đầu trong ngày.
        var todayStart = VietnamClock.StartOfDay(VietnamClock.Today);
        var rangeEnd = todayStart.AddDays(8);
        var bookings = await bookingRepo.GetMemberBookingsForDateRangeAsync(memberId, todayStart, rangeEnd, ct);

        var today = VietnamClock.Today;
        DateOnly DayOf(ClassBooking b) =>
            DateOnly.FromDateTime(b.Session.StartTime.ToOffset(VietnamClock.Offset).DateTime);

        var todaySessions = bookings.Where(b => DayOf(b) == today).ToList();
        var upcomingSessions = bookings.Where(b => DayOf(b) > today).ToList();

        string Line(ClassBooking b)
        {
            var s = b.Session;
            var t = s.StartTime.ToOffset(VietnamClock.Offset);
            return $"- {t:HH:mm dd/MM} · {s.Class?.Name ?? "Lớp tập"}" +
                   (s.Room is not null ? $", phòng {s.Room.Name}" : "") +
                   (s.Coach is not null ? $", HLV {s.Coach.FullName}" : "");
        }

        var data = new
        {
            TodayCount = todaySessions.Count,
            UpcomingCount = upcomingSessions.Count,
            Today = todaySessions.Select(b => new
            {
                ClassName = b.Session.Class?.Name,
                StartTime = b.Session.StartTime,
                Room = b.Session.Room?.Name,
                Coach = b.Session.Coach?.FullName,
            }),
            Items = upcomingSessions.Select(b => new
            {
                ClassName = b.Session.Class?.Name,
                StartTime = b.Session.StartTime,
                Room = b.Session.Room?.Name,
                Coach = b.Session.Coach?.FullName,
            }),
        };

        var actions = new List<AiActionDto> { Nav("Xem lịch lớp", "/app/schedule", "primary") };

        if (bookings.Count == 0)
            return new("SCHEDULE",
                "Bạn không có buổi tập nào từ hôm nay đến 7 ngày tới. Hãy đặt chỗ để bắt đầu nhé.",
                data, false, [Nav("Xem lớp có thể đăng ký", "/app/schedule", "primary")]);

        var sb = new System.Text.StringBuilder();
        if (todaySessions.Count > 0)
            sb.AppendLine($"Hôm nay bạn có {todaySessions.Count} buổi:").AppendLine(string.Join("\n", todaySessions.Select(Line)));
        else
            sb.AppendLine("Hôm nay bạn không có buổi tập nào.");

        if (upcomingSessions.Count > 0)
            sb.AppendLine().AppendLine($"Sắp tới ({upcomingSessions.Count} buổi):").AppendLine(string.Join("\n", upcomingSessions.Select(Line)));

        sb.AppendLine().Append("Cần hủy/đổi lịch thì liên hệ lễ tân tại quầy nhé.");

        return new("SCHEDULE", sb.ToString().TrimEnd(), data, false, actions);
    }

    /// <summary>Dựng tóm tắt ngữ cảnh thật để LLM trả lời câu hỏi đa dạng mà không bịa.</summary>
    private async Task<string> BuildContextSummaryAsync(long memberId, CancellationToken ct)
    {
        var sb = new System.Text.StringBuilder();
        var today = VietnamClock.Today;

        var subs = (await subRepo.GetByMemberIdAsync(memberId, ct))
            .Where(s => s.Status == SubscriptionStatus.Active && s.EndDate >= today)
            .OrderByDescending(s => s.EndDate).ToList();
        if (subs.Count > 0)
        {
            var s0 = subs[0];
            var daysLeft = s0.EndDate.DayNumber - today.DayNumber + 1;
            sb.AppendLine($"Gói tập: {s0.Plan?.Name} (mã {s0.Plan?.Code}), {s0.StartDate:dd/MM/yyyy}–{s0.EndDate:dd/MM/yyyy}, " +
                          $"còn {daysLeft} ngày, " +
                          (s0.Plan?.MaxClasses is null ? "không giới hạn buổi" : $"còn {s0.RemainingClasses} lượt"));
        }
        else sb.AppendLine("Gói tập: chưa có gói đang hoạt động.");

        var todayStart = VietnamClock.StartOfDay(today);
        var rangeEnd = todayStart.AddDays(8);
        var myBookings = await bookingRepo.GetMemberBookingsForDateRangeAsync(memberId, todayStart, rangeEnd, ct);
        var bookingsForPrompt = myBookings.Take(10).ToList();
        sb.AppendLine(bookingsForPrompt.Count == 0
            ? "Buổi tập sắp tới của hội viên: không có."
            : "Buổi tập sắp tới của hội viên:\n" + string.Join("\n", bookingsForPrompt.Select(b =>
            {
                var t = b.Session.StartTime.ToOffset(VietnamClock.Offset);
                return $"- {t:HH:mm dd/MM} {b.Session.Class?.Name} ({b.Session.Room?.Name ?? "?"})";
            })));

        var (sessions, _) = await sessionRepo.GetPagedAsync(
            null, null, null, null, todayStart, rangeEnd, SessionStatus.Scheduled, 1, 30, ct);
        var bookedIds = myBookings.Select(b => b.SessionId).ToHashSet();
        var open = sessions
            .Where(s => s.EnrolledCount < s.MaxCapacity && !bookedIds.Contains(s.Id))
            .OrderBy(s => s.StartTime).Take(10).ToList();
        sb.AppendLine(open.Count == 0
            ? "Lớp còn chỗ để đăng ký tuần này: không có."
            : "Lớp còn chỗ để đăng ký tuần này:\n" + string.Join("\n", open.Select(s =>
            {
                var t = s.StartTime.ToOffset(VietnamClock.Offset);
                return $"- {t:HH:mm dd/MM} {s.Class?.Name} ({s.Class?.Sport?.Name}) còn {s.MaxCapacity - s.EnrolledCount} chỗ";
            })));

        sb.Append("Trung tâm Nexus Sports: có gói tập, lớp nhóm, HLV cá nhân, điểm danh QR; đặt/hủy lớp qua trang \"Lịch lớp\" hoặc lễ tân.");
        return sb.ToString();
    }
}
