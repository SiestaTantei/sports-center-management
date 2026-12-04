using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Auth.Requests;
using SportsCenterManagement.Application.DTOs.Auth.Responses;
using SportsCenterManagement.Application.Mappers;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Application.Services.Implementations;

public sealed class AuthService(
    IUserRepository    userRepo,
    IJwtService        jwtService,
    IPasswordHasher    passwordHasher,
    IGoogleAuthService googleAuthService) : IAuthService
{
    // -------------------------------------------------------------------------
    // Register (email + password)
    // -------------------------------------------------------------------------
    public async Task<ServiceResult<AuthResponse>> RegisterAsync(
        RegisterRequest request, CancellationToken ct = default)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        if (await userRepo.ExistsByEmailAsync(email, ct))
            return ServiceResult<AuthResponse>.Failure(
                ErrorCodes.EmailTaken, "Email đã được sử dụng.");

        string phone;
        if (!string.IsNullOrWhiteSpace(request.Phone))
        {
            phone = request.Phone.Trim();
            if (await userRepo.ExistsByPhoneAsync(phone, ct))
                return ServiceResult<AuthResponse>.Failure(
                    ErrorCodes.PhoneTaken, "Số điện thoại đã được sử dụng.");
        }
        else
        {
            phone = $"REG_{Guid.NewGuid().ToString("N")[..10]}";
        }

        var now = DateTimeOffset.UtcNow;
        var user = new User
        {
            RoleId       = 4, // MEMBER
            Phone        = phone,
            Email        = email,
            PasswordHash = passwordHasher.Hash(request.Password),
            FullName     = request.FullName.Trim(),
            Gender       = request.Gender,
            DateOfBirth  = request.DateOfBirth,
            Status       = UserStatus.Active,
            CreatedAt    = now,
            UpdatedAt    = now,
        };
        user.MemberProfile = new MemberProfile
        {
            MemberCode = GenerateMemberCode(),
            UpdatedAt  = now,
        };

        await userRepo.AddAsync(user, ct);
        await userRepo.SaveChangesAsync(ct);

        user = await userRepo.GetByIdWithProfileAsync(user.Id, ct) ?? user;
        return ServiceResult<AuthResponse>.Success(await BuildAuthResponseAsync(user, request.DeviceInfo, ct));
    }

    // -------------------------------------------------------------------------
    // Login (email + password)
    // -------------------------------------------------------------------------
    public async Task<ServiceResult<AuthResponse>> LoginAsync(
        LoginRequest request, CancellationToken ct = default)
    {
        var user = await userRepo.GetByEmailAsync(request.Email.Trim(), ct);
        if (user is null || string.IsNullOrEmpty(user.PasswordHash)
            || !passwordHasher.Verify(request.Password, user.PasswordHash))
            return ServiceResult<AuthResponse>.Failure(
                ErrorCodes.InvalidCredentials, "Email hoặc mật khẩu không đúng.");

        return user.Status switch
        {
            UserStatus.Locked   => ServiceResult<AuthResponse>.Failure(ErrorCodes.AccountLocked,   "Tài khoản đã bị khoá."),
            UserStatus.Inactive => ServiceResult<AuthResponse>.Failure(ErrorCodes.AccountInactive, "Tài khoản đã bị vô hiệu hoá."),
            _                   => ServiceResult<AuthResponse>.Success(await BuildAuthResponseAsync(user, request.DeviceInfo, ct)),
        };
    }

    // -------------------------------------------------------------------------
    // Login with Google ID token
    // -------------------------------------------------------------------------
    public async Task<ServiceResult<AuthResponse>> LoginWithGoogleAsync(
        GoogleLoginRequest request, CancellationToken ct = default)
    {
        // 1. Verify ID token với Google
        var googleUser = await googleAuthService.VerifyIdTokenAsync(request.IdToken, ct);
        if (googleUser is null)
            return ServiceResult<AuthResponse>.Failure(
                ErrorCodes.InvalidCredentials, "Google ID token không hợp lệ hoặc đã hết hạn.");

        if (!googleUser.EmailVerified)
            return ServiceResult<AuthResponse>.Failure(
                ErrorCodes.InvalidCredentials, "Email Google chưa được xác minh.");

        // 2. Tìm user theo GoogleId
        var user = await userRepo.GetByGoogleIdAsync(googleUser.GoogleId, ct);

        // 3. Nếu chưa có, tìm theo email (tài khoản đã tạo thủ công)
        if (user is null && !string.IsNullOrEmpty(googleUser.Email))
        {
            user = await userRepo.GetByEmailAsync(googleUser.Email, ct);
            if (user is not null)
            {
                // Liên kết Google vào tài khoản có sẵn
                user.GoogleId  = googleUser.GoogleId;
                user.AvatarUrl ??= googleUser.AvatarUrl;
                user.UpdatedAt = DateTimeOffset.UtcNow;
                userRepo.Update(user);
                await userRepo.SaveChangesAsync(ct);
            }
        }

        // 4. Nếu vẫn chưa có, tự động tạo tài khoản MEMBER mới
        if (user is null)
        {
            var now = DateTimeOffset.UtcNow;
            user = new User
            {
                RoleId       = 4, // MEMBER
                Phone        = $"GG_{googleUser.GoogleId[..10]}", // placeholder, chưa có SĐT
                Email        = googleUser.Email,
                PasswordHash = passwordHasher.Hash(Guid.NewGuid().ToString()), // random, không dùng được
                FullName     = googleUser.FullName ?? googleUser.Email ?? "Google User",
                AvatarUrl    = googleUser.AvatarUrl,
                GoogleId     = googleUser.GoogleId,
                Status       = UserStatus.Active,
                CreatedAt    = now,
                UpdatedAt    = now,
            };
            user.MemberProfile = new MemberProfile
            {
                MemberCode = GenerateMemberCode(),
                UpdatedAt  = now,
            };
            await userRepo.AddAsync(user, ct);
            await userRepo.SaveChangesAsync(ct);
            user = await userRepo.GetByIdWithProfileAsync(user.Id, ct) ?? user;
        }

        // 5. Kiểm tra trạng thái
        return user.Status switch
        {
            UserStatus.Locked   => ServiceResult<AuthResponse>.Failure(ErrorCodes.AccountLocked,   "Tài khoản đã bị khoá."),
            UserStatus.Inactive => ServiceResult<AuthResponse>.Failure(ErrorCodes.AccountInactive, "Tài khoản đã bị vô hiệu hoá."),
            _                   => ServiceResult<AuthResponse>.Success(await BuildAuthResponseAsync(user, request.DeviceInfo, ct)),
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
        jwtService.RevokeRefreshToken(refreshToken);
        return Task.FromResult(ServiceResult.Success());
    }

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------
    private async Task<AuthResponse> BuildAuthResponseAsync(
        User user, string? deviceInfo, CancellationToken ct)
    {
        if (user.Role is null)
            user = await userRepo.GetByIdWithProfileAsync(user.Id, ct) ?? user;

        var (accessToken, expiresAt) = jwtService.GenerateAccessToken(user);
        var refreshToken             = jwtService.GenerateRefreshToken(user.Id, deviceInfo);

        return new AuthResponse
        {
            AccessToken          = accessToken,
            RefreshToken         = refreshToken,
            AccessTokenExpiresAt = new DateTimeOffset(expiresAt).ToUnixTimeSeconds(),
            User                 = UserMapper.ToTokenInfo(user),
        };
    }

    private static string GenerateMemberCode()
    {
        var ts     = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString()[^6..];
        var random = new Random().Next(100, 999);
        return $"MEM{ts}{random}";
    }
}
