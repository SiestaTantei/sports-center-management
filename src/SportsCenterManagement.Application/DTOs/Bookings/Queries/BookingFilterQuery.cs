using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Bookings.Queries;

public sealed class BookingFilterQuery
{
    /// <summary>Lọc theo hội viên. MEMBER gọi API thì luôn bị ép về chính mình.</summary>
    public long? MemberId { get; init; }

    /// <summary>Lọc theo buổi học — dùng cho danh sách điểm danh.</summary>
    public long? SessionId { get; init; }
    public long? CoachId { get; init; }

    /// <summary>Lọc theo HLV đứng lớp. COACH gọi API thì luôn bị ép về chính mình.</summary>
    public long? CoachId { get; init; }

    [RegularExpression(@"BOOKED|CANCELLED|ATTENDED|NO_SHOW")]
    public string? Status { get; init; }

    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, 100)]
    public int PageSize { get; init; } = 20;
}
