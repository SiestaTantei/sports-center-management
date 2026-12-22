using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Application.Services.Implementations;

/// <summary>
/// Khoá / vô hiệu hoá tài khoản HLV khi HLV còn buổi dạy sắp tới:
/// chưa xác nhận ⇒ trả lý do (409) kèm danh sách buổi; đã xác nhận ⇒ cho khoá và bỏ HLV khỏi vai trò
/// HLV mặc định của các lớp (thay đổi đang được EF theo dõi ⇒ lưu cùng SaveChanges của tài khoản).
/// </summary>
public static class CoachScheduleGuard
{
    private static readonly string[] VnWeekdays = ["CN", "T2", "T3", "T4", "T5", "T6", "T7"];

    public static async Task<string?> CheckAsync(
        long coachId, string coachName, bool confirmed,
        IClassSessionRepository sessionRepo, IClassRepository classRepo, CancellationToken ct)
    {
        var upcoming = await sessionRepo.GetUpcomingScheduledByCoachAsync(coachId, DateTimeOffset.UtcNow, ct);
        var defaults = await classRepo.GetByDefaultCoachAsync(coachId, ct);

        if (!confirmed && upcoming.Count > 0)
        {
            var list = string.Join(", ", upcoming.Take(5).Select(s =>
            {
                var local = s.StartTime.ToOffset(VietnamClock.Offset);
                return $"{s.Class?.Name ?? "Buổi #" + s.Id} {VnWeekdays[(int)local.DayOfWeek]} {local:dd/MM HH:mm}";
            })) + (upcoming.Count > 5 ? "…" : "");
            return $"HLV {coachName} còn {upcoming.Count} buổi dạy sắp tới ({list})"
                 + (defaults.Count > 0 ? $" và đang là HLV mặc định của {defaults.Count} lớp" : "")
                 + ". Hãy đổi HLV cho các buổi này ở trang Lớp học & lịch, hoặc xác nhận vẫn khoá tài khoản.";
        }

        var now = DateTimeOffset.UtcNow;
        foreach (var c in defaults)
        {
            c.DefaultCoachId = null;
            c.DefaultCoach   = null;
            c.UpdatedAt      = now;
            classRepo.Update(c);
        }
        return null;
    }
}
