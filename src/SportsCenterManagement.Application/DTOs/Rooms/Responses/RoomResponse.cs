namespace SportsCenterManagement.Application.DTOs.Rooms.Responses;

public sealed class RoomResponse
{
    public int RoomId { get; init; }
    public string Code { get; init; } = default!;
    public string Name { get; init; } = default!;
    public int Capacity { get; init; }
    public string? Location { get; init; }
    public string Status { get; init; } = default!;
    public DateTimeOffset CreatedAt { get; init; }
}
