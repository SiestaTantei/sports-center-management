using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Classes.Requests;

public sealed class UpdateClassRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Bộ môn không hợp lệ.")]
    public int? SportId { get; init; }

    [Range(0, long.MaxValue, ErrorMessage = "Huấn luyện viên mặc định không hợp lệ.")]
    public long? DefaultCoachId { get; init; }

    [Range(0, int.MaxValue, ErrorMessage = "Phòng tập mặc định không hợp lệ.")]
    public int? DefaultRoomId { get; init; }

    /// <summary>
    /// Khi đổi phòng mặc định: các buổi SCHEDULED từ ngày này (giờ VN, mặc định hôm nay) được chuyển
    /// sang phòng mới; buổi trùng phòng / vượt sức chứa được bỏ qua và trả về trong <c>RoomMove</c>.
    /// </summary>
    public DateOnly? MoveSessionsFrom { get; init; }

    /// <summary>
    /// Khi chuyển lớp sang tạm dừng: huỷ luôn các buổi chưa diễn ra (hoàn lượt, báo hội viên).
    /// Không huỷ ⇒ các buổi đã xếp vẫn diễn ra nhưng không nhận đặt chỗ mới.
    /// </summary>
    public bool CancelUpcomingSessions { get; init; }

    [MaxLength(150, ErrorMessage = "Tên lớp học tối đa 150 ký tự.")]
    public string? Name { get; init; }

    [RegularExpression(@"^(BEGINNER|INTERMEDIATE|ADVANCED|ALL)$", ErrorMessage = "Trình độ phải là BEGINNER, INTERMEDIATE, ADVANCED hoặc ALL.")]
    public string? Level { get; init; }

    [Range(1, 500, ErrorMessage = "Sức chứa mặc định phải từ 1 đến 500.")]
    public int? DefaultCapacity { get; init; }

    [Range(1, 300, ErrorMessage = "Thời lượng buổi học phải từ 1 đến 300 phút.")]
    public int? DurationMinutes { get; init; }

    [MaxLength(1000)]
    public string? Description { get; init; }

    [RegularExpression(@"^(ACTIVE|INACTIVE)$", ErrorMessage = "Trạng thái lớp phải là ACTIVE hoặc INACTIVE.")]
    public string? Status { get; init; }
}
