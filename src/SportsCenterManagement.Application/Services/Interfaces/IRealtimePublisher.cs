namespace SportsCenterManagement.Application.Services.Interfaces;

/// <summary>
/// Đẩy sự kiện thời gian thực (SignalR) tới trình duyệt.
/// <para>
/// - <see cref="PublishChangesAsync"/>: báo "loại dữ liệu X vừa đổi" (chỉ tên entity, không kèm dữ liệu)
///   để client tự tải lại qua API có phân quyền ⇒ không lộ dữ liệu cho người không được xem.
/// - <see cref="NotifyUserAsync"/>: báo cho đúng người nhận khi có thông báo mới.
/// </para>
/// </summary>
public interface IRealtimePublisher
{
    Task PublishChangesAsync(IReadOnlyCollection<string> entities, CancellationToken ct = default);
    Task NotifyUserAsync(long userId, RealtimeNotification notification, CancellationToken ct = default);
}

/// <summary>Thông báo mới gửi tới người nhận (hiện toast trên mọi trang).</summary>
public sealed record RealtimeNotification(string Title, string Message, string Type, string? RelatedUrl);

/// <summary>Dùng khi không có SignalR (công cụ dòng lệnh, test): bỏ qua mọi sự kiện.</summary>
public sealed class NullRealtimePublisher : IRealtimePublisher
{
    public Task PublishChangesAsync(IReadOnlyCollection<string> entities, CancellationToken ct = default) => Task.CompletedTask;
    public Task NotifyUserAsync(long userId, RealtimeNotification notification, CancellationToken ct = default) => Task.CompletedTask;
}
