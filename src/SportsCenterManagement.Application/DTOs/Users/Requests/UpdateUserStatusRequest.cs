using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Users.Requests;

/// <summary>
/// CENTER_MANAGER đổi trạng thái tài khoản: kích hoạt lại, vô hiệu hoá hoặc khoá.
/// </summary>
public sealed class UpdateUserStatusRequest
{
    [Required]
    [RegularExpression(@"^(ACTIVE|INACTIVE|LOCKED)$",
        ErrorMessage = "status phải là ACTIVE, INACTIVE hoặc LOCKED.")]
    public string Status { get; init; } = default!;

    [MaxLength(255)]
    public string? Reason { get; init; }
}
