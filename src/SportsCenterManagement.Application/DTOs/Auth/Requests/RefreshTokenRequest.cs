using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Auth.Requests;

public sealed class RefreshTokenRequest
{
    [Required]
    public string RefreshToken { get; init; } = default!;
}
