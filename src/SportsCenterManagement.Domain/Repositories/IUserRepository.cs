using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Domain.Repositories;

public interface IUserRepository : IBaseRepository<User>
{
    Task<User?> GetByPhoneAsync(string phone, CancellationToken ct = default);
    Task<User?> GetByEmailAsync(string email, CancellationToken ct = default);
    Task<User?> GetByMemberCodeOrPhoneAsync(string identifier, CancellationToken ct = default);
    Task<User?> GetByGoogleIdAsync(string googleId, CancellationToken ct = default);
    Task<User?> GetByIdWithProfileAsync(long userId, CancellationToken ct = default);
    Task<IReadOnlyList<User>> GetActiveCoachesAsync(CancellationToken ct = default);
    Task<IReadOnlyList<User>> GetByIdsAsync(IReadOnlyCollection<long> ids, CancellationToken ct = default);

    /// <summary>Tìm người nhận thông báo đang hoạt động theo (các) vai trò, có lọc từ khoá.</summary>
    Task<IReadOnlyList<User>> GetNotificationRecipientsAsync(
        IReadOnlyCollection<string> roleCodes, string? keyword, int take, CancellationToken ct = default);
    Task<bool> ExistsByPhoneAsync(string phone, CancellationToken ct = default);
    Task<bool> ExistsByEmailAsync(string email, CancellationToken ct = default);
    Task<(IReadOnlyList<User> Items, int TotalCount)> GetPagedAsync(
        string? keyword, short? roleId, string? status,
        int page, int pageSize, CancellationToken ct = default);
    Task<Role?> GetRoleByCodeAsync(string roleCode, CancellationToken ct = default);
    Task<User?> GetInternalByIdWithLineageAsync(long userId, CancellationToken ct = default);
    Task<(IReadOnlyList<User> Items, int TotalCount)> GetInternalUsersPagedAsync(
        string? keyword, string? roleCode, string? status, long? createdBy,
        int page, int pageSize, CancellationToken ct = default);
}
