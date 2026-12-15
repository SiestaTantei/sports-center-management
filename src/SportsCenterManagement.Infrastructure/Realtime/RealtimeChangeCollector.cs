using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.Extensions.Logging;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Infrastructure.Realtime;

/// <summary>
/// Gom các thay đổi của một DbContext (scoped) rồi đẩy qua SignalR khi dữ liệu đã thật sự được lưu:
/// ngay sau SaveChanges nếu không có transaction, hoặc sau COMMIT nếu đang trong transaction
/// (tránh client tải lại trước khi commit và nhận dữ liệu cũ). Rollback ⇒ bỏ hết.
/// </summary>
public sealed class RealtimeChangeCollector(IRealtimePublisher publisher, ILogger<RealtimeChangeCollector> logger)
{
    private readonly object _lock = new();
    private readonly HashSet<string> _stagedEntities = [];
    private readonly List<(long UserId, RealtimeNotification Notification)> _stagedNotifications = [];
    private readonly HashSet<string> _pendingEntities = [];
    private readonly List<(long UserId, RealtimeNotification Notification)> _pendingNotifications = [];

    /// <summary>Ghi nhận các entity sắp được lưu (gọi trong SavingChanges).</summary>
    public void Stage(ChangeTracker changeTracker)
    {
        lock (_lock)
        {
            foreach (var entry in changeTracker.Entries())
            {
                if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)) continue;
                _stagedEntities.Add(entry.Metadata.ClrType.Name);

                if (entry is { State: EntityState.Added, Entity: Notification n })
                    _stagedNotifications.Add((n.UserId, new RealtimeNotification(n.Title, n.Message, n.Type, n.RelatedUrl)));
            }
        }
    }

    /// <summary>SaveChanges thành công: chuyển phần đã ghi nhận sang hàng chờ đẩy.</summary>
    public void Promote()
    {
        lock (_lock)
        {
            _pendingEntities.UnionWith(_stagedEntities);
            _pendingNotifications.AddRange(_stagedNotifications);
            _stagedEntities.Clear();
            _stagedNotifications.Clear();
        }
    }

    /// <summary>SaveChanges thất bại: bỏ phần vừa ghi nhận.</summary>
    public void DropStaged()
    {
        lock (_lock)
        {
            _stagedEntities.Clear();
            _stagedNotifications.Clear();
        }
    }

    /// <summary>Transaction rollback: không có gì thay đổi ⇒ bỏ hết.</summary>
    public void DiscardAll()
    {
        lock (_lock)
        {
            DropStaged();
            _pendingEntities.Clear();
            _pendingNotifications.Clear();
        }
    }

    /// <summary>Đánh dấu thay đổi không đi qua change tracker (ExecuteUpdate/ExecuteDelete).</summary>
    public void MarkChanged(string entityName)
    {
        lock (_lock) _pendingEntities.Add(entityName);
    }

    /// <summary>Đẩy hàng chờ qua SignalR. Lỗi đẩy chỉ ghi log, không làm hỏng nghiệp vụ đã lưu.</summary>
    public async Task FlushAsync(CancellationToken ct = default)
    {
        string[] entities;
        (long UserId, RealtimeNotification Notification)[] notifications;
        lock (_lock)
        {
            if (_pendingEntities.Count == 0 && _pendingNotifications.Count == 0) return;
            entities = [.. _pendingEntities];
            notifications = [.. _pendingNotifications];
            _pendingEntities.Clear();
            _pendingNotifications.Clear();
        }

        try
        {
            if (entities.Length > 0) await publisher.PublishChangesAsync(entities, ct);
            foreach (var (userId, notification) in notifications)
                await publisher.NotifyUserAsync(userId, notification, ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không đẩy được sự kiện realtime cho {Entities}", string.Join(",", entities));
        }
    }
}
