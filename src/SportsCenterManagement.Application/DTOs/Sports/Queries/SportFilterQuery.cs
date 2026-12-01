namespace SportsCenterManagement.Application.DTOs.Sports.Queries;

public sealed class SportFilterQuery
{
    public bool? IsActive { get; init; }
    public string? Keyword { get; init; }
}
