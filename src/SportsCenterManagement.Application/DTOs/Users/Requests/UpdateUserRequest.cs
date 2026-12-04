using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Users.Requests;

public sealed class UpdateUserRequest
{
    [MinLength(2)]
    [MaxLength(120)]
    public string? FullName { get; init; }

    [EmailAddress]
    [MaxLength(150)]
    public string? Email { get; init; }

    [RegularExpression(@"^(MALE|FEMALE|OTHER)$", ErrorMessage = "gender phải là MALE, FEMALE hoặc OTHER.")]
    public string? Gender { get; init; }

    public DateOnly? DateOfBirth { get; init; }

    [MaxLength(500)]
    public string? AvatarUrl { get; init; }
}
