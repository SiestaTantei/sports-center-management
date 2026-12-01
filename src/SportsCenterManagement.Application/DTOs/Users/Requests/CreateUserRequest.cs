using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Users.Requests;

/// <summary>
/// CENTER_MANAGER / RECEPTIONIST dùng để tạo tài khoản mới (mọi role).
/// Self-registration của MEMBER dùng riêng RegisterMemberRequest.
/// </summary>
public sealed class CreateUserRequest
{
    [Required]
    [RegularExpression(@"^(CENTER_MANAGER|COACH|MEMBER|RECEPTIONIST)$",
        ErrorMessage = "roleCode phải là CENTER_MANAGER, COACH, MEMBER hoặc RECEPTIONIST.")]
    public string RoleCode { get; init; } = default!;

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

    [RegularExpression(@"^(MALE|FEMALE|OTHER)$", ErrorMessage = "gender phải là MALE, FEMALE hoặc OTHER.")]
    public string? Gender { get; init; }

    public DateOnly? DateOfBirth { get; init; }
}
