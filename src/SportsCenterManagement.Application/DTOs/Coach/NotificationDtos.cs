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

/// <summary>Lễ tân/quản lý gửi thông báo tới danh sách người nhận (học viên, HLV, nhân viên…).</summary>
public sealed class StaffSendNotificationRequest
{
    public IReadOnlyList<long> RecipientUserIds { get; init; } = [];
    /// <summary>Gửi cho toàn bộ nhóm trong <see cref="Audience"/> (không cần chọn từng người).</summary>
    public bool SendToAll { get; init; }
    /// <summary>Nhóm gửi khi <see cref="SendToAll"/> = true: MEMBERS | COACHES | STAFF | EVERYONE.</summary>
    [MaxLength(20)]
    public string? Audience { get; init; }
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

/// <summary>Một người có thể nhận thông báo (dùng cho ô tìm người nhận).</summary>
public sealed class NotificationRecipientResponse
{
    public long UserId { get; init; }
    public string FullName { get; init; } = default!;
    public string Phone { get; init; } = default!;
    public string? Email { get; init; }
    public string RoleCode { get; init; } = default!;
}

/// <summary>Một lớp HLV đang dạy kèm số học viên (dùng để chọn lớp, xem học viên, gửi thông báo).</summary>
public sealed class CoachClassResponse
{
    public int ClassId { get; init; }
    public string ClassName { get; init; } = default!;
    public string SportName { get; init; } = default!;
    public string Level { get; init; } = default!;
    /// <summary>Số học viên từng đặt chỗ (kể cả chỉ đặt các buổi đã qua).</summary>
    public int MemberCount { get; init; }
    /// <summary>Số học viên có ít nhất một buổi sắp tới (chưa huỷ, chưa kết thúc).</summary>
    public int UpcomingMemberCount { get; init; }
    /// <summary>Số buổi sắp tới của lớp do HLV dạy (chưa huỷ, chưa kết thúc).</summary>
    public int UpcomingSessionCount { get; init; }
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
