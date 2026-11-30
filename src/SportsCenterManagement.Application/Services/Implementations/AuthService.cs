using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Auth.Requests;
using SportsCenterManagement.Application.DTOs.Auth.Responses;
using SportsCenterManagement.Application.Mappers;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Application.Services.Implementations;

/// <summary>
/// AuthService — module mẫu hoàn chỉnh minh hoạ luồng:
/// Controller → Service → Repository → Mapper → Response DTO
/// </summary>
public sealed class AuthService(
    IUserRepository userRepo,
    IJwtService     jwtService,
    IPasswordHasher passwordHasher) : IAuthService
{
    // -------------------------------------------------------------------------
    // Login
    // -------------------------------------------------------------------------
    public async Task<ServiceResult<AuthResponse>> LoginAsync(
        LoginRequest request, CancellationToken ct = default)
    {
        var user = await userRepo.GetByPhoneAsync(request.Phone.Trim(), ct);
        if (user is null || !passwordHasher.Verify(request.Password, user.PasswordHash))
            return ServiceResult<AuthResponse>.Failure(
                ErrorCodes.InvalidCredentials, "Số điện thoại hoặc mật khẩu không đúng.");

        return user.Status switch
        {
            UserStatus.Locked   => ServiceResult<AuthResponse>.Failure(ErrorCodes.AccountLocked,   "Tài khoản đã bị khóa."),
            UserStatus.Inactive => ServiceResult<AuthResponse>.Failure(ErrorCodes.AccountInactive, "Tài khoản đã bị vô hiệu hoá."),
            _ => ServiceResult<AuthResponse>.Success(await BuildAuthResponseAsync(user, request.DeviceInfo, ct))
        };
    }

    // -------------------------------------------------------------------------
    // Refresh Token
    // -------------------------------------------------------------------------
    public async Task<ServiceResult<AuthResponse>> RefreshAsync(
        RefreshTokenRequest request, CancellationToken ct = default)
    {
        var userId = jwtService.ValidateRefreshToken(request.RefreshToken);
        if (userId is null)
            return ServiceResult<AuthResponse>.Failure(ErrorCodes.TokenExpired, "Refresh token không hợp lệ hoặc đã hết hạn.");

        var user = await userRepo.GetByIdWithProfileAsync(userId.Value, ct);
        if (user is null || user.Status != UserStatus.Active)
            return ServiceResult<AuthResponse>.Failure(ErrorCodes.AccountInactive, "Tài khoản không còn hoạt động.");

        return ServiceResult<AuthResponse>.Success(await BuildAuthResponseAsync(user, null, ct));
    }

    // -------------------------------------------------------------------------
    // Logout
    // -------------------------------------------------------------------------
    public Task<ServiceResult> LogoutAsync(long userId, string refreshToken, CancellationToken ct = default)
    {
        // Revoke token: với thiết kế hiện tại dùng JWT stateless,
        // production nên dùng Redis blacklist hoặc bảng refresh_tokens.
        // Placeholder để frontend có endpoint rõ ràng.
        jwtService.RevokeRefreshToken(refreshToken);
        return Task.FromResult(ServiceResult.Success());
    }

    // -------------------------------------------------------------------------
    // Helper
    // -------------------------------------------------------------------------
    private async Task<AuthResponse> BuildAuthResponseAsync(
        Domain.Entities.User user, string? deviceInfo, CancellationToken ct)
    {
        // Eager load role nếu chưa có
        if (user.Role is null)
            user = await userRepo.GetByIdWithProfileAsync(user.Id, ct) ?? user;

        var (accessToken, expiresAt) = jwtService.GenerateAccessToken(user);
        var refreshToken = jwtService.GenerateRefreshToken(user.Id, deviceInfo);

        return new AuthResponse
        {
            AccessToken          = accessToken,
            RefreshToken         = refreshToken,
            AccessTokenExpiresAt = new DateTimeOffset(expiresAt).ToUnixTimeSeconds(),
            User                 = UserMapper.ToTokenInfo(user),
        };
    }
}
