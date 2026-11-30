using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Users.Requests;

public sealed class UpdateMemberProfileRequest
{
    [RegularExpression(@"WEIGHT_LOSS|MUSCLE_GAIN|ENDURANCE|FLEXIBILITY|REHAB|GENERAL_FITNESS")]
    public string? FitnessGoal { get; init; }

    [RegularExpression(@"BEGINNER|INTERMEDIATE|ADVANCED")]
    public string? ExperienceLevel { get; init; }

    [Range(50, 260)]
    public decimal? HeightCm { get; init; }

    [Range(20, 300)]
    public decimal? WeightKg { get; init; }

    [MaxLength(1000)]
    public string? MedicalNotes { get; init; }

    [MaxLength(150)]
    public string? EmergencyContact { get; init; }
}
