using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Domain.Repositories;

public interface INotificationRepository : IBaseRepository<Notification>
{
    Task<(IReadOnlyList<Notification> Items, int TotalCount)> GetByUserAsync(long userId, int page, int pageSize, CancellationToken ct = default);
    Task<IReadOnlyList<Notification>> GetBySenderAsync(long senderId, int page, int pageSize, CancellationToken ct = default);
    Task<int> GetUnreadCountAsync(long userId, CancellationToken ct = default);
    /// <summary>Đánh dấu tất cả thông báo chưa đọc của một người là đã đọc. Trả về số bản ghi đã đổi.</summary>
    Task<int> MarkAllReadAsync(long userId, CancellationToken ct = default);
    Task<bool> ExistsByUserAndRelatedUrlAsync(long userId, string relatedUrl, CancellationToken ct = default);
}
