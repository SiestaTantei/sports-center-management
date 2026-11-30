using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Auth.Requests;
using SportsCenterManagement.Application.DTOs.Auth.Responses;

namespace SportsCenterManagement.Application.Services.Interfaces;

public interface IAuthService
{
    Task<ServiceResult<AuthResponse>> RegisterAsync(RegisterRequest request, CancellationToken ct = default);
    Task<ServiceResult<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken ct = default);
    Task<ServiceResult<AuthResponse>> LoginWithGoogleAsync(GoogleLoginRequest request, CancellationToken ct = default);
    Task<ServiceResult<AuthResponse>> RefreshAsync(RefreshTokenRequest request, CancellationToken ct = default);
    Task<ServiceResult>               LogoutAsync(long userId, string refreshToken, CancellationToken ct = default);
}
