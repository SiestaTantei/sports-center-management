using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;
using SportsCenterManagement.Application.Services.Interfaces;

namespace SportsCenterManagement.API.Realtime;

/// <summary>
/// Kênh SignalR duy nhất cho mọi trang (<c>/hubs/realtime</c>). Client chỉ nhận, không gọi lên.
/// <list type="bullet">
/// <item><c>changed(string[] entities)</c> — gửi tới mọi kết nối: loại dữ liệu vừa đổi (không kèm dữ liệu);
/// client tự tải lại qua API có phân quyền.</item>
/// <item><c>notification(RealtimeNotification)</c> — chỉ gửi tới đúng người nhận (theo user id trong JWT).</item>
/// </list>
/// Kết nối không có token (trang công khai) vẫn nhận <c>changed</c>, nhưng không bao giờ nhận thông báo cá nhân.
/// </summary>
public sealed class RealtimeHub : Hub
{
    public const string Path = "/hubs/realtime";

    public override Task OnConnectedAsync()
    {
        // Refresh token cũng là JWT cùng khoá ký: không cho dùng làm danh tính trên hub.
        if (Context.User?.FindFirstValue("type") == "refresh")
        {
            Context.Abort();
            return Task.CompletedTask;
        }
        return base.OnConnectedAsync();
    }
}

/// <summary>Đẩy sự kiện qua <see cref="RealtimeHub"/>.</summary>
public sealed class SignalRRealtimePublisher(IHubContext<RealtimeHub> hub) : IRealtimePublisher
{
    public Task PublishChangesAsync(IReadOnlyCollection<string> entities, CancellationToken ct = default) =>
        hub.Clients.All.SendAsync("changed", entities, ct);

    public Task NotifyUserAsync(long userId, RealtimeNotification notification, CancellationToken ct = default) =>
        hub.Clients.User(userId.ToString()).SendAsync("notification", notification, ct);
}
