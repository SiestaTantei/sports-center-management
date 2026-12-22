using System.Text.Json;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.AdminUsers;
using SportsCenterManagement.Application.DTOs.Users.Responses;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Application.Services.Implementations;

/// <summary>
/// Quản lý &amp; Tạo tài khoản nội bộ (CENTER_MANAGER, COACH, RECEPTIONIST).
/// CENTER_MANAGER là vai trò cao nhất hệ thống, nắm toàn bộ quyền quản trị.
/// Phân quyền dựa thuần tuý trên role (không hardcode UserId) ⇒ mọi Quản lý mới tạo đều kế thừa đủ quyền.
/// </summary>
public sealed class AdminUserService(
    IUnitOfWork         unitOfWork,
    IUserRepository     userRepo,
    IPasswordHasher     passwordHasher,
    IAuditLogRepository auditLogRepo,
    IClassSessionRepository sessionRepo,
    IClassRepository        classRepo) : IAdminUserService
{
    private static readonly HashSet<string> AllowedInternalRoles = new(StringComparer.OrdinalIgnoreCase)
    {
        RoleCodes.CenterManager,
        RoleCodes.Coach,
        RoleCodes.Receptionist,
    };

    public async Task<ServiceResult<InternalUserResponse>> CreateInternalUserAsync(
        CreateInternalUserRequest request,
        long actorId,
        string actorRoleCode,
        CancellationToken ct = default)
    {
        // 1. Defense-in-depth RBAC: chỉ CENTER_MANAGER (403 Forbidden với role khác)
        if (!CanManageInternalUsers(actorRoleCode))
            return ServiceResult<InternalUserResponse>.Failure(
                ErrorCodes.Forbidden,
                "Chỉ Quản lý trung tâm mới có quyền tạo tài khoản nội bộ.");

        // 2. Chuẩn hoá & kiểm tra Role hợp lệ (hỗ trợ cả alias "MANAGER" -> "CENTER_MANAGER")
        var normalizedRole = NormalizeInternalRoleCode(request.Role);
        if (normalizedRole is null || !AllowedInternalRoles.Contains(normalizedRole))
            return ServiceResult<InternalUserResponse>.Failure(
                ErrorCodes.ValidationError,
                "Vai trò không hợp lệ. Chỉ cho phép tạo tài khoản nội bộ: CENTER_MANAGER (MANAGER), COACH hoặc RECEPTIONIST.");

        if (string.IsNullOrWhiteSpace(request.Email))
            return ServiceResult<InternalUserResponse>.Failure(
                ErrorCodes.ValidationError, "Tài khoản nội bộ bắt buộc phải có Email.");

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var normalizedPhone = request.Phone.Trim();

        // 3. Kiểm tra trùng Email / Số điện thoại
        if (await userRepo.ExistsByEmailAsync(normalizedEmail, ct))
            return ServiceResult<InternalUserResponse>.Failure(
                ErrorCodes.EmailTaken, $"Email '{normalizedEmail}' đã được sử dụng.");

        if (await userRepo.ExistsByPhoneAsync(normalizedPhone, ct))
            return ServiceResult<InternalUserResponse>.Failure(
                ErrorCodes.PhoneTaken, $"Số điện thoại '{normalizedPhone}' đã được sử dụng.");

        // 4. Validate chuyên môn HLV (nếu Role == COACH)
        var specialtiesJson = "[]";
        if (normalizedRole == RoleCodes.Coach && request.CoachProfile?.Specialties is not null)
        {
            var cleanedSpecialties = request.CoachProfile.Specialties
                .Select(s => s.Trim())
                .Where(s => s.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (cleanedSpecialties.Any(s => s.Length > 50))
                return ServiceResult<InternalUserResponse>.Failure(
                    ErrorCodes.ValidationError, "Mỗi chuyên môn của HLV tối đa 50 ký tự.");

            specialtiesJson = JsonSerializer.Serialize(cleanedSpecialties);
        }

        // 5. Lấy RoleId từ DB (fallback sang bảng mã chuẩn khi chạy unit test in-memory mock)
        var roleEntity = await userRepo.GetRoleByCodeAsync(normalizedRole, ct);
        var roleId     = roleEntity?.Id ?? FallbackRoleId(normalizedRole);

        // 6. Thực thi trong 1 Transaction nguyên tử: Users + CoachProfiles (1-1) + AuditLogs
        await using var tx = await unitOfWork.BeginTransactionAsync(ct);

        var now = DateTimeOffset.UtcNow;
        var user = new User
        {
            RoleId       = roleId,
            FullName     = request.FullName.Trim(),
            Email        = normalizedEmail,
            Phone        = normalizedPhone,
            PasswordHash = passwordHasher.Hash(request.Password),
            Gender       = request.Gender,
            DateOfBirth  = request.DateOfBirth,
            Status       = UserStatus.Active,
            CreatedBy    = actorId,
            CreatedAt    = now,
            UpdatedAt    = now,
        };

        if (normalizedRole == RoleCodes.Coach)
        {
            user.CoachProfile = new CoachProfile
            {
                Bio             = NullIfBlank(request.CoachProfile?.Bio),
                Certifications  = NullIfBlank(request.CoachProfile?.Certifications),
                ExperienceYears = request.CoachProfile?.ExperienceYears ?? 0,
                Specialties     = specialtiesJson,
                UpdatedAt       = now,
            };
        }

        await userRepo.AddAsync(user, ct);
        await unitOfWork.SaveChangesAsync(ct);

        await auditLogRepo.LogAsync(
            actorId:    actorId,
            action:     "ADMIN_CREATE_INTERNAL_USER",
            entityType: "User",
            entityId:   user.Id.ToString(),
            newValues:  JsonSerializer.Serialize(new
            {
                user.FullName,
                user.Email,
                user.Phone,
                RoleCode  = normalizedRole,
                CreatedBy = actorId,
                HasCoachProfile = user.CoachProfile is not null,
            }),
            ct: ct);

        await tx.CommitAsync(ct);

        var loaded = await userRepo.GetInternalByIdWithLineageAsync(user.Id, ct);
        if (loaded is null)
        {
            user.Role = roleEntity ?? new Role { Id = roleId, Code = normalizedRole, Name = normalizedRole };
            loaded = user;
        }

        return ServiceResult<InternalUserResponse>.Success(MapToResponse(loaded));
    }

    public async Task<ServiceResult<PagedResult<InternalUserResponse>>> GetInternalUsersPagedAsync(
        InternalUserFilterQuery query,
        string actorRoleCode,
        CancellationToken ct = default)
    {
        if (!CanManageInternalUsers(actorRoleCode))
            return ServiceResult<PagedResult<InternalUserResponse>>.Failure(
                ErrorCodes.Forbidden, "Chỉ Quản lý trung tâm mới có quyền xem danh sách tài khoản nội bộ.");

        string? normalizedRole = null;
        if (!string.IsNullOrWhiteSpace(query.Role))
        {
            normalizedRole = NormalizeInternalRoleCode(query.Role);
            if (normalizedRole is null || !AllowedInternalRoles.Contains(normalizedRole))
                return ServiceResult<PagedResult<InternalUserResponse>>.Failure(
                    ErrorCodes.ValidationError, "Bộ lọc vai trò không hợp lệ.");
        }

        var (items, total) = await userRepo.GetInternalUsersPagedAsync(
            query.Keyword, normalizedRole, query.Status, query.CreatedBy,
            query.Page, query.PageSize, ct);

        var mapped = items.Select(MapToResponse).ToList();
        return ServiceResult<PagedResult<InternalUserResponse>>.Success(
            PagedResult<InternalUserResponse>.From(mapped, total, query.Page, query.PageSize));
    }

    public async Task<ServiceResult<InternalUserResponse>> GetInternalUserByIdAsync(
        long userId,
        string actorRoleCode,
        CancellationToken ct = default)
    {
        if (!CanManageInternalUsers(actorRoleCode))
            return ServiceResult<InternalUserResponse>.Failure(
                ErrorCodes.Forbidden, "Chỉ Quản lý trung tâm mới có quyền truy cập.");

        var user = await userRepo.GetInternalByIdWithLineageAsync(userId, ct);
        return user is null
            ? ServiceResult<InternalUserResponse>.Failure(ErrorCodes.UserNotFound, "Không tìm thấy tài khoản nội bộ.")
            : ServiceResult<InternalUserResponse>.Success(MapToResponse(user));
    }

    public async Task<ServiceResult<InternalUserResponse>> UpdateInternalUserStatusAsync(
        long targetUserId,
        UpdateInternalUserStatusRequest request,
        long actorId,
        string actorRoleCode,
        CancellationToken ct = default)
    {
        if (!CanManageInternalUsers(actorRoleCode))
            return ServiceResult<InternalUserResponse>.Failure(
                ErrorCodes.Forbidden, "Chỉ Quản lý trung tâm mới có quyền khoá/mở khoá tài khoản nội bộ.");

        // Chặn tuyệt đối Quản lý tự khoá hoặc tự vô hiệu hoá chính mình
        if (targetUserId == actorId)
            return ServiceResult<InternalUserResponse>.Failure(
                ErrorCodes.Forbidden, "Không được tự khoá hoặc tự vô hiệu hoá tài khoản của chính mình.");

        var user = await userRepo.GetInternalByIdWithLineageAsync(targetUserId, ct);
        if (user is null)
            return ServiceResult<InternalUserResponse>.Failure(
                ErrorCodes.UserNotFound, "Không tìm thấy tài khoản nội bộ.");

        if (user.Status == request.Status)
            return ServiceResult<InternalUserResponse>.Failure(
                ErrorCodes.Conflict, $"Tài khoản đã ở trạng thái '{request.Status}'.");

        if (request.Status != UserStatus.Active && ManagerAccountGuard.CheckStatusChange(user, actorId) is { } managerBlocked)
            return ServiceResult<InternalUserResponse>.Failure(ErrorCodes.Forbidden, managerBlocked);

        if (user.Role?.Code == RoleCodes.Coach && request.Status != UserStatus.Active
            && await CoachScheduleGuard.CheckAsync(user.Id, user.FullName, request.ConfirmUpcomingSessions, sessionRepo, classRepo, ct) is { } blocked)
            return ServiceResult<InternalUserResponse>.Failure(ErrorCodes.CoachHasUpcomingSessions, blocked);

        var oldStatus  = user.Status;
        user.Status    = request.Status;
        user.UpdatedAt = DateTimeOffset.UtcNow;

        userRepo.Update(user);
        await unitOfWork.SaveChangesAsync(ct);

        await auditLogRepo.LogAsync(
            actorId:    actorId,
            action:     "ADMIN_UPDATE_INTERNAL_USER_STATUS",
            entityType: "User",
            entityId:   targetUserId.ToString(),
            oldValues:  JsonSerializer.Serialize(new { Status = oldStatus }),
            newValues:  JsonSerializer.Serialize(new { user.Status, request.Reason }),
            ct:         ct);

        return ServiceResult<InternalUserResponse>.Success(MapToResponse(user));
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    /// <summary>Quản lý trung tâm là vai trò cao nhất, đảm nhận toàn bộ chức năng quản trị.</summary>
    private static bool CanManageInternalUsers(string actorRoleCode) =>
        actorRoleCode is RoleCodes.CenterManager;

    private static string? NormalizeInternalRoleCode(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;
        return input.Trim().ToUpperInvariant() switch
        {
            "MANAGER" or "CENTER_MANAGER"   => RoleCodes.CenterManager,
            "COACH"                         => RoleCodes.Coach,
            "RECEPTIONIST"                  => RoleCodes.Receptionist,
            _                               => null,
        };
    }

    private static short FallbackRoleId(string roleCode) => roleCode switch
    {
        RoleCodes.CenterManager => 1,
        RoleCodes.Receptionist  => 2,
        RoleCodes.Coach         => 3,
        _                       => throw new ArgumentOutOfRangeException(nameof(roleCode)),
    };

    private static string? NullIfBlank(string? s) =>
        string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static InternalUserResponse MapToResponse(User u) => new()
    {
        UserId         = u.Id,
        FullName       = u.FullName,
        Email          = u.Email ?? string.Empty,
        Phone          = u.Phone,
        RoleCode       = u.Role?.Code ?? string.Empty,
        RoleName       = u.Role?.Name ?? u.Role?.Code ?? string.Empty,
        Gender         = u.Gender,
        DateOfBirth    = u.DateOfBirth,
        Status         = u.Status,
        IsActive       = u.IsActive,
        CreatedBy      = u.CreatedBy,
        CreatedByName  = u.CreatedByUser?.FullName,
        CreatedByEmail = u.CreatedByUser?.Email,
        CreatedAt      = u.CreatedAt,
        UpdatedAt      = u.UpdatedAt,
        CoachProfile   = u.CoachProfile is null
            ? null
            : new CoachProfileResponse
            {
                Bio             = u.CoachProfile.Bio,
                Specialties     = u.CoachProfile.Specialties,
                Certifications  = u.CoachProfile.Certifications,
                ExperienceYears = u.CoachProfile.ExperienceYears,
            },
    };
}
