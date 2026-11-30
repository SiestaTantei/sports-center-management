namespace SportsCenterManagement.Domain.Entities;

public class ClassSession
{
    public long Id { get; set; }
    public int ClassId { get; set; }
    public long CoachId { get; set; }
    public int RoomId { get; set; }
    public DateTimeOffset StartTime { get; set; }
    public DateTimeOffset EndTime { get; set; }
    public int MaxCapacity { get; set; }
    public int EnrolledCount { get; set; }
    public string Status { get; set; } = "SCHEDULED";   // SCHEDULED | ONGOING | COMPLETED | CANCELLED
    public long? WorkoutPlanId { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    // Navigation
    public Class Class { get; set; } = default!;
    public User Coach { get; set; } = default!;
    public Room Room { get; set; } = default!;
    public ICollection<ClassBooking> Bookings { get; set; } = [];
}
