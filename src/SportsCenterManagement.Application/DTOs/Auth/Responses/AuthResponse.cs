namespace SportsCenterManagement.Application.DTOs.Auth.Responses;

/// <summary>
/// Response sau login thành công.
/// KHÔNG chứa entity — chỉ data cần thiết cho client.
/// </summary>
public sealed class AuthResponse
{
    public string AccessToken { get; init; } = default!;
    public string RefreshToken { get; init; } = default!;
    public long AccessTokenExpiresAt { get; init; }  // Unix timestamp (seconds)
    public UserTokenInfo User { get; init; } = default!;
}

public sealed class UserTokenInfo
{
    public long UserId { get; init; }
    public string FullName { get; init; } = default!;
    public string Phone { get; init; } = default!;
    public string? Email { get; init; }
    public string RoleCode { get; init; } = default!;  // CENTER_MANAGER | COACH | MEMBER | RECEPTIONIST
    public string? AvatarUrl { get; init; }
}
