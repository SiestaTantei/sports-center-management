namespace SportsCenterManagement.Application.DTOs.Users.Responses;

/// <summary>
/// User response — KHÔNG có password_hash hay field nội bộ.
/// Dùng cho list và detail view.
/// </summary>
public sealed class UserResponse
{
    public long UserId { get; init; }
    public string FullName { get; init; } = default!;
    public string Phone { get; init; } = default!;
    public string? Email { get; init; }
    public string RoleCode { get; init; } = default!;
    public string? Gender { get; init; }
    public DateOnly? DateOfBirth { get; init; }
    public string? AvatarUrl { get; init; }
    public string Status { get; init; } = default!;
    public DateTimeOffset CreatedAt { get; init; }

    public MemberProfileResponse? MemberProfile { get; init; }
    public CoachProfileResponse? CoachProfile { get; init; }

    /// <summary>Chỉ có ở GET /coach/classes/{id}/members: buổi sắp tới gần nhất của học viên trong lớp (null = không còn buổi sắp tới).</summary>
    public DateTimeOffset? NextSessionAt { get; init; }
    /// <summary>Chỉ có ở GET /coach/classes/{id}/members: buổi đã qua gần nhất của học viên trong lớp.</summary>
    public DateTimeOffset? LastSessionAt { get; init; }
    /// <summary>Chỉ có ở GET /coach/classes/{id}/members: giờ bắt đầu mọi buổi sắp tới học viên đã đặt trong lớp.</summary>
    public IReadOnlyList<DateTimeOffset>? UpcomingSessionStarts { get; init; }
}

public sealed class MemberProfileResponse
{
    public string MemberCode { get; init; } = default!;
    public string FitnessGoal { get; init; } = default!;
    public string ExperienceLevel { get; init; } = default!;
    public decimal? HeightCm { get; init; }
    public decimal? WeightKg { get; init; }
    public string? MedicalNotes { get; init; }
    public string? EmergencyContact { get; init; }
}

public sealed class CoachProfileResponse
{
    public string? Bio { get; init; }
    public string Specialties { get; init; } = "[]";
    public string? Certifications { get; init; }
    public short ExperienceYears { get; init; }
}
