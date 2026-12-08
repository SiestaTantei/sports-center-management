namespace SportsCenterManagement.Domain.Entities;

/// <summary>
/// Tài khoản dùng chung cho 4 role.
/// KHÔNG dùng làm DTO — chỉ tồn tại ở Domain và Infrastructure.
/// </summary>
public class User
{
    public long Id { get; set; }
    public short RoleId { get; set; }
    public string Phone { get; set; } = default!;
    public string? Email { get; set; }
    public string PasswordHash { get; set; } = default!;
    public string FullName { get; set; } = default!;
    public string? Gender { get; set; }                 // MALE | FEMALE | OTHER
    public DateOnly? DateOfBirth { get; set; }
    public string? AvatarUrl { get; set; }
    public string? GoogleId { get; set; }               // NULL nếu chưa liên kết Google
    public string Status { get; set; } = "ACTIVE";      // ACTIVE | INACTIVE | LOCKED
    public long? CreatedBy { get; set; }                // FK -> users.id (Admin khởi tạo tài khoản)
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public bool IsActive => Status == "ACTIVE";

    // Navigation
    public Role Role { get; set; } = default!;
    public User? CreatedByUser { get; set; }
    public MemberProfile? MemberProfile { get; set; }
    public CoachProfile? CoachProfile { get; set; }
    public ICollection<Subscription> Subscriptions { get; set; } = [];
}
