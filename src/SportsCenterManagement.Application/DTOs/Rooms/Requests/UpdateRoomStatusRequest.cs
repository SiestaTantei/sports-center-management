using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Rooms.Requests;

public sealed class UpdateRoomStatusRequest
{
    [Required(ErrorMessage = "Trạng thái không được để trống.")]
    [RegularExpression(@"^(ACTIVE|MAINTENANCE|INACTIVE)$", ErrorMessage = "Trạng thái phòng phải là ACTIVE, MAINTENANCE hoặc INACTIVE.")]
    public string Status { get; init; } = default!;
}
