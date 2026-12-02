namespace SportsCenterManagement.Application.Common;

/// <summary>
/// Giờ nghiệp vụ của trung tâm (UTC+7, Việt Nam không có DST).
/// Dùng khi cần "hôm nay" theo lịch VN — tránh lệch ngày khi server chạy UTC.
/// </summary>
public static class VietnamClock
{
    public static readonly TimeSpan Offset = TimeSpan.FromHours(7);

    public static DateTimeOffset Now => DateTimeOffset.UtcNow.ToOffset(Offset);

    public static DateOnly Today => DateOnly.FromDateTime(Now.DateTime);

    /// <summary>
    /// 00:00 giờ VN của ngày <paramref name="date"/>, trả về dạng UTC
    /// (Npgsql chỉ chấp nhận DateTimeOffset offset 0 khi truyền vào timestamptz).
    /// </summary>
    public static DateTimeOffset StartOfDay(DateOnly date) =>
        new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), Offset).ToUniversalTime();
}
