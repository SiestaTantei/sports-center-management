using System.Text.Json;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Users.Queries;
using SportsCenterManagement.Application.DTOs.Users.Requests;
using SportsCenterManagement.Application.DTOs.Users.Responses;
using SportsCenterManagement.Application.Mappers;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Application.Services.Implementations;

public sealed class UserService(
    IUserRepository     userRepo,
    IPasswordHasher     passwordHasher,
    IAuditLogRepository auditLogRepo) : IUserService
{
    // -------------------------------------------------------------------------
    // GET BY ID
    // -------------------------------------------------------------------------
    public async Task<ServiceResult<UserResponse>> GetByIdAsync(long userId, CancellationToken ct = default)
    {
        var user = await userRepo.GetByIdWithProfileAsync(userId, ct);
        return user is null
            ? ServiceResult<UserResponse>.Failure(ErrorCodes.UserNotFound, "Không tìm thấy người dùng.")
            : ServiceResult<UserResponse>.Success(UserMapper.ToResponse(user));
    }

    // -------------------------------------------------------------------------
    // GET PAGED
    // -------------------------------------------------------------------------
    public async Task<ServiceResult<PagedResult<UserResponse>>> GetPagedAsync(
        UserFilterQuery query, CancellationToken ct = default)
    {
        short? roleId = query.RoleId ?? query.RoleCode switch
        {
            RoleCodes.CenterManager => 1,
            RoleCodes.Receptionist  => 2,
            RoleCodes.Coach         => 3,
            RoleCodes.Member        => 4,
            _                       => null,
        };

        var (items, total) = await userRepo.GetPagedAsync(
            query.Keyword, roleId, query.Status, query.Page, query.PageSize, ct);

        var responses = items.Select(UserMapper.ToResponse).ToList();
        return ServiceResult<PagedResult<UserResponse>>.Success(
            PagedResult<UserResponse>.From(responses, total, query.Page, query.PageSize));
    }

    // -------------------------------------------------------------------------
    // CREATE (by staff)
    // -------------------------------------------------------------------------
    public async Task<ServiceResult<UserResponse>> CreateAsync(
        CreateUserRequest request, long createdBy, CancellationToken ct = default)
    {
        if (await userRepo.ExistsByPhoneAsync(request.Phone.Trim(), ct))
            return ServiceResult<UserResponse>.Failure(ErrorCodes.PhoneTaken, "Số điện thoại đã được sử dụng.");

        if (!string.IsNullOrWhiteSpace(request.Email) &&
            await userRepo.ExistsByEmailAsync(request.Email.Trim(), ct))
            return ServiceResult<UserResponse>.Failure(ErrorCodes.EmailTaken, "Email đã được sử dụng.");

        short roleId = request.RoleCode switch
        {
            RoleCodes.CenterManager => 1,
            RoleCodes.Receptionist  => 2,
            RoleCodes.Coach         => 3,
            RoleCodes.Member        => 4,
            _ => throw new ArgumentOutOfRangeException(nameof(request.RoleCode)),
        };

        var user = BuildUser(roleId, request.Phone, request.Email, request.Password,
                             request.FullName, request.Gender, request.DateOfBirth);

        if (request.RoleCode == RoleCodes.Member)
            user.MemberProfile = new MemberProfile { MemberCode = GenerateMemberCode(), UpdatedAt = user.CreatedAt };
        else if (request.RoleCode == RoleCodes.Coach)
            user.CoachProfile = new CoachProfile { ExperienceYears = 0, UpdatedAt = user.CreatedAt };

        await userRepo.AddAsync(user, ct);
        await userRepo.SaveChangesAsync(ct);

        var created = await userRepo.GetByIdWithProfileAsync(user.Id, ct);

        await auditLogRepo.LogAsync(createdBy, "CREATE_USER", "User", user.Id.ToString(),
            newValues: JsonSerializer.Serialize(new { user.Phone, user.FullName, RoleCode = request.RoleCode }),
            ct: ct);

        return ServiceResult<UserResponse>.Success(UserMapper.ToResponse(created!));
    }

    // -------------------------------------------------------------------------
    // CREATE WALK-IN MEMBER (by receptionist / staff at counter)
    // -------------------------------------------------------------------------
    public async Task<ServiceResult<UserResponse>> CreateWalkInMemberAsync(
        CreateWalkInMemberRequest request, long createdBy, CancellationToken ct = default)
    {
        if (await userRepo.ExistsByPhoneAsync(request.Phone.Trim(), ct))
            return ServiceResult<UserResponse>.Failure(ErrorCodes.PhoneTaken, "Số điện thoại đã được sử dụng.");

        if (!string.IsNullOrWhiteSpace(request.Email) &&
            await userRepo.ExistsByEmailAsync(request.Email.Trim(), ct))
            return ServiceResult<UserResponse>.Failure(ErrorCodes.EmailTaken, "Email đã được sử dụng.");

        var password = string.IsNullOrWhiteSpace(request.Password) ? "Password@123" : request.Password;
        var user = BuildUser(4, request.Phone, request.Email, password,
                             request.FullName, request.Gender, request.DateOfBirth);

        user.MemberProfile = new MemberProfile
        {
            MemberCode       = GenerateMemberCode(),
            FitnessGoal      = string.IsNullOrWhiteSpace(request.FitnessGoal) ? "GENERAL_FITNESS" : request.FitnessGoal,
            EmergencyContact = request.EmergencyContact?.Trim(),
            MedicalNotes     = request.MedicalNotes?.Trim(),
            UpdatedAt        = user.CreatedAt,
        };

        await userRepo.AddAsync(user, ct);
        await userRepo.SaveChangesAsync(ct);

        var created = await userRepo.GetByIdWithProfileAsync(user.Id, ct);

        await auditLogRepo.LogAsync(createdBy, "CREATE_WALKIN_MEMBER", "User", user.Id.ToString(),
            newValues: JsonSerializer.Serialize(new
            {
                user.Phone,
                user.FullName,
                MemberCode = user.MemberProfile.MemberCode,
            }),
            ct: ct);

        return ServiceResult<UserResponse>.Success(UserMapper.ToResponse(created!));
    }

    // -------------------------------------------------------------------------
    // REGISTER (self — MEMBER only)
    // -------------------------------------------------------------------------
    public async Task<ServiceResult<UserResponse>> RegisterMemberAsync(
        RegisterMemberRequest request, CancellationToken ct = default)
    {
        if (await userRepo.ExistsByPhoneAsync(request.Phone.Trim(), ct))
            return ServiceResult<UserResponse>.Failure(ErrorCodes.PhoneTaken, "Số điện thoại đã được sử dụng.");

        if (!string.IsNullOrWhiteSpace(request.Email) &&
            await userRepo.ExistsByEmailAsync(request.Email.Trim(), ct))
            return ServiceResult<UserResponse>.Failure(ErrorCodes.EmailTaken, "Email đã được sử dụng.");

        // roleId = 4 (MEMBER)
        var user = BuildUser(4, request.Phone, request.Email, request.Password,
                             request.FullName, request.Gender, request.DateOfBirth);
        user.MemberProfile = new MemberProfile { MemberCode = GenerateMemberCode(), UpdatedAt = user.CreatedAt };

        await userRepo.AddAsync(user, ct);
        await userRepo.SaveChangesAsync(ct);

        var created = await userRepo.GetByIdWithProfileAsync(user.Id, ct);
        return ServiceResult<UserResponse>.Success(UserMapper.ToResponse(created!));
    }

    // -------------------------------------------------------------------------
    // UPDATE basic info
    // -------------------------------------------------------------------------
    public async Task<ServiceResult<UserResponse>> UpdateAsync(
        long userId, UpdateUserRequest request, CancellationToken ct = default)
    {
        var user = await userRepo.GetByIdWithProfileAsync(userId, ct);
        if (user is null)
            return ServiceResult<UserResponse>.Failure(ErrorCodes.UserNotFound, "Không tìm thấy người dùng.");

        if (!string.IsNullOrWhiteSpace(request.Email))
        {
            var normalized = request.Email.Trim().ToLowerInvariant();
            if (user.Email != normalized && await userRepo.ExistsByEmailAsync(normalized, ct))
                return ServiceResult<UserResponse>.Failure(ErrorCodes.EmailTaken, "Email đã được sử dụng.");
            user.Email = normalized;
        }

        if (!string.IsNullOrWhiteSpace(request.FullName))  user.FullName   = request.FullName.Trim();
        if (request.Gender is not null)                     user.Gender     = request.Gender;
        if (request.DateOfBirth.HasValue)                   user.DateOfBirth = request.DateOfBirth;
        if (request.AvatarUrl is not null)                  user.AvatarUrl  = request.AvatarUrl;

        user.UpdatedAt = DateTimeOffset.UtcNow;
        userRepo.Update(user);
        await userRepo.SaveChangesAsync(ct);

        return ServiceResult<UserResponse>.Success(UserMapper.ToResponse(user));
    }

    // -------------------------------------------------------------------------
    // UPDATE member profile
    // -------------------------------------------------------------------------
    public async Task<ServiceResult<UserResponse>> UpdateMemberProfileAsync(
        long userId, UpdateMemberProfileRequest request, CancellationToken ct = default)
    {
        var user = await userRepo.GetByIdWithProfileAsync(userId, ct);
        if (user is null)
            return ServiceResult<UserResponse>.Failure(ErrorCodes.UserNotFound, "Không tìm thấy người dùng.");

        if (user.MemberProfile is null)
            return ServiceResult<UserResponse>.Failure(ErrorCodes.Forbidden, "Người dùng không phải học viên.");

        var mp = user.MemberProfile;
        if (request.FitnessGoal     is not null) mp.FitnessGoal     = request.FitnessGoal;
        if (request.ExperienceLevel is not null) mp.ExperienceLevel = request.ExperienceLevel;
        if (request.HeightCm.HasValue)           mp.HeightCm        = request.HeightCm;
        if (request.WeightKg.HasValue)           mp.WeightKg        = request.WeightKg;
        if (request.MedicalNotes    is not null) mp.MedicalNotes    = request.MedicalNotes;
        if (request.EmergencyContact is not null) mp.EmergencyContact = request.EmergencyContact;

        mp.UpdatedAt   = DateTimeOffset.UtcNow;
        user.UpdatedAt = DateTimeOffset.UtcNow;

        userRepo.Update(user);
        await userRepo.SaveChangesAsync(ct);

        return ServiceResult<UserResponse>.Success(UserMapper.ToResponse(user));
    }

    // -------------------------------------------------------------------------
    // CHANGE PASSWORD
    // -------------------------------------------------------------------------
    public async Task<ServiceResult> ChangePasswordAsync(
        long userId, ChangePasswordRequest request, CancellationToken ct = default)
    {
        var user = await userRepo.GetByIdAsync(userId, ct);
        if (user is null)
            return ServiceResult.Failure(ErrorCodes.UserNotFound, "Không tìm thấy người dùng.");

        if (!passwordHasher.Verify(request.CurrentPassword, user.PasswordHash))
            return ServiceResult.Failure(ErrorCodes.InvalidCredentials, "Mật khẩu hiện tại không đúng.");

        user.PasswordHash = passwordHasher.Hash(request.NewPassword);
        user.UpdatedAt    = DateTimeOffset.UtcNow;

        userRepo.Update(user);
        await userRepo.SaveChangesAsync(ct);

        return ServiceResult.Success();
    }

    // -------------------------------------------------------------------------
    // DEACTIVATE
    // -------------------------------------------------------------------------
    public async Task<ServiceResult> DeactivateAsync(long userId, long actorId, CancellationToken ct = default)
    {
        var user = await userRepo.GetByIdAsync(userId, ct);
        if (user is null)
            return ServiceResult.Failure(ErrorCodes.UserNotFound, "Không tìm thấy người dùng.");

        if (user.Status == UserStatus.Inactive)
            return ServiceResult.Failure(ErrorCodes.Conflict, "Tài khoản đã ở trạng thái vô hiệu hoá.");

        var oldStatus  = user.Status;
        user.Status    = UserStatus.Inactive;
        user.UpdatedAt = DateTimeOffset.UtcNow;

        userRepo.Update(user);
        await userRepo.SaveChangesAsync(ct);

        await auditLogRepo.LogAsync(actorId, "DEACTIVATE_USER", "User", userId.ToString(),
            oldValues: JsonSerializer.Serialize(new { Status = oldStatus }),
            newValues: JsonSerializer.Serialize(new { Status = UserStatus.Inactive }),
            ct: ct);

        return ServiceResult.Success();
    }

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------
    private User BuildUser(short roleId, string phone, string? email, string password,
        string fullName, string? gender, DateOnly? dob)
    {
        var now = DateTimeOffset.UtcNow;
        return new User
        {
            RoleId       = roleId,
            Phone        = phone.Trim(),
            Email        = email?.Trim().ToLowerInvariant(),
            PasswordHash = passwordHasher.Hash(password),
            FullName     = fullName.Trim(),
            Gender       = gender,
            DateOfBirth  = dob,
            Status       = UserStatus.Active,
            CreatedAt    = now,
            UpdatedAt    = now,
        };
    }

    private static string GenerateMemberCode()
    {
        var ts     = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString()[^6..];
        var random = new Random().Next(100, 999);
        return $"MEM{ts}{random}";
    }
}
