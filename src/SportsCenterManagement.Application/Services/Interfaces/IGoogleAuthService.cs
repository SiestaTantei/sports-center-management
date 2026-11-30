namespace SportsCenterManagement.Application.Services.Interfaces;

/// <summary>
/// Verify Google ID token và trả về thông tin user đã xác thực từ Google.
/// Tách riêng khỏi IJwtService để không phụ thuộc vào Google SDK ở Application layer.
/// </summary>
public interface IGoogleAuthService
{
    /// <summary>
    /// Verify Google ID token. Trả về null nếu token không hợp lệ.
    /// </summary>
    Task<GoogleUserInfo?> VerifyIdTokenAsync(string idToken, CancellationToken ct = default);
}

public sealed class GoogleUserInfo
{
    public string GoogleId { get; init; } = default!;    // "sub" claim
    public string Email { get; init; } = default!;
    public string? FullName { get; init; }
    public string? AvatarUrl { get; init; }
    public bool EmailVerified { get; init; }
}
