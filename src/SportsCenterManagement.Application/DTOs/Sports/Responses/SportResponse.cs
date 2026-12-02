namespace SportsCenterManagement.Application.DTOs.Sports.Responses;

public sealed class SportResponse
{
    public int SportId { get; init; }
    public string Code { get; init; } = default!;
    public string Name { get; init; } = default!;
    public string? Description { get; init; }
    public bool IsActive { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}
