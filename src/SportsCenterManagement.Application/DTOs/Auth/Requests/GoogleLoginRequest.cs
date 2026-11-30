using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Auth.Requests;

/// <summary>
/// FE dùng Google Sign-In SDK để lấy id_token, sau đó gửi lên BE để verify và nhận JWT.
/// </summary>
public sealed class GoogleLoginRequest
{
    /// <summary>Google ID token từ Google Sign-In SDK (không phải access token).</summary>
    [Required]
    public string IdToken { get; init; } = default!;

    /// <summary>Thông tin thiết bị để gắn vào refresh token (tuỳ chọn).</summary>
    [MaxLength(512)]
    public string? DeviceInfo { get; init; }
}
