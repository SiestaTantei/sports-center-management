using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Bookings.Queries;

public sealed class BookingFilterQuery
{
    public long? MemberId { get; init; }
    public long? SessionId { get; init; }
    public DateTimeOffset? FromDate { get; init; }
    public DateTimeOffset? ToDate { get; init; }

    [RegularExpression(@"BOOKED|CANCELLED|ATTENDED|NO_SHOW")]
    public string? Status { get; init; }

    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, 100)]
    public int PageSize { get; init; } = 20;
}
