using System.ComponentModel.DataAnnotations;
using SportsCenterManagement.Application.DTOs.Users.Responses;

namespace SportsCenterManagement.Application.DTOs.AdminUsers;

public sealed class CreateInternalUserRequest
{
    [Required, MaxLength(120)]
    public string FullName { get; init; } = default!;

    [Required, EmailAddress, MaxLength(150)]
    public string Email { get; init; } = default!;

    [Required, MaxLength(20)]
    public string Phone { get; init; } = default!;

    [Required, MinLength(6), MaxLength(100)]
    public string Password { get; init; } = default!;

    /// <summary>
    /// Hỗ trợ: CENTER_MANAGER (hoặc alias MANAGER) | COACH | RECEPTIONIST.
    /// Từ chối MEMBER ở luồng tạo tài khoản nội bộ.
    /// </summary>
    [Required, MaxLength(30)]
    public string Role { get; init; } = default!;

    [RegularExpression(@"MALE|FEMALE|OTHER")]
    public string? Gender { get; init; }

    public DateOnly? DateOfBirth { get; init; }

    /// <summary>
    /// Thông tin hồ sơ HLV — lưu cùng bảng users trong 1 transaction nguyên tử khi Role == COACH.
    /// </summary>
    public CreateInternalCoachProfileDto? CoachProfile { get; init; }
}

public sealed class CreateInternalCoachProfileDto
{
    public IReadOnlyList<string>? Specialties { get; init; }

    [Range(0, 60)]
    public short ExperienceYears { get; init; } = 0;

    [MaxLength(2000)]
    public string? Bio { get; init; }

    [MaxLength(500)]
    public string? Certifications { get; init; }
}

public sealed class InternalUserFilterQuery
{
    [MaxLength(100)]
    public string? Keyword { get; init; }

    [MaxLength(30)]
    public string? Role { get; init; }

    [RegularExpression(@"ACTIVE|INACTIVE|LOCKED")]
    public string? Status { get; init; }

    public long? CreatedBy { get; init; }

    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, 100)]
    public int PageSize { get; init; } = 20;
}

public sealed class UpdateInternalUserStatusRequest
{
    [Required, RegularExpression(@"ACTIVE|INACTIVE|LOCKED")]
    public string Status { get; init; } = default!;

    [MaxLength(300)]
    public string? Reason { get; init; }

    /// <summary>Khoá / vô hiệu hoá HLV còn buổi dạy sắp tới: phải gửi true để xác nhận (nếu không ⇒ 409 kèm danh sách buổi).</summary>
    public bool ConfirmUpcomingSessions { get; init; }
}

public sealed class InternalUserResponse
{
    public long UserId { get; init; }
    public string FullName { get; init; } = default!;
    public string Email { get; init; } = string.Empty;
    public string Phone { get; init; } = default!;
    public string RoleCode { get; init; } = default!;
    public string RoleName { get; init; } = string.Empty;
    public string? Gender { get; init; }
    public DateOnly? DateOfBirth { get; init; }
    public string Status { get; init; } = default!;
    public bool IsActive { get; init; }

    public long? CreatedBy { get; init; }
    public string? CreatedByName { get; init; }
    public string? CreatedByEmail { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }

    public CoachProfileResponse? CoachProfile { get; init; }
}
