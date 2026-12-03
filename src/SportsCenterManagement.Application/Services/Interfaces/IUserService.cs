using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Users.Queries;
using SportsCenterManagement.Application.DTOs.Users.Requests;
using SportsCenterManagement.Application.DTOs.Users.Responses;

namespace SportsCenterManagement.Application.Services.Interfaces;

public interface IUserService
{
    Task<ServiceResult<UserResponse>>               GetByIdAsync(long userId, CancellationToken ct = default);
    Task<ServiceResult<PagedResult<UserResponse>>>  GetPagedAsync(UserFilterQuery query, CancellationToken ct = default);
    Task<ServiceResult<UserResponse>>               CreateAsync(CreateUserRequest request, long createdBy, CancellationToken ct = default);
    Task<ServiceResult<UserResponse>>               CreateWalkInMemberAsync(CreateWalkInMemberRequest request, long createdBy, CancellationToken ct = default);
    Task<ServiceResult<UserResponse>>               RegisterMemberAsync(RegisterMemberRequest request, CancellationToken ct = default);
    Task<ServiceResult<UserResponse>>               UpdateAsync(long userId, UpdateUserRequest request, CancellationToken ct = default);
    Task<ServiceResult<UserResponse>>               UpdateMemberProfileAsync(long userId, UpdateMemberProfileRequest request, CancellationToken ct = default);
    Task<ServiceResult>                             ChangePasswordAsync(long userId, ChangePasswordRequest request, CancellationToken ct = default);
    Task<ServiceResult>                             DeactivateAsync(long userId, long actorId, CancellationToken ct = default);
}
