using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Auth.Requests;

public sealed class LoginRequest
{
    [Required]
    [Phone]
    [MaxLength(20)]
    public string Phone { get; init; } = default!;

    [Required]
    [MinLength(6)]
    [MaxLength(128)]
    public string Password { get; init; } = default!;

    /// <summary>Thông tin thiết bị để gắn vào refresh token (tuỳ chọn).</summary>
    [MaxLength(512)]
    public string? DeviceInfo { get; init; }
}
