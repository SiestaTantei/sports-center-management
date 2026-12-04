using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Classes.Requests;

public sealed class CreateClassRequest
{
    [Required(ErrorMessage = "Mã lớp học không được để trống.")]
    [MaxLength(30, ErrorMessage = "Mã lớp tối đa 30 ký tự.")]
    [RegularExpression(@"^[A-Za-z0-9_-]+$", ErrorMessage = "Mã lớp chỉ gồm chữ, số, dấu gạch ngang hoặc gạch dưới.")]
    public string Code { get; init; } = default!;

    [Required]
    [Range(1, int.MaxValue, ErrorMessage = "Bộ môn không hợp lệ.")]
    public int SportId { get; init; }

    [Range(1, long.MaxValue, ErrorMessage = "Huấn luyện viên mặc định không hợp lệ.")]
    public long? DefaultCoachId { get; init; }

    [Range(1, int.MaxValue, ErrorMessage = "Phòng tập mặc định không hợp lệ.")]
    public int? DefaultRoomId { get; init; }

    [Required(ErrorMessage = "Tên lớp học không được để trống.")]
    [MaxLength(150, ErrorMessage = "Tên lớp học tối đa 150 ký tự.")]
    public string Name { get; init; } = default!;

    [RegularExpression(@"^(BEGINNER|INTERMEDIATE|ADVANCED|ALL)$", ErrorMessage = "Trình độ phải là BEGINNER, INTERMEDIATE, ADVANCED hoặc ALL.")]
    public string Level { get; init; } = "ALL";

    [Required]
    [Range(1, 500, ErrorMessage = "Sức chứa mặc định phải từ 1 đến 500.")]
    public int DefaultCapacity { get; init; }

    [Required]
    [Range(1, 300, ErrorMessage = "Thời lượng buổi học phải từ 1 đến 300 phút.")]
    public int DurationMinutes { get; init; }

    [MaxLength(120)]
    public string? SchedulePattern { get; init; }

    [MaxLength(1000)]
    public string? Description { get; init; }
}
