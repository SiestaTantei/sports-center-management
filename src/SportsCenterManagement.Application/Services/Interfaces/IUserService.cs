using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Users.Queries;
using SportsCenterManagement.Application.DTOs.Users.Requests;
using SportsCenterManagement.Application.DTOs.Users.Responses;

namespace SportsCenterManagement.Application.Services.Interfaces;

public interface IUserService
{
    Task<ServiceResult<UserResponse>>               GetByIdAsync(long userId, CancellationToken ct = default);
    Task<ServiceResult<PagedResult<UserResponse>>>  GetPagedAsync(UserFilterQuery query, CancellationToken ct = default);
    /// <param name="actorRoleCode">Role người tạo — RECEPTIONIST chỉ được tạo MEMBER.</param>
    Task<ServiceResult<UserResponse>>               CreateAsync(CreateUserRequest request, long createdBy, string actorRoleCode, CancellationToken ct = default);
    Task<ServiceResult<UserResponse>>               CreateWalkInMemberAsync(CreateWalkInMemberRequest request, long createdBy, CancellationToken ct = default);
    Task<ServiceResult<UserResponse>>               RegisterMemberAsync(RegisterMemberRequest request, CancellationToken ct = default);
    /// <param name="actorRoleCode">null = tự sửa (/users/me); RECEPTIONIST chỉ được sửa tài khoản MEMBER.</param>
    Task<ServiceResult<UserResponse>>               UpdateAsync(long userId, UpdateUserRequest request, string? actorRoleCode = null, CancellationToken ct = default);
    Task<ServiceResult<UserResponse>>               UpdateMemberProfileAsync(long userId, UpdateMemberProfileRequest request, CancellationToken ct = default);
    Task<ServiceResult<UserResponse>>               UpdateCoachProfileAsync(long userId, UpdateCoachProfileRequest request, long actorId, CancellationToken ct = default);
    Task<ServiceResult>                             ChangePasswordAsync(long userId, ChangePasswordRequest request, CancellationToken ct = default);
    Task<ServiceResult>                             DeactivateAsync(long userId, long actorId, bool confirmUpcomingSessions = false, CancellationToken ct = default);
    Task<ServiceResult<UserResponse>>               UpdateStatusAsync(long userId, UpdateUserStatusRequest request, long actorId, CancellationToken ct = default);
}
