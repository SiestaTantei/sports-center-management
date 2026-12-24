using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.SupportRequests;

public sealed class CreateSupportRequestDto
{
    [Required]
    public long MemberId { get; init; }

    [Required, RegularExpression(@"MEMBERSHIP|BOOKING|PAYMENT|FACILITY|COACH|OTHER")]
    public string Category { get; init; } = "OTHER";

    [Required, RegularExpression(@"LOW|NORMAL|HIGH|URGENT")]
    public string Priority { get; init; } = "NORMAL";

    [Required, MaxLength(200)]
    public string Subject { get; init; } = default!;

    [Required, MaxLength(4000)]
    public string Description { get; init; } = default!;

    public long? AssignedTo { get; init; }

    /// <summary>Gói tập liên quan (tuỳ chọn).</summary>
    public long? SubscriptionId { get; init; }

    /// <summary>Giao dịch liên quan (tuỳ chọn).</summary>
    public long? PaymentId { get; init; }
}

public sealed class UpdateSupportRequestDto
{
    [RegularExpression(@"MEMBERSHIP|BOOKING|PAYMENT|FACILITY|COACH|OTHER")]
    public string? Category { get; init; }

    [RegularExpression(@"LOW|NORMAL|HIGH|URGENT")]
    public string? Priority { get; init; }

    [MaxLength(200)]
    public string? Subject { get; init; }

    [MaxLength(4000)]
    public string? Description { get; init; }

    public long? AssignedTo { get; init; }

    [RegularExpression(@"PENDING|IN_PROGRESS|RESOLVED")]
    public string? Status { get; init; }

    [MaxLength(2000)]
    public string? ResolutionNote { get; init; }
}

public sealed class UpdateSupportStatusRequest
{
    [Required, RegularExpression(@"PENDING|IN_PROGRESS|RESOLVED")]
    public string Status { get; init; } = default!;

    [MaxLength(2000)]
    public string? ResolutionNote { get; init; }
}

public sealed class SupportRequestFilterQuery
{
    [RegularExpression(@"PENDING|IN_PROGRESS|RESOLVED")]
    public string? Status { get; init; }

    [RegularExpression(@"LOW|NORMAL|HIGH|URGENT")]
    public string? Priority { get; init; }

    [RegularExpression(@"MEMBERSHIP|BOOKING|PAYMENT|FACILITY|COACH|OTHER")]
    public string? Category { get; init; }

    public long? MemberId { get; init; }

    [MaxLength(100)]
    public string? Keyword { get; init; }

    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, 100)]
    public int PageSize { get; init; } = 20;
}

public sealed class SupportRequestResponse
{
    public long Id { get; init; }
    public string TicketCode { get; init; } = default!;
    public long MemberId { get; init; }
    public string MemberCode { get; init; } = string.Empty;
    public string MemberName { get; init; } = default!;
    public string MemberPhone { get; init; } = default!;
    public long CreatedBy { get; init; }
    public string CreatedByName { get; init; } = string.Empty;
    public long? AssignedTo { get; init; }
    public string? AssignedToName { get; init; }
    public long? SubscriptionId { get; init; }
    public long? PaymentId { get; init; }
    public string Category { get; init; } = default!;
    public string Priority { get; init; } = default!;
    public string Subject { get; init; } = default!;
    public string Description { get; init; } = default!;
    public string Status { get; init; } = default!;
    public string? ResolutionNote { get; init; }
    public DateTimeOffset? ResolvedAt { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
}
