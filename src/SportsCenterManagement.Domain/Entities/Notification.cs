namespace SportsCenterManagement.Domain.Entities;

/// <summary>Thông báo gửi đến một người dùng (do Huấn luyện viên / nhân viên tạo).</summary>
public class Notification
{
    public long Id { get; set; }
    public long UserId { get; set; }         // người nhận
    public long? CreatedBy { get; set; }     // người gửi (HLV / nhân viên)
    public string Title { get; set; } = default!;
    public string Message { get; set; } = default!;
    public string Type { get; set; } = "GENERAL"; // GENERAL | REMINDER | SCHEDULE_CHANGE
    public string? RelatedUrl { get; set; }
    public bool IsRead { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ReadAt { get; set; }
}
