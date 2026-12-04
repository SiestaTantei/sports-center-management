using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Classes.Queries;

public sealed class SessionFilterQuery
{
    public int? ClassId { get; init; }
    public int? SportId { get; init; }
    public int? RoomId { get; init; }
    public long? CoachId { get; init; }

    [RegularExpression(@"^(SCHEDULED|ONGOING|COMPLETED|CANCELLED)$")]
    public string? Status { get; init; }

    public DateTimeOffset? From { get; init; }
    public DateTimeOffset? To { get; init; }
    public DateTimeOffset? FromDate { get; init; }
    public DateTimeOffset? ToDate { get; init; }

    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, 100)]
    public int PageSize { get; init; } = 20;

    public DateTimeOffset? EffectiveFrom => FromDate ?? From;
    public DateTimeOffset? EffectiveTo   => ToDate ?? To;
}
