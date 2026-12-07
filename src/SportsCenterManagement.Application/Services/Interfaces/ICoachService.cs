using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Bookings.Responses;
using SportsCenterManagement.Application.DTOs.Coach;
using SportsCenterManagement.Application.DTOs.Users.Responses;

namespace SportsCenterManagement.Application.Services.Interfaces;

/// <summary>Năng lực của Huấn luyện viên: xem danh sách học viên buổi học & hồ sơ mục tiêu tập luyện.</summary>
public interface ICoachService
{
    Task<ServiceResult<IReadOnlyList<UserResponse>>> GetDirectoryAsync(CancellationToken ct = default);
    /// <summary>Danh sách học viên của một buổi học. HLV chỉ xem buổi mình phụ trách; nhân viên xem mọi buổi.</summary>
    Task<ServiceResult<SessionRosterResponse>> GetSessionRosterAsync(
        long sessionId, long coachId, string actorRole, CancellationToken ct = default);

    /// <summary>Hồ sơ & mục tiêu tập luyện của một học viên. HLV chỉ xem học viên thuộc lớp mình phụ trách.</summary>
    Task<ServiceResult<UserResponse>> GetMemberProfileForCoachAsync(
        long memberId, long coachId, CancellationToken ct = default);

    /// <summary>Danh sách học viên (đã từng đặt lớp) do HLV phụ trách, lọc theo từ khóa tên/SĐT/email.</summary>
    Task<ServiceResult<IReadOnlyList<UserResponse>>> GetMyMembersAsync(
        long coachId, string? keyword, CancellationToken ct = default);

    /// <summary>Các lớp HLV đang dạy kèm số học viên mỗi lớp.</summary>
    Task<ServiceResult<IReadOnlyList<CoachClassResponse>>> GetMyClassesAsync(
        long coachId, CancellationToken ct = default);

    /// <summary>Danh sách học viên của một lớp do HLV phụ trách.</summary>
    Task<ServiceResult<IReadOnlyList<UserResponse>>> GetClassMembersAsync(
        long coachId, int classId, CancellationToken ct = default);
}
