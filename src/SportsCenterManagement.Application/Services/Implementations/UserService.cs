using SportsCenterManagement.Application.DTOs.Payments.Queries;
using SportsCenterManagement.Application.DTOs.Bookings.Requests;
using SportsCenterManagement.Application.DTOs.Bookings.Queries;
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
    IUserRepository         userRepo,
    IPasswordHasher         passwordHasher,
    IAuditLogRepository     auditLogRepo,
    IClassSessionRepository sessionRepo,
    IClassRepository        classRepo,
    IBookingService?        bookingService = null,
    IPaymentService?        paymentService = null) : IUserService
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

        var responses = items.Select(UserMapper.ToListItemResponse).ToList();
        return ServiceResult<PagedResult<UserResponse>>.Success(
            PagedResult<UserResponse>.From(responses, total, query.Page, query.PageSize));
    }

    // -------------------------------------------------------------------------
    // CREATE (by staff)
    // -------------------------------------------------------------------------
    public async Task<ServiceResult<UserResponse>> CreateAsync(
        CreateUserRequest request, long createdBy, string actorRoleCode, CancellationToken ct = default)
    {
        // Lễ tân chỉ được mở tài khoản hội viên; tài khoản nhân sự (COACH / RECEPTIONIST /
        // CENTER_MANAGER) chỉ Quản lý trung tâm được tạo.
        if (actorRoleCode is not RoleCodes.CenterManager && request.RoleCode != RoleCodes.Member)
            return ServiceResult<UserResponse>.Failure(ErrorCodes.Forbidden,
                "Chỉ Quản lý trung tâm được tạo tài khoản nhân sự.");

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
                             request.FullName, request.Gender, request.DateOfBirth, createdBy);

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
                             request.FullName, request.Gender, request.DateOfBirth, createdBy);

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
        long userId, UpdateUserRequest request, string? actorRoleCode = null, CancellationToken ct = default)
    {
        var user = await userRepo.GetByIdWithProfileAsync(userId, ct);
        if (user is null)
            return ServiceResult<UserResponse>.Failure(ErrorCodes.UserNotFound, "Không tìm thấy người dùng.");

        // Lễ tân chỉ sửa được thông tin hội viên, không sửa tài khoản nhân sự.
        if (actorRoleCode == RoleCodes.Receptionist && user.RoleId != MemberRoleId)
            return ServiceResult<UserResponse>.Failure(ErrorCodes.Forbidden,
                "Lễ tân chỉ được sửa thông tin hội viên.");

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
    public async Task<ServiceResult> DeactivateAsync(
        long userId, long actorId, bool confirmUpcomingSessions = false, CancellationToken ct = default)
    {
        if (userId == actorId)
            return ServiceResult.Failure(ErrorCodes.Forbidden, "Không thể tự vô hiệu hoá tài khoản của chính mình.");

        var user = await userRepo.GetByIdWithProfileAsync(userId, ct);
        if (user is null)
            return ServiceResult.Failure(ErrorCodes.UserNotFound, "Không tìm thấy người dùng.");

        if (user.Status == UserStatus.Inactive)
            return ServiceResult.Failure(ErrorCodes.Conflict, "Tài khoản đã ở trạng thái vô hiệu hoá.");

        if (ManagerAccountGuard.CheckStatusChange(user, actorId) is { } managerBlocked)
            return ServiceResult.Failure(ErrorCodes.Forbidden, managerBlocked);

        if (user.RoleId == CoachRoleId
            && await CoachScheduleGuard.CheckAsync(user.Id, user.FullName, confirmUpcomingSessions, sessionRepo, classRepo, ct) is { } blocked)
            return ServiceResult.Failure(ErrorCodes.CoachHasUpcomingSessions, blocked);

        var oldStatus  = user.Status;
        user.Status    = UserStatus.Inactive;
        user.UpdatedAt = DateTimeOffset.UtcNow;

        userRepo.Update(user);
        await userRepo.SaveChangesAsync(ct);

        await auditLogRepo.LogAsync(actorId, "DEACTIVATE_USER", "User", userId.ToString(),
            oldValues: JsonSerializer.Serialize(new { Status = oldStatus }),
            newValues: JsonSerializer.Serialize(new { Status = UserStatus.Inactive }),
            ct: ct);

        if (user.RoleId == MemberRoleId)
            await ReleaseMemberHoldsAsync(user.Id, actorId, "Tài khoản hội viên bị vô hiệu hoá.", ct);

        return ServiceResult.Success();
    }

    // -------------------------------------------------------------------------
    // UPDATE STATUS (CENTER_MANAGER) — kích hoạt lại / vô hiệu hoá / khoá
    // -------------------------------------------------------------------------
    public async Task<ServiceResult<UserResponse>> UpdateStatusAsync(
        long userId, UpdateUserStatusRequest request, long actorId, CancellationToken ct = default)
    {
        if (userId == actorId)
            return ServiceResult<UserResponse>.Failure(ErrorCodes.Forbidden,
                "Không thể tự đổi trạng thái tài khoản của chính mình.");

        var user = await userRepo.GetByIdWithProfileAsync(userId, ct);
        if (user is null)
            return ServiceResult<UserResponse>.Failure(ErrorCodes.UserNotFound, "Không tìm thấy người dùng.");

        if (user.Status == request.Status)
            return ServiceResult<UserResponse>.Failure(ErrorCodes.Conflict,
                "Tài khoản đã ở trạng thái này rồi.");

        if (request.Status != UserStatus.Active && ManagerAccountGuard.CheckStatusChange(user, actorId) is { } managerBlocked)
            return ServiceResult<UserResponse>.Failure(ErrorCodes.Forbidden, managerBlocked);

        if (user.RoleId == CoachRoleId && request.Status != UserStatus.Active
            && await CoachScheduleGuard.CheckAsync(user.Id, user.FullName, request.ConfirmUpcomingSessions, sessionRepo, classRepo, ct) is { } blocked)
            return ServiceResult<UserResponse>.Failure(ErrorCodes.CoachHasUpcomingSessions, blocked);

        var oldStatus  = user.Status;
        user.Status    = request.Status;
        user.UpdatedAt = DateTimeOffset.UtcNow;

        userRepo.Update(user);
        await userRepo.SaveChangesAsync(ct);

        // Khi tài khoản không còn ACTIVE, AuthService.Refresh sẽ từ chối cấp token mới
        // ⇒ người dùng bị đăng xuất khi access token hiện tại hết hạn.
        await auditLogRepo.LogAsync(actorId, "UPDATE_USER_STATUS", "User", userId.ToString(),
            oldValues: JsonSerializer.Serialize(new { Status = oldStatus }),
            newValues: JsonSerializer.Serialize(new { request.Status, request.Reason }),
            ct: ct);

        if (user.RoleId == MemberRoleId && request.Status != UserStatus.Active)
            await ReleaseMemberHoldsAsync(user.Id, actorId,
                request.Status == UserStatus.Locked ? "Tài khoản hội viên bị khoá." : "Tài khoản hội viên bị vô hiệu hoá.", ct);

        return ServiceResult<UserResponse>.Success(UserMapper.ToResponse(user));
    }

    // -------------------------------------------------------------------------
    // UPDATE coach profile (CENTER_MANAGER)
    // -------------------------------------------------------------------------
    public async Task<ServiceResult<UserResponse>> UpdateCoachProfileAsync(
        long userId, UpdateCoachProfileRequest request, long actorId, CancellationToken ct = default)
    {
        var user = await userRepo.GetByIdWithProfileAsync(userId, ct);
        if (user is null)
            return ServiceResult<UserResponse>.Failure(ErrorCodes.UserNotFound, "Không tìm thấy người dùng.");

        if (user.RoleId != CoachRoleId)
            return ServiceResult<UserResponse>.Failure(ErrorCodes.UserRoleMismatch,
                "Người dùng không phải huấn luyện viên.");

        var now = DateTimeOffset.UtcNow;
        // Dữ liệu cũ có thể thiếu hồ sơ HLV ⇒ tạo mới thay vì báo lỗi.
        var cp = user.CoachProfile ??= new CoachProfile { UserId = user.Id, Specialties = "[]" };

        if (request.Bio is not null)            cp.Bio            = NullIfBlank(request.Bio);
        if (request.Certifications is not null) cp.Certifications = NullIfBlank(request.Certifications);
        if (request.ExperienceYears.HasValue)   cp.ExperienceYears = request.ExperienceYears.Value;
        if (request.Specialties is not null)
        {
            var list = request.Specialties
                .Select(s => s.Trim())
                .Where(s => s.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (list.Any(s => s.Length > 50))
                return ServiceResult<UserResponse>.Failure(ErrorCodes.ValidationError,
                    "Mỗi chuyên môn tối đa 50 ký tự.");
            cp.Specialties = JsonSerializer.Serialize(list);
        }

        cp.UpdatedAt   = now;
        user.UpdatedAt = now;

        userRepo.Update(user);
        await userRepo.SaveChangesAsync(ct);

        await auditLogRepo.LogAsync(actorId, "UPDATE_COACH_PROFILE", "User", userId.ToString(),
            newValues: JsonSerializer.Serialize(new { cp.Specialties, cp.ExperienceYears }),
            ct: ct);

        return ServiceResult<UserResponse>.Success(UserMapper.ToResponse(user));
    }

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------
    private const short CoachRoleId  = 3;
    private const short MemberRoleId = 4;

    /// <summary>
    /// Hội viên bị khoá / vô hiệu hoá ⇒ trả chỗ các buổi đã đặt sắp tới (hoàn lượt) và huỷ các đơn chờ thanh toán
    /// (khoá luôn mã QR) để không còn giữ chỗ lớp hay nhận tiền cho tài khoản không dùng được.
    /// Dùng lại đúng luồng huỷ đặt chỗ / huỷ đơn (khoá dòng, hoàn lượt, kiểm tra cổng trước khi huỷ).
    /// </summary>
    private async Task ReleaseMemberHoldsAsync(long memberId, long actorId, string reason, CancellationToken ct)
    {
        if (bookingService is not null)
        {
            var booked = await bookingService.GetPagedAsync(
                new BookingFilterQuery { MemberId = memberId, Status = BookingStatus.Booked, PageSize = 100 }, ct);
            foreach (var b in booked.Data?.Items.Where(b => b.SessionStartTime > DateTimeOffset.UtcNow) ?? [])
                await bookingService.CancelBookingAsync(b.BookingId, new CancelBookingRequest { CancelReason = reason },
                    actorId, RoleCodes.CenterManager, ct);
        }

        if (paymentService is not null)
        {
            var pending = await paymentService.GetPagedAsync(
                new PaymentFilterQuery { MemberId = memberId, Status = PaymentStatus.Pending, PageSize = 100 }, ct);
            foreach (var p in pending.Data?.Items ?? [])
                await paymentService.CancelPendingAsync(p.PaymentId, actorId, RoleCodes.CenterManager, ct);
        }
    }

    private static string? NullIfBlank(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private User BuildUser(short roleId, string phone, string? email, string password,
        string fullName, string? gender, DateOnly? dob, long? createdBy = null)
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
            CreatedBy    = createdBy,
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
