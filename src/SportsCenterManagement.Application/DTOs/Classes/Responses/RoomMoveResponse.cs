namespace SportsCenterManagement.Application.DTOs.Classes.Responses;

/// <summary>Chuyển các buổi sắp tới của lớp sang phòng mặc định mới (xem trước hoặc đã áp dụng).</summary>
public sealed class RoomMoveResponse
{
    public bool DryRun { get; init; }
    public int RoomId { get; init; }
    public string RoomName { get; init; } = string.Empty;
    public DateOnly FromDate { get; init; }
    public int Total { get; init; }
    /// <summary>Số buổi chuyển được (DryRun) / đã chuyển.</summary>
    public int Moved { get; init; }
    public int Skipped { get; init; }
    public IReadOnlyList<RoomMoveItem> Items { get; init; } = [];
}

public sealed class RoomMoveItem
{
    public long SessionId { get; init; }
    public DateTimeOffset StartTime { get; init; }
    public DateTimeOffset EndTime { get; init; }
    /// <summary>MOVE | SAME_ROOM | ROOM_CONFLICT | OVER_CAPACITY</summary>
    public string Result { get; init; } = default!;
    public string? Message { get; init; }
    public int EnrolledCount { get; init; }
}
