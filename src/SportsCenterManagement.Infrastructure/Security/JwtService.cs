using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Infrastructure.Security;

public sealed class JwtService(IConfiguration config) : IJwtService
{
    private readonly string _key      = config["Jwt:Key"]      ?? throw new InvalidOperationException("Jwt:Key missing.");
    private readonly string _issuer   = config["Jwt:Issuer"]   ?? "SportsCenterManagement.API";
    private readonly string _audience = config["Jwt:Audience"] ?? "SportsCenterManagement.Client";
    private readonly int _expiryMin   = int.TryParse(config["Jwt:ExpiryMinutes"], out var m) ? m : 60;
    private readonly int _refreshDays = int.TryParse(config["Jwt:RefreshTokenDays"], out var d) ? d : 30;

    public (string Token, DateTime ExpiresAt) GenerateAccessToken(User user)
    {
        var expiresAt = DateTime.UtcNow.AddMinutes(_expiryMin);
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_key)),
            SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub,  user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Jti,  Guid.NewGuid().ToString()),
            new Claim(ClaimTypes.Role,              user.Role?.Code ?? string.Empty),
            new Claim("phone",                      user.Phone),
        };

        var token = new JwtSecurityToken(
            issuer:             _issuer,
            audience:           _audience,
            claims:             claims,
            expires:            expiresAt,
            signingCredentials: credentials);

        return (new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }

    public string GenerateRefreshToken(long userId, string? deviceInfo = null)
    {
        var expiresAt = DateTime.UtcNow.AddDays(_refreshDays);
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_key)),
            SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new Claim("type", "refresh"),
            new Claim("device", deviceInfo ?? string.Empty),
        };

        var token = new JwtSecurityToken(
            issuer:             _issuer,
            audience:           _audience,
            claims:             claims,
            expires:            expiresAt,
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public long? ValidateRefreshToken(string refreshToken)
    {
        try
        {
            var handler    = new JwtSecurityTokenHandler();
            var parameters = new TokenValidationParameters
            {
                ValidateIssuer           = true,
                ValidateAudience         = true,
                ValidateLifetime         = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer              = _issuer,
                ValidAudience            = _audience,
                IssuerSigningKey         = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_key)),
                ClockSkew                = TimeSpan.Zero,
            };
            var principal = handler.ValidateToken(refreshToken, parameters, out _);
            var typeClaim = principal.FindFirstValue("type");
            if (typeClaim != "refresh") return null;

            var sub = principal.FindFirstValue(JwtRegisteredClaimNames.Sub);
            return long.TryParse(sub, out var userId) ? userId : null;
        }
        catch
        {
            return null;
        }
    }

    public void RevokeRefreshToken(string refreshToken)
    {
        // TODO: Tuần 2 — lưu vào Redis blacklist hoặc bảng refresh_token_revocations
        // Hiện tại stateless — client xoá token phía local là đủ cho MVP.
    }
}
