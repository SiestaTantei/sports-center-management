namespace SportsCenterManagement.Application.DTOs.Bookings.Responses;

/// <summary>Thông tin một học viên trong danh sách điểm danh buổi học của Huấn luyện viên.</summary>
public sealed class SessionRosterEntryResponse
{
    public long BookingId { get; init; }
    public long MemberId { get; init; }
    public string MemberName { get; init; } = default!;
    public string Status { get; init; } = default!;          // BOOKED | CANCELLED | ATTENDED | NO_SHOW
    public DateTimeOffset? CheckedInAt { get; init; }
}

/// <summary>Danh sách học viên của một buổi học (roster) dành cho Huấn luyện viên.</summary>
public sealed class SessionRosterResponse
{
    public long SessionId { get; init; }
    public string ClassName { get; init; } = default!;
    public DateTimeOffset StartTime { get; init; }
    public DateTimeOffset EndTime { get; init; }
    public int MaxCapacity { get; init; }
    public int EnrolledCount { get; init; }
    public IReadOnlyList<SessionRosterEntryResponse> Members { get; init; } = [];
}
