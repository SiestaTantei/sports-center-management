using System.ComponentModel.DataAnnotations;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Memberships.Responses;
using SportsCenterManagement.Application.DTOs.Users.Responses;

namespace SportsCenterManagement.Application.DTOs.Checkins;

public sealed class CreateCheckinRequest
{
    [Required]
    public long MemberId { get; init; }

    public long? ClassBookingId { get; init; }

    [MaxLength(255)]
    public string? Note { get; init; }
}

public sealed class CheckinFilterQuery
{
    public DateOnly? Date { get; init; }

    [MaxLength(100)]
    public string? Keyword { get; init; }

    [RegularExpression(@"ALLOWED|WARNING|DENIED")]
    public string? Status { get; init; }

    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, 100)]
    public int PageSize { get; init; } = 30;
}

public sealed class CheckinResponse
{
    public long CheckinId { get; init; }
    public long MemberId { get; init; }
    public string MemberCode { get; init; } = string.Empty;
    public string MemberName { get; init; } = string.Empty;
    public string MemberPhone { get; init; } = string.Empty;
    public long? SubscriptionId { get; init; }
    public string? PlanName { get; init; }
    public DateOnly? SubscriptionEndDate { get; init; }
    public int? RemainingClasses { get; init; }
    public long? ClassBookingId { get; init; }
    public string? ClassName { get; init; }
    public string CheckinStatus { get; init; } = "ALLOWED";
    public string? WarningMessage { get; init; }
    public DateTimeOffset CheckedInAt { get; init; }
    public DateTimeOffset? CheckedOutAt { get; init; }
    public string CheckedInByName { get; init; } = string.Empty;
    public string? Note { get; init; }
}

public sealed class TodayCheckinListResponse
{
    public DateOnly Date { get; init; }
    public int TotalToday { get; init; }
    public int WarningCount { get; init; }
    public PagedResult<CheckinResponse> Checkins { get; init; } = default!;
}

public sealed class CheckinTodayBookingSummary
{
    public long BookingId { get; init; }
    public long SessionId { get; init; }
    public string ClassName { get; init; } = string.Empty;
    public string RoomName { get; init; } = string.Empty;
    public string CoachName { get; init; } = string.Empty;
    public DateTimeOffset StartTime { get; init; }
    public DateTimeOffset EndTime { get; init; }
    public string Status { get; init; } = string.Empty;
}

public sealed class CheckinLookupResponse
{
    public UserResponse Member { get; init; } = default!;
    public SubscriptionResponse? CurrentSubscription { get; init; }
    public bool CanCheckin { get; init; }
    public string EvaluationStatus { get; init; } = "ALLOWED"; // ALLOWED | WARNING | DENIED
    public string EvaluationMessage { get; init; } = string.Empty;
    public IReadOnlyList<CheckinTodayBookingSummary> TodayBookings { get; init; } = [];
}
