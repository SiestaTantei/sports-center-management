using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Users.Requests;

public sealed class ChangePasswordRequest
{
    [Required]
    [MinLength(6)]
    [MaxLength(128)]
    public string CurrentPassword { get; init; } = default!;

    [Required]
    [MinLength(6)]
    [MaxLength(128)]
    public string NewPassword { get; init; } = default!;
}
