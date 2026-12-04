using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Classes.Requests;

/// <summary>
/// Xếp nhiều buổi học lặp lại theo tuần cho một lớp (CENTER_MANAGER).
/// Ngày / giờ hiểu theo giờ Việt Nam. HLV / phòng / sức chứa / thời lượng bỏ trống
/// thì lấy theo mặc định của lớp.
/// DryRun = true ⇒ chỉ kiểm tra & trả về danh sách dự kiến (không ghi DB) để UI xem trước.
/// </summary>
public sealed class BulkCreateSessionsRequest
{
    [Required]
    [Range(1, int.MaxValue)]
    public int ClassId { get; init; }

    [Range(1, long.MaxValue)]
    public long? CoachId { get; init; }

    [Range(1, int.MaxValue)]
    public int? RoomId { get; init; }

    [Range(1, 500)]
    public int? MaxCapacity { get; init; }

    [Range(1, 300)]
    public int? DurationMinutes { get; init; }

    [Required]
    public DateOnly FromDate { get; init; }

    [Required]
    public DateOnly ToDate { get; init; }

    /// <summary>Các thứ trong tuần: 0 = Chủ nhật, 1 = Thứ 2 … 6 = Thứ 7.</summary>
    [Required]
    [MinLength(1, ErrorMessage = "Chọn ít nhất một thứ trong tuần.")]
    public List<int> DaysOfWeek { get; init; } = [];

    /// <summary>Giờ bắt đầu (giờ VN), dạng "HH:mm".</summary>
    [Required]
    public TimeOnly StartTime { get; init; }

    [MaxLength(500)]
    public string? Notes { get; init; }

    public bool DryRun { get; init; }
}
