using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Classes.Requests;

public sealed class UpdateSessionRequest
{
    [Range(1, int.MaxValue)]
    public int? ClassId { get; init; }

    [Range(1, long.MaxValue)]
    public long? CoachId { get; init; }

    [Range(1, int.MaxValue)]
    public int? RoomId { get; init; }

    public DateTimeOffset? StartTime { get; init; }

    public DateTimeOffset? EndTime { get; init; }

    [Range(1, 500)]
    public int? MaxCapacity { get; init; }

    [RegularExpression(@"^(SCHEDULED|ONGOING|COMPLETED)$", ErrorMessage = "Trạng thái cập nhật chỉ nhận SCHEDULED, ONGOING hoặc COMPLETED. Để hủy buổi học vui lòng gọi API hủy.")]
    public string? Status { get; init; }

    [MaxLength(500)]
    public string? Notes { get; init; }
}
