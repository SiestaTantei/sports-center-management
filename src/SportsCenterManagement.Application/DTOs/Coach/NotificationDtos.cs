using System.ComponentModel.DataAnnotations;
using SportsCenterManagement.Application.Common;

namespace SportsCenterManagement.Application.DTOs.Coach;

/// <summary>Gửi thông báo đến một người dùng.</summary>
public sealed class CreateNotificationRequest
{
    [Required]
    public long RecipientUserId { get; init; }
    [Required]
    [MaxLength(200)]
    public string Title { get; init; } = default!;
    [Required]
    [MaxLength(1000)]
    public string Message { get; init; } = default!;
    public string Type { get; init; } = NotificationType.General;
    [MaxLength(500)]
    public string? RelatedUrl { get; init; }
}

/// <summary>Gửi thông báo đến TẤT CẢ học viên do HLV phụ trách.</summary>
public sealed class BroadcastNotificationRequest
{
    [Required]
    [MaxLength(200)]
    public string Title { get; init; } = default!;
    [Required]
    [MaxLength(1000)]
    public string Message { get; init; } = default!;
    public string Type { get; init; } = NotificationType.General;
    [MaxLength(500)]
    public string? RelatedUrl { get; init; }
}

/// <summary>Gửi thông báo đến một danh sách học viên (đã chọn) do HLV phụ trách.</summary>
public sealed class BulkNotificationRequest
{
    [Required]
    [MinLength(1)]
    public IReadOnlyList<long> RecipientUserIds { get; init; } = [];
    [Required]
    [MaxLength(200)]
    public string Title { get; init; } = default!;
    [Required]
    [MaxLength(1000)]
    public string Message { get; init; } = default!;
    public string Type { get; init; } = NotificationType.General;
    [MaxLength(500)]
    public string? RelatedUrl { get; init; }
}

/// <summary>Một lớp HLV đang dạy kèm số học viên để chọn gửi thông báo.</summary>
public sealed class CoachClassResponse
{
    public int ClassId { get; init; }
    public string ClassName { get; init; } = default!;
    public int MemberCount { get; init; }
}

/// <summary>Phản hồi thông báo.</summary>
public sealed class NotificationResponse
{
    public long NotificationId { get; init; }
    public long UserId { get; init; }
    public long? CreatedBy { get; init; }
    public string Title { get; init; } = default!;
    public string Message { get; init; } = default!;
    public string Type { get; init; } = default!;
    public string? RelatedUrl { get; init; }
    public bool IsRead { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? ReadAt { get; init; }
}
