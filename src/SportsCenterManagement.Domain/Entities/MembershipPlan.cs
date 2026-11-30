namespace SportsCenterManagement.Domain.Entities;

public class MembershipPlan
{
    public int Id { get; set; }
    public string Code { get; set; } = default!;
    public string Name { get; set; } = default!;
    public string? Description { get; set; }
    public int DurationDays { get; set; }
    public int? MaxClasses { get; set; }                // null = không giới hạn
    public decimal Price { get; set; }
    public string Benefits { get; set; } = "[]";        // JSONB
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    // Navigation
    public ICollection<Subscription> Subscriptions { get; set; } = [];
}
