namespace SportsCenterManagement.Domain.Entities;

public class Class
{
    public int Id { get; set; }
    public string Code { get; set; } = default!;
    public int SportId { get; set; }
    public long? DefaultCoachId { get; set; }
    public int? DefaultRoomId { get; set; }
    public string Name { get; set; } = default!;
    public string Level { get; set; } = "ALL";           // BEGINNER | INTERMEDIATE | ADVANCED | ALL
    public int DefaultCapacity { get; set; }
    public int DurationMinutes { get; set; }
    public string? SchedulePattern { get; set; }
    public string? Description { get; set; }
    public string Status { get; set; } = "ACTIVE";       // ACTIVE | INACTIVE
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    // Navigation
    public Sport Sport { get; set; } = default!;
    public User? DefaultCoach { get; set; }
    public Room? DefaultRoom { get; set; }
    public ICollection<ClassSession> Sessions { get; set; } = [];
}
