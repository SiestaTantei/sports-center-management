using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Memberships.Queries;

public sealed class SubscriptionFilterQuery
{
    public long? MemberId { get; init; }

    [RegularExpression(@"PENDING_PAYMENT|ACTIVE|EXPIRED|CANCELLED")]
    public string? Status { get; init; }

    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, 100)]
    public int PageSize { get; init; } = 20;
}
