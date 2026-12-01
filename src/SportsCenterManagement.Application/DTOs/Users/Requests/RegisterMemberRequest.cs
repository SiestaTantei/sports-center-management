using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Users.Requests;

/// <summary>
/// Self-registration của MEMBER (không cần staff tạo thủ công).
/// Khác CreateUserRequest ở chỗ: role cố định là MEMBER, không cần truyền.
/// </summary>
public sealed class RegisterMemberRequest
{
    [Required]
    [Phone]
    [MaxLength(20)]
    public string Phone { get; init; } = default!;

    [EmailAddress]
    [MaxLength(150)]
    public string? Email { get; init; }

    [Required]
    [MinLength(6)]
    [MaxLength(128)]
    public string Password { get; init; } = default!;

    [Required]
    [MinLength(2)]
    [MaxLength(120)]
    public string FullName { get; init; } = default!;

    [RegularExpression(@"^(MALE|FEMALE|OTHER)$")]
    public string? Gender { get; init; }

    public DateOnly? DateOfBirth { get; init; }
}
