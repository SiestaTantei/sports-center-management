namespace SportsCenterManagement.Application.DTOs.Classes.Responses;

public sealed class BulkCreateSessionsResponse
{
    public bool DryRun { get; init; }
    public int Total { get; init; }
    /// <summary>Số buổi hợp lệ (DryRun) hoặc đã tạo thật.</summary>
    public int Ok { get; init; }
    public int Skipped { get; init; }
    public long CoachId { get; init; }
    public string CoachName { get; init; } = string.Empty;
    public int RoomId { get; init; }
    public string RoomName { get; init; } = string.Empty;
    public int MaxCapacity { get; init; }
    public int DurationMinutes { get; init; }
    public IReadOnlyList<BulkSessionItem> Items { get; init; } = [];
}

public sealed class BulkSessionItem
{
    public DateTimeOffset StartTime { get; init; }
    public DateTimeOffset EndTime { get; init; }
    /// <summary>OK (hợp lệ, chưa tạo) | CREATED | ROOM_CONFLICT | COACH_CONFLICT | PAST</summary>
    public string Result { get; init; } = default!;
    public string? Message { get; init; }
    public long? SessionId { get; init; }
}
