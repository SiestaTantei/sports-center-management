namespace SportsCenterManagement.Application.DTOs.Classes.Responses;

public sealed class ClassSessionResponse
{
    public long SessionId { get; init; }
    public int ClassId { get; init; }
    public string ClassCode { get; init; } = string.Empty;
    public string ClassName { get; init; } = default!;
    public string ClassLevel { get; init; } = string.Empty;
    public int SportId { get; init; }
    public string SportName { get; init; } = default!;
    public long CoachId { get; init; }
    public string CoachName { get; init; } = default!;
    public int RoomId { get; init; }
    public string RoomName { get; init; } = default!;
    public int RoomCapacity { get; init; }
    public DateTimeOffset StartTime { get; init; }
    public DateTimeOffset EndTime { get; init; }
    public int MaxCapacity { get; init; }
    public int EnrolledCount { get; init; }
    public int AvailableSlots => MaxCapacity - EnrolledCount;
    public string Status { get; init; } = default!;
    public string? Notes { get; init; }
}
