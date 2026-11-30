using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Application.Services.Interfaces;

public interface IJwtService
{
    /// <summary>Tạo access token JWT. Trả về (token, expiry DateTime UTC).</summary>
    (string Token, DateTime ExpiresAt) GenerateAccessToken(User user);

    /// <summary>Tạo refresh token (JWT hoặc opaque string tuỳ impl).</summary>
    string GenerateRefreshToken(long userId, string? deviceInfo = null);

    /// <summary>Validate refresh token và trả userId. Null nếu không hợp lệ.</summary>
    long? ValidateRefreshToken(string refreshToken);

    /// <summary>Revoke refresh token (blacklist / delete từ DB).</summary>
    void RevokeRefreshToken(string refreshToken);
}
