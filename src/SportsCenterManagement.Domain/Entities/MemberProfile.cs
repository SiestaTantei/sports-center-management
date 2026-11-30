namespace SportsCenterManagement.Domain.Entities;

public class MemberProfile
{
    public long UserId { get; set; }
    public string MemberCode { get; set; } = default!;
    public string FitnessGoal { get; set; } = "GENERAL_FITNESS";
    public string ExperienceLevel { get; set; } = "BEGINNER";
    public decimal? HeightCm { get; set; }
    public decimal? WeightKg { get; set; }
    public string? MedicalNotes { get; set; }
    public string AiPreferences { get; set; } = "{}";   // JSONB
    public string? EmergencyContact { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    // Navigation
    public User User { get; set; } = default!;
}
