namespace SportsCenterManagement.Application.DTOs.Classes.Responses;

public sealed class ClassResponse
{
    public int ClassId { get; init; }
    public string Code { get; init; } = default!;
    public string Name { get; init; } = default!;
    public int SportId { get; init; }
    public string SportName { get; init; } = string.Empty;
    public long? DefaultCoachId { get; init; }
    public string? DefaultCoachName { get; init; }
    public int? DefaultRoomId { get; init; }
    public string? DefaultRoomName { get; init; }
    public string Level { get; init; } = default!;
    public int DefaultCapacity { get; init; }
    public int DurationMinutes { get; init; }
    public string? SchedulePattern { get; init; }
    public string? Description { get; init; }
    public string Status { get; init; } = default!;
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
}
