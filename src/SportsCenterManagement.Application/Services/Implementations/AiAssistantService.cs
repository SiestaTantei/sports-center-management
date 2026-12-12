using System.Text.Json;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Ai;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Application.Services.Implementations;

/// <summary>
/// Flow 6 — Trợ lý AI cho hội viên.
///
/// Phát hiện ý định từ câu hỏi tự nhiên và trả lời dựa trên dữ liệu thực của hội viên
/// (gói tập đang dùng, lượt đặt chỗ sắp tới). Nếu không giải quyết được ⇒ đánh dấu
/// CanEscalate để UI gợi ý gửi yêu cầu hỗ trợ cho nhân sự.
/// Có thể nối với LLM thật sau này mà không đổi API.
/// </summary>
public sealed class AiAssistantService(
    ISubscriptionRepository subRepo,
    IClassBookingRepository bookingRepo,
    IGeminiAiClient gemini) : IAiAssistantService
{
    public async Task<ServiceResult<AiAssistantResponse>> AskAsync(
        long userId, string roleCode, AiAssistantRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Message))
            return ServiceResult<AiAssistantResponse>.Failure(
                ErrorCodes.ValidationError, "Vui lòng nhập câu hỏi.");

        var message = request.Message.Trim();
        var lower = message.ToLowerInvariant();

        var (intent, answer, grounding, canEscalate) = lower switch
        {
            var _ when IsMembership(lower) => await MembershipAnswer(userId, ct),
            var _ when IsSchedule(lower)   => await ScheduleAnswer(userId, ct),
            var _ when IsWorkout(lower)    => WorkoutAnswer(),
            var _ when IsCenter(lower)     => CenterAnswer(),
            var _ when IsEscalate(lower)   => EscalateAnswer(),
            _                              => UnknownAnswer(),
        };

        string finalAnswer = answer;
        if (gemini.IsConfigured)
        {
            try
            {
                var groundingJson = grounding is not null ? JsonSerializer.Serialize(grounding) : answer;
                var llm = await gemini.GenerateTextAsync(
                    BuildAssistantPrompt(message, groundingJson), ct);
                if (!string.IsNullOrWhiteSpace(llm)) finalAnswer = llm.Trim();
            }
            catch { /* giữ câu trả lời theo luật */ }
        }

        return ServiceResult<AiAssistantResponse>.Success(new AiAssistantResponse
        {
            Answer = finalAnswer,
            Intent = intent,
            AnsweredBy = gemini.IsConfigured ? "GEMINI" : (canEscalate ? "AI_SUGGESTED_SUPPORT" : "AI"),
            CanEscalate = canEscalate,
            GroundingData = grounding,
            GeneratedAt = DateTimeOffset.UtcNow,
        });
    }

    private static string BuildAssistantPrompt(string userQuestion, string groundingContext) =>
$@"Bạn là trợ lý AI của trung tâm thể thao Nexus Sports. Trả lời câu hỏi của hội viên bằng TIẾNG VIỆT.

Ngữ cảnh hội viên:
{groundingContext}

Câu hỏi: {userQuestion}

