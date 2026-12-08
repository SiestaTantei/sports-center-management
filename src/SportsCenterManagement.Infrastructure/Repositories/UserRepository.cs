using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Repositories;

public sealed class UserRepository(SportsCenterDbContext db)
    : BaseRepository<User>(db), IUserRepository
{
    public async Task<User?> GetByPhoneAsync(string phone, CancellationToken ct = default) =>
        await Set
            .Include(u => u.Role)
            .Include(u => u.MemberProfile)
            .Include(u => u.CoachProfile)
            .FirstOrDefaultAsync(u => u.Phone == phone, ct);

    public async Task<User?> GetByEmailAsync(string email, CancellationToken ct = default) =>
        await Set
            .Include(u => u.Role)
            .Include(u => u.MemberProfile)
            .Include(u => u.CoachProfile)
            .FirstOrDefaultAsync(u => u.Email != null && u.Email.ToLower() == email.ToLower(), ct);

    public async Task<User?> GetByMemberCodeOrPhoneAsync(string identifier, CancellationToken ct = default)
    {
        var key = identifier.Trim();
        var lower = key.ToLower();
        return await Set
            .Include(u => u.Role)
            .Include(u => u.MemberProfile)
            .Include(u => u.CoachProfile)
            .FirstOrDefaultAsync(u =>
                u.Phone == key ||
                (u.Email != null && u.Email.ToLower() == lower) ||
                (u.MemberProfile != null && u.MemberProfile.MemberCode.ToLower() == lower), ct);
    }

    public async Task<User?> GetByGoogleIdAsync(string googleId, CancellationToken ct = default) =>
        await Set
            .Include(u => u.Role)
            .Include(u => u.MemberProfile)
            .Include(u => u.CoachProfile)
            .FirstOrDefaultAsync(u => u.GoogleId == googleId, ct);

    public async Task<User?> GetByIdWithProfileAsync(long userId, CancellationToken ct = default) =>
        await Set
            .Include(u => u.Role)
            .Include(u => u.MemberProfile)
            .Include(u => u.CoachProfile)
            .FirstOrDefaultAsync(u => u.Id == userId, ct);

    public async Task<IReadOnlyList<User>> GetByIdsAsync(IReadOnlyCollection<long> ids, CancellationToken ct = default)
    {
        if (ids.Count == 0) return Array.Empty<User>();

        return await Set
            .Include(u => u.Role)
            .Include(u => u.MemberProfile)
            .Include(u => u.CoachProfile)
            .Where(u => ids.Contains(u.Id))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<User>> GetActiveCoachesAsync(CancellationToken ct = default) =>
        await Set
            .Include(u => u.Role)
            .Include(u => u.CoachProfile)
            .Where(u => u.Status == UserStatus.Active && u.Role.Code == RoleCodes.Coach)
            .OrderBy(u => u.FullName)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<User>> GetNotificationRecipientsAsync(
        IReadOnlyCollection<string> roleCodes, string? keyword, int take, CancellationToken ct = default)
    {
        if (roleCodes.Count == 0) return [];

        var roles = roleCodes.ToArray();
        var query = Set.AsNoTracking()
            .Include(u => u.Role)
            .Where(u => u.Status == UserStatus.Active && roles.Contains(u.Role.Code));

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var kw = keyword.Trim().ToLower();
            query = query.Where(u =>
                u.FullName.ToLower().Contains(kw) ||
                u.Phone.Contains(kw) ||
                (u.Email != null && u.Email.ToLower().Contains(kw)));
        }

        var safeTake = Math.Clamp(take, 1, 5000);
        return await query
            .OrderBy(u => u.FullName)
            .Take(safeTake)
            .ToListAsync(ct);
    }

    public async Task<bool> ExistsByPhoneAsync(string phone, CancellationToken ct = default) =>
        await Set.AnyAsync(u => u.Phone == phone, ct);

    public async Task<bool> ExistsByEmailAsync(string email, CancellationToken ct = default) =>
        await Set.AnyAsync(u => u.Email != null && u.Email.ToLower() == email.ToLower(), ct);

    public async Task<(IReadOnlyList<User> Items, int TotalCount)> GetPagedAsync(
        string? keyword, short? roleId, string? status,
        int page, int pageSize, CancellationToken ct = default)
    {
        var query = Set
            .Include(u => u.Role)
            .Include(u => u.MemberProfile)
            .Include(u => u.CoachProfile)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var kw = keyword.Trim().ToLower();
            query = query.Where(u =>
                u.FullName.ToLower().Contains(kw) ||
                u.Phone.Contains(kw) ||
                (u.Email != null && u.Email.ToLower().Contains(kw)) ||
                (u.MemberProfile != null && u.MemberProfile.MemberCode.ToLower().Contains(kw)));
        }

        if (roleId.HasValue)
            query = query.Where(u => u.RoleId == roleId.Value);

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(u => u.Status == status);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(u => u.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    public async Task<Role?> GetRoleByCodeAsync(string roleCode, CancellationToken ct = default) =>
        await Db.Roles.FirstOrDefaultAsync(r => r.Code == roleCode, ct);

    public async Task<User?> GetInternalByIdWithLineageAsync(long userId, CancellationToken ct = default) =>
        await Set
            .Include(u => u.Role)
            .Include(u => u.CoachProfile)
            .Include(u => u.CreatedByUser)
            .FirstOrDefaultAsync(u => u.Id == userId && u.Role.Code != RoleCodes.Member, ct);

    public async Task<(IReadOnlyList<User> Items, int TotalCount)> GetInternalUsersPagedAsync(
        string? keyword, string? roleCode, string? status, long? createdBy,
        int page, int pageSize, CancellationToken ct = default)
    {
        var query = Set
            .Include(u => u.Role)
            .Include(u => u.CoachProfile)
            .Include(u => u.CreatedByUser)
            .Where(u => u.Role.Code != RoleCodes.Member)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var kw = keyword.Trim().ToLower();
            query = query.Where(u =>
                u.FullName.ToLower().Contains(kw) ||
                u.Phone.Contains(kw) ||
                (u.Email != null && u.Email.ToLower().Contains(kw)));
        }

        if (!string.IsNullOrWhiteSpace(roleCode))
            query = query.Where(u => u.Role.Code == roleCode);

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(u => u.Status == status);

        if (createdBy.HasValue)
            query = query.Where(u => u.CreatedBy == createdBy.Value);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(u => u.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }
}
