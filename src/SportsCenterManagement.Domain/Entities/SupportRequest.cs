namespace SportsCenterManagement.Domain.Entities;

public class SupportRequest
{
    public long Id { get; set; }
    public string TicketCode { get; set; } = default!;
    public long MemberId { get; set; }
    public long CreatedBy { get; set; }
    public long? AssignedTo { get; set; }
    /// <summary>Gói tập liên quan (yêu cầu bảo lưu/huỷ/hoàn tiền…).</summary>
    public long? SubscriptionId { get; set; }
    /// <summary>Giao dịch liên quan (yêu cầu hoàn tiền…).</summary>
    public long? PaymentId { get; set; }
    public string Category { get; set; } = "OTHER";
    public string Priority { get; set; } = "NORMAL";
    public string Subject { get; set; } = default!;
    public string Description { get; set; } = default!;
    public string Status { get; set; } = "PENDING"; // PENDING | IN_PROGRESS | RESOLVED
    public string? ResolutionNote { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    // Navigation
    public User Member { get; set; } = default!;
    public User CreatedByStaff { get; set; } = default!;
    public User? AssignedStaff { get; set; }
}
