using SportsCenterManagement.Application.DTOs.Auth.Responses;
using SportsCenterManagement.Application.DTOs.Users.Responses;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Application.Mappers;

/// <summary>
/// Chuyển đổi User entity → DTO.
/// Đây là điểm duy nhất quyết định field nào được lộ ra client.
/// KHÔNG map PasswordHash, AiPreferences, hay field nội bộ khác.
/// </summary>
public static class UserMapper
{
    /// <summary>Chi tiết (GET /users/{id}, /users/me…) — đầy đủ hồ sơ.</summary>
    public static UserResponse ToResponse(User user) => ToResponse(user, includeSensitive: true);

    /// <summary>
    /// Dùng cho danh sách (GET /users): vẫn kèm hồ sơ nhưng ẩn MedicalNotes và
    /// EmergencyContact — xem đầy đủ qua GET /users/{id}.
    /// </summary>
    public static UserResponse ToListItemResponse(User user) => ToResponse(user, includeSensitive: false);

    /// <summary>Học viên trong danh sách lớp của HLV — kèm buổi sắp tới / đã qua gần nhất trong lớp đó.</summary>
    public static UserResponse ToCoachClassMemberResponse(
        User user, DateTimeOffset? nextSessionAt, DateTimeOffset? lastSessionAt,
        IReadOnlyList<DateTimeOffset>? upcomingSessionStarts = null) =>
        ToResponse(user, includeSensitive: true, nextSessionAt, lastSessionAt, upcomingSessionStarts);

    private static UserResponse ToResponse(
        User user, bool includeSensitive, DateTimeOffset? nextSessionAt = null, DateTimeOffset? lastSessionAt = null,
        IReadOnlyList<DateTimeOffset>? upcomingSessionStarts = null) => new()
    {
        NextSessionAt = nextSessionAt,
        LastSessionAt = lastSessionAt,
        UpcomingSessionStarts = upcomingSessionStarts,
        UserId      = user.Id,
        FullName    = user.FullName,
        Phone       = user.Phone,
        Email       = user.Email,
        RoleCode    = user.Role?.Code ?? string.Empty,
        Gender      = user.Gender,
        DateOfBirth = user.DateOfBirth,
        AvatarUrl   = user.AvatarUrl,
        Status      = user.Status,
        CreatedAt   = user.CreatedAt,
        MemberProfile = user.MemberProfile is { } mp ? ToMemberProfileResponse(mp, includeSensitive) : null,
        CoachProfile  = user.CoachProfile  is { } cp ? ToCoachProfileResponse(cp)  : null,
    };

    public static UserTokenInfo ToTokenInfo(User user) => new()
    {
        UserId   = user.Id,
        FullName = user.FullName,
        Phone    = user.Phone,
        Email    = user.Email,
        RoleCode = user.Role?.Code ?? string.Empty,
        AvatarUrl = user.AvatarUrl,
    };

    private static MemberProfileResponse ToMemberProfileResponse(MemberProfile mp, bool includeSensitive) => new()
    {
        MemberCode       = mp.MemberCode,
        FitnessGoal      = mp.FitnessGoal,
        ExperienceLevel  = mp.ExperienceLevel,
        HeightCm         = mp.HeightCm,
        WeightKg         = mp.WeightKg,
        MedicalNotes     = includeSensitive ? mp.MedicalNotes     : null,
        EmergencyContact = includeSensitive ? mp.EmergencyContact : null,
    };

    private static CoachProfileResponse ToCoachProfileResponse(CoachProfile cp) => new()
    {
        Bio             = cp.Bio,
        Specialties     = cp.Specialties,
        Certifications  = cp.Certifications,
        ExperienceYears = cp.ExperienceYears,
    };
}
