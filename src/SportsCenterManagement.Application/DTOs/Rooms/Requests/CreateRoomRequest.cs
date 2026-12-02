using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Rooms.Requests;

public sealed class CreateRoomRequest
{
    [Required(ErrorMessage = "Mã phòng không được để trống.")]
    [MaxLength(30, ErrorMessage = "Mã phòng tối đa 30 ký tự.")]
    [RegularExpression(@"^[A-Za-z0-9_-]+$", ErrorMessage = "Mã phòng chỉ gồm chữ, số, dấu gạch ngang hoặc gạch dưới.")]
    public string Code { get; init; } = default!;

    [Required(ErrorMessage = "Tên phòng không được để trống.")]
    [MaxLength(100, ErrorMessage = "Tên phòng tối đa 100 ký tự.")]
    public string Name { get; init; } = default!;

    [Required]
    [Range(1, 500, ErrorMessage = "Sức chứa phòng phải từ 1 đến 500.")]
    public int Capacity { get; init; }

    [MaxLength(150)]
    public string? Location { get; init; }

    [RegularExpression(@"^(ACTIVE|MAINTENANCE|INACTIVE)$", ErrorMessage = "Trạng thái phòng phải là ACTIVE, MAINTENANCE hoặc INACTIVE.")]
    public string Status { get; init; } = "ACTIVE";
}
