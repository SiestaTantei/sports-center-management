namespace SportsCenterManagement.Domain.Entities;

/// <summary>Vai trò hệ thống: CENTER_MANAGER, COACH, MEMBER, RECEPTIONIST.</summary>
public class Role
{
    public short Id { get; set; }
    public string Code { get; set; } = default!;        // CENTER_MANAGER | COACH | MEMBER | RECEPTIONIST
    public string Name { get; set; } = default!;
    public string? Description { get; set; }
    public string Permissions { get; set; } = "[]";     // JSONB lưu dạng string, parse tại Service nếu cần
    public DateTimeOffset UpdatedAt { get; set; }

    // Navigation
    public ICollection<User> Users { get; set; } = [];
}
