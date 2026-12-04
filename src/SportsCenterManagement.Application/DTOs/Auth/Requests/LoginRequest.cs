using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Auth.Requests;

public sealed class LoginRequest
{
    [Required]
    [EmailAddress]
    [MaxLength(150)]
    public string Email { get; init; } = default!;

    [Required]
    [MinLength(6)]
    [MaxLength(128)]
    public string Password { get; init; } = default!;

    /// <summary>Thông tin thiết bị để gắn vào refresh token (tuỳ chọn).</summary>
    [MaxLength(512)]
    public string? DeviceInfo { get; init; }
}
