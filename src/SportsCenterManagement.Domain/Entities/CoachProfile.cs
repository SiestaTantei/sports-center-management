namespace SportsCenterManagement.Domain.Entities;

public class CoachProfile
{
    public long UserId { get; set; }
    public string? Bio { get; set; }
    public string Specialties { get; set; } = "[]";     // JSONB
    public string? Certifications { get; set; }
    public short ExperienceYears { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    // Navigation
    public User User { get; set; } = default!;
}
