using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Classes.Queries;

public sealed class ClassFilterQuery
{
    public int? SportId { get; init; }
    public long? CoachId { get; init; }

    [RegularExpression(@"^(BEGINNER|INTERMEDIATE|ADVANCED|ALL)$", ErrorMessage = "Trình độ phải là BEGINNER, INTERMEDIATE, ADVANCED hoặc ALL.")]
    public string? Level { get; init; }

    [RegularExpression(@"^(ACTIVE|INACTIVE)$", ErrorMessage = "Trạng thái phải là ACTIVE hoặc INACTIVE.")]
    public string? Status { get; init; }

    public string? Keyword { get; init; }

    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, 100)]
    public int PageSize { get; init; } = 20;
}
