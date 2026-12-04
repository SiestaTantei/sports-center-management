using Google.Apis.Auth;
using Microsoft.Extensions.Configuration;
using SportsCenterManagement.Application.Services.Interfaces;

namespace SportsCenterManagement.Infrastructure.Security;

public sealed class GoogleAuthService(IConfiguration config) : IGoogleAuthService
{
    private readonly string _clientId = config["Google:ClientId"]
        ?? throw new InvalidOperationException("Google:ClientId is not configured.");

    public async Task<GoogleUserInfo?> VerifyIdTokenAsync(string idToken, CancellationToken ct = default)
    {
        try
        {
            var settings = new GoogleJsonWebSignature.ValidationSettings
            {
                Audience = [_clientId],
            };

            var payload = await GoogleJsonWebSignature.ValidateAsync(idToken, settings);

            return new GoogleUserInfo
            {
                GoogleId      = payload.Subject,
                Email         = payload.Email,
                FullName      = payload.Name,
                AvatarUrl     = payload.Picture,
                EmailVerified = payload.EmailVerified,
            };
        }
        catch (InvalidJwtException)
        {
            return null;
        }
    }
}
