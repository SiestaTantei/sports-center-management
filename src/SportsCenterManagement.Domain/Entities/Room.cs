namespace SportsCenterManagement.Domain.Entities;

public class Room
{
    public int Id { get; set; }
    public string Code { get; set; } = default!;
    public string Name { get; set; } = default!;
    public int Capacity { get; set; }
    public string? Location { get; set; }
    public string Status { get; set; } = "ACTIVE";      // ACTIVE | MAINTENANCE | INACTIVE
    public DateTimeOffset CreatedAt { get; set; }

    // Navigation
    public ICollection<ClassSession> ClassSessions { get; set; } = [];
}
