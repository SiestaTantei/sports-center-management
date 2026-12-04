using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Auth.Requests;

public sealed class RegisterRequest
{
    [Required]
    [EmailAddress]
    [MaxLength(150)]
    public string Email { get; init; } = default!;

    [Required]
    [MinLength(6)]
    [MaxLength(128)]
    public string Password { get; init; } = default!;

    [Required]
    [MinLength(2)]
    [MaxLength(120)]
    public string FullName { get; init; } = default!;

    [Phone]
    [MaxLength(20)]
    public string? Phone { get; init; }

    [RegularExpression(@"^(MALE|FEMALE|OTHER)$")]
    public string? Gender { get; init; }

    public DateOnly? DateOfBirth { get; init; }

    /// <summary>Thông tin thiết bị để gắn vào refresh token (tuỳ chọn).</summary>
    [MaxLength(512)]
    public string? DeviceInfo { get; init; }
}
