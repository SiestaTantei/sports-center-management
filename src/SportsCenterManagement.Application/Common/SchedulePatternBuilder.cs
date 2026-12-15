namespace SportsCenterManagement.Application.Common;

/// <summary>
/// Suy ra "lịch cố định" của lớp (VD "T2, T4, T6 - 18:00") từ giờ bắt đầu các buổi đã xếp,
/// theo giờ Việt Nam. Nhiều khung giờ ⇒ nối bằng "; " (VD "T2, T4 - 18:00; T7 - 08:00").
/// </summary>
public static class SchedulePatternBuilder
{
    /// <summary>Chỉ xét buổi trong khoảng này trở lại (để lớp vừa hết đợt vẫn còn lịch gợi ý).</summary>
    public static readonly TimeSpan Lookback = TimeSpan.FromDays(90);

    /// <summary>Cửa sổ một đợt lịch: đủ dài để bắt hết các thứ trong tuần, ngắn để không lẫn lịch cũ.</summary>
    private static readonly TimeSpan Window = TimeSpan.FromDays(28);

    // Thứ hai → chủ nhật, theo cách hiển thị của trung tâm.
    private static readonly DayOfWeek[] Order =
    [
        DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
        DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday,
    ];

    private static string Label(DayOfWeek d) => d == DayOfWeek.Sunday ? "CN" : $"T{(int)d + 1}";

    /// <summary>
    /// Ưu tiên các buổi sắp tới (trong 4 tuần kể từ <paramref name="nowUtc"/>);
    /// không còn buổi sắp tới thì lấy 4 tuần cuối cùng đã xếp. Không có buổi nào ⇒ null.
    /// </summary>
    public static string? Describe(IEnumerable<DateTimeOffset> starts, DateTimeOffset nowUtc)
    {
        var all = starts.ToList();
        if (all.Count == 0) return null;

        var upcoming = all.Where(s => s >= nowUtc).ToList();
        List<DateTimeOffset> window;
        if (upcoming.Count > 0)
        {
            var from = upcoming.Min();
            window = upcoming.Where(s => s < from + Window).ToList();
        }
        else
        {
            var last = all.Max();
            window = all.Where(s => s > last - Window).ToList();
        }

        var slots = window
            .Select(s => s.ToOffset(VietnamClock.Offset))
            .Select(l => (Day: l.DayOfWeek, Time: l.ToString("HH:mm")))
            .Distinct()
            .GroupBy(x => x.Time)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g =>
            {
                var days = Order.Where(d => g.Any(x => x.Day == d)).Select(Label);
                return $"{string.Join(", ", days)} - {g.Key}";
            });

        var text = string.Join("; ", slots);
        return text.Length == 0 ? null : text;
    }
}
