using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.AdminUsers;

namespace SportsCenterManagement.Application.Services.Interfaces;

public interface IAdminUserService
{
    Task<ServiceResult<InternalUserResponse>> CreateInternalUserAsync(
        CreateInternalUserRequest request,
        long actorId,
        string actorRoleCode,
        CancellationToken ct = default);

    Task<ServiceResult<PagedResult<InternalUserResponse>>> GetInternalUsersPagedAsync(
        InternalUserFilterQuery query,
        string actorRoleCode,
        CancellationToken ct = default);

    Task<ServiceResult<InternalUserResponse>> GetInternalUserByIdAsync(
        long userId,
        string actorRoleCode,
        CancellationToken ct = default);

    Task<ServiceResult<InternalUserResponse>> UpdateInternalUserStatusAsync(
        long targetUserId,
        UpdateInternalUserStatusRequest request,
        long actorId,
        string actorRoleCode,
        CancellationToken ct = default);
}