Quy tắc:
- Chỉ trả lời dựa trên ngữ cảnh ở trên và kiến thức chung về thể thao.
- Nếu không chắc hoặc yêu cầu hoàn tiền/khiếu nại, hãy gợi ý liên hệ nhân viên trực tiếp.
- Trả lời ngắn gọn, thân thiện, không bịa thông tin.
";

    // ── Phát hiện ý định ──────────────────────────────────────────────────

    private static bool IsMembership(string s) =>
        s.Contains("gói") || s.Contains("membership") || s.Contains("hạn") ||
        s.Contains("lượt tập") || s.Contains("remaining") || s.Contains("thành viên");

    private static bool IsSchedule(string s) =>
        s.Contains("lịch") || s.Contains("buổi") || s.Contains("lớp") ||
        s.Contains("session") || s.Contains("giờ học") || s.Contains("sắp tới");

    private static bool IsWorkout(string s) =>
        s.Contains("bài tập") || s.Contains("gợi ý") || s.Contains("đề xuất") ||
        s.Contains("tập luyện") || s.Contains("giảm cân") || s.Contains("tăng cơ");

    private static bool IsCenter(string s) =>
        s.Contains("giờ mở") || s.Contains("địa chỉ") || s.Contains("phí") ||
        s.Contains("dịch vụ") || s.Contains("liên hệ") || s.Contains("trung tâm");

    private static bool IsEscalate(string s) =>
        s.Contains("khiếu nại") || s.Contains("hoàn tiền") || s.Contains("lỗi") ||
        s.Contains("sai") || s.Contains("bị") || s.Contains("hỗ trợ");

    // ── Câu trả lời ───────────────────────────────────────────────────────

    private static (string Intent, string Answer, object? Grounding, bool CanEscalate) UnknownAnswer() =>
        ("UNKNOWN",
            "Tôi chưa hiểu rõ câu hỏi. Bạn có thể hỏi tôi về: gói tập/hạn sử dụng, lịch tập sắp tới, " +
            "gợi ý bài tập, hoặc thông tin trung tâm. Nếu cần nhân viên trực tiếp, hãy nhấn \"Gửi yêu cầu hỗ trợ\".",
            null, true);

    private static (string Intent, string Answer, object? Grounding, bool CanEscalate) EscalateAnswer() =>
        ("ESCALATE",
            "Tôi sẽ chuyển yêu cầu này của bạn sang nhân viên trung tâm xử lý trực tiếp. " +
            "Vui lòng mô tả thêm chi tiết để nhân viên hỗ trợ nhanh nhất.",
            null, true);

    private static (string Intent, string Answer, object? Grounding, bool CanEscalate) WorkoutAnswer() =>
        ("WORKOUT",
            "Bạn có thể dùng tính năng \"Gợi ý kế hoạch tập\" trên trang của HLV (hoặc yêu cầu HLV " +
            "tùy chỉnh kế hoạch cá nhân cho bạn). Nếu muốn, tôi có thể hướng dẫn bạn đi đến mục đó.",
            null, false);

    private static (string Intent, string Answer, object? Grounding, bool CanEscalate) CenterAnswer() =>
        ("CENTER",
            "Trung tâm Nexus Sports hỗ trợ: đăng ký gói tập, đặt lớp, điểm danh, làm gói cá nhân và hỗ trợ hội viên. " +
            "Bạn cần biết thêm chi tiết dịch vụ nào?",
            null, false);

    private async Task<(string Intent, string Answer, object? Grounding, bool CanEscalate)> MembershipAnswer(
        long memberId, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTimeOffset.UtcNow.Date);
        var subs = (await subRepo.GetByMemberIdAsync(memberId, ct))
            .Where(s => s.Status == "ACTIVE" && s.EndDate >= today)
            .OrderByDescending(s => s.EndDate)
            .ToList();

        if (subs.Count == 0)
        {
            var noActive = new { HasActive = false };
            return ("MEMBERSHIP",
                "Bạn hiện chưa có gói tập đang hoạt động. Bạn có thể chọn gói và thanh toán bằng QR trên trang \"Gói tập\".",
                noActive, false);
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

        var clsLabel = plan?.MaxClasses is null ? "không giới hạn" : $"còn {sub.RemainingClasses} lượt";
        return ("MEMBERSHIP",
            $"Gói tập hiện tại của bạn là <b>{plan?.Name}</b> (mã {plan?.Code}), hiệu lực từ " +
            $"{sub.StartDate:dd/MM/yyyy} đến {sub.EndDate:dd/MM/yyyy} — còn lại {daysLeft} ngày. " +
            $"{clsLabel}. Gói này đang <b>hoạt động</b>.",
            data, false);
    }

    private async Task<(string Intent, string Answer, object? Grounding, bool CanEscalate)> ScheduleAnswer(
        long memberId, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var until = now.AddDays(7);

        var (bookings, _) = await bookingRepo.GetPagedAsync(memberId, null, null, "BOOKED", 1, 5, ct);
        var upcoming = bookings
            .Where(b => b.Session.StartTime >= now && b.Session.StartTime <= until)
            .OrderBy(b => b.Session.StartTime)
            .Take(5)
            .ToList();

        if (upcoming.Count == 0)
        {
            return ("SCHEDULE",
                "Bạn hiện không có lượt đặt chỗ nào trong 7 ngày tới. Hãy chọn lớp và đặt chỗ trên trang \"Lịch lớp\".",
                new { Upcoming = 0 }, false);
        }

        var lines = upcoming.Select(b =>
        {
            var s = b.Session;
            var className = s.Class?.Name ?? "Lớp tập";
            var room = s.Room?.Name ?? "—";
            var coach = s.Coach?.FullName ?? "—";
            return $"- {className}: {s.StartTime:dd/MM/yyyy HH:mm}, phòng {room}, HLV {coach}";
        });

        var data = new
        {
            Upcoming = upcoming.Count,
            Items = upcoming.Select(b => new
            {
                ClassName = b.Session.Class?.Name,
                StartTime = b.Session.StartTime,
                Room = b.Session.Room?.Name,
                Coach = b.Session.Coach?.FullName,
            }),
        };

        return ("SCHEDULE",
            $"Bạn có {upcoming.Count} lượt tập sắp tới trong 7 ngày:\n" + string.Join("\n", lines) +
            "\n\nNếu muốn hủy hoặc thay đổi, hãy liên hệ lễ tân tại quầy.",
            data, false);
    }
}
