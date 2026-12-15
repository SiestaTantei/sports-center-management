namespace SportsCenterManagement.Application.DTOs.Reports.Responses;

public sealed class ClassOccupancyResponse
{
    public long SessionId { get; init; }
    public string ClassCode { get; init; } = default!;
    public string ClassName { get; init; } = default!;
    public string SportName { get; init; } = default!;
    public string CoachName { get; init; } = default!;
    public string RoomName { get; init; } = default!;
    public DateTimeOffset StartTime { get; init; }
    public DateTimeOffset EndTime { get; init; }
    public string SessionStatus { get; init; } = default!;
    public int EnrolledCount { get; init; }
    public int MaxCapacity { get; init; }
    public decimal FillRatePercent { get; init; }
    public int AttendedCount { get; init; }
    public decimal AttendanceRatePercent { get; init; }
}
