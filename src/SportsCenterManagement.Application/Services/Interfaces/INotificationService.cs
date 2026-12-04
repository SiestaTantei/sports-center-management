using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Coach;

namespace SportsCenterManagement.Application.Services.Interfaces;

public interface INotificationService
{
    Task<ServiceResult<NotificationResponse>> SendAsync(CreateNotificationRequest request, long createdBy, CancellationToken ct = default);
    Task<ServiceResult<int>> SendToCoachMembersAsync(BroadcastNotificationRequest request, long coachId, CancellationToken ct = default);
    Task<ServiceResult<int>> SendBulkAsync(BulkNotificationRequest request, long coachId, CancellationToken ct = default);
    Task<ServiceResult<IReadOnlyList<NotificationResponse>>> GetByUserAsync(long userId, int page, int pageSize, CancellationToken ct = default);
    Task<ServiceResult<IReadOnlyList<NotificationResponse>>> GetSentAsync(long senderId, int page, int pageSize, CancellationToken ct = default);
    Task<ServiceResult<NotificationResponse>> MarkReadAsync(long notificationId, long userId, CancellationToken ct = default);
    Task<ServiceResult<int>> GetUnreadCountAsync(long userId, CancellationToken ct = default);
}
