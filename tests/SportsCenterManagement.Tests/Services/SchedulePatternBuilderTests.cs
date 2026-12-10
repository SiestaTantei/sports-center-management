using FluentAssertions;
using SportsCenterManagement.Application.Common;

namespace SportsCenterManagement.Tests.Services;

public sealed class SchedulePatternBuilderTests
{
    // 2026-12-07 là thứ hai. Giờ VN = UTC+7.
    private static DateTimeOffset Vn(int day, int hour, int minute = 0) =>
        new DateTimeOffset(2026, 12, day, hour, minute, 0, TimeSpan.FromHours(7)).ToUniversalTime();

    private static readonly DateTimeOffset Now = Vn(6, 12);

    [Fact]
    public void NoSessions_ReturnsNull() =>
        SchedulePatternBuilder.Describe([], Now).Should().BeNull();

    [Fact]
    public void WeeklySessions_DescribedInVietnamTime()
    {
        // T2, T4, T6 lúc 18:00 trong 2 tuần — 18:00 VN là 11:00 UTC, không được lệch thứ/giờ.
        var starts = new[] { 7, 9, 11, 14, 16, 18 }.Select(d => Vn(d, 18));
        SchedulePatternBuilder.Describe(starts, Now).Should().Be("T2, T4, T6 - 18:00");
    }

    [Fact]
    public void EarlyMorningSession_DoesNotShiftDay()
    {
        // 07:00 VN = 00:00 UTC cùng ngày; 06:00 VN = 23:00 UTC hôm trước.
        var starts = new[] { Vn(8, 6), Vn(10, 6), Vn(12, 6) };
        SchedulePatternBuilder.Describe(starts, Now).Should().Be("T3, T5, T7 - 06:00");
    }

    [Fact]
    public void MultipleTimes_GroupedByTime_SundayLast()
    {
        var starts = new[] { Vn(13, 8), Vn(7, 18), Vn(9, 18), Vn(12, 8) };
        SchedulePatternBuilder.Describe(starts, Now).Should().Be("T7, CN - 08:00; T2, T4 - 18:00");
    }

    [Fact]
    public void PrefersUpcomingSessions_OverPastOnes()
    {
        var starts = new[] { Vn(1, 7), Vn(3, 7), Vn(8, 19), Vn(10, 19) };
        SchedulePatternBuilder.Describe(starts, Now).Should().Be("T3, T5 - 19:00");
    }

    [Fact]
    public void NoUpcoming_UsesLastFourWeeksOfPastSessions()
    {
        var later = Vn(31, 12);
        // Đợt cũ (tháng 10) T2 07:00, đợt gần nhất T4 17:00 — chỉ lấy đợt gần nhất.
        var starts = new[] { Vn(7, 7).AddDays(-56), Vn(16, 17), Vn(23, 17) };
        SchedulePatternBuilder.Describe(starts, later).Should().Be("T4 - 17:00");
    }
}
