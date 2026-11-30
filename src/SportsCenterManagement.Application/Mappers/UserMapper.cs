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
    public static UserResponse ToResponse(User user) => new()
    {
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
        MemberProfile = user.MemberProfile is { } mp ? ToMemberProfileResponse(mp) : null,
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

    private static MemberProfileResponse ToMemberProfileResponse(MemberProfile mp) => new()
    {
        MemberCode       = mp.MemberCode,
        FitnessGoal      = mp.FitnessGoal,
        ExperienceLevel  = mp.ExperienceLevel,
        HeightCm         = mp.HeightCm,
        WeightKg         = mp.WeightKg,
        MedicalNotes     = mp.MedicalNotes,
        EmergencyContact = mp.EmergencyContact,
    };

    private static CoachProfileResponse ToCoachProfileResponse(CoachProfile cp) => new()
    {
        Bio             = cp.Bio,
        Specialties     = cp.Specialties,
        Certifications  = cp.Certifications,
        ExperienceYears = cp.ExperienceYears,
    };
}
