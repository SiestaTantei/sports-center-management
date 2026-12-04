using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Users.Requests;

public sealed class CreateWalkInMemberRequest
{
    [Required, MaxLength(120)]
    public string FullName { get; init; } = default!;

    [Required, MaxLength(20)]
    public string Phone { get; init; } = default!;

    [EmailAddress, MaxLength(150)]
    public string? Email { get; init; }

    [MinLength(6), MaxLength(100)]
    public string? Password { get; init; }

    [RegularExpression(@"MALE|FEMALE|OTHER")]
    public string? Gender { get; init; }

    public DateOnly? DateOfBirth { get; init; }

    [RegularExpression(@"WEIGHT_LOSS|MUSCLE_GAIN|ENDURANCE|FLEXIBILITY|REHAB|GENERAL_FITNESS")]
    public string? FitnessGoal { get; init; }

    [MaxLength(150)]
    public string? EmergencyContact { get; init; }

    [MaxLength(1000)]
    public string? MedicalNotes { get; init; }
}
