using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Rooms.Queries;

public sealed class RoomFilterQuery
{
    [RegularExpression(@"^(ACTIVE|MAINTENANCE|INACTIVE)$", ErrorMessage = "Trạng thái phòng phải là ACTIVE, MAINTENANCE hoặc INACTIVE.")]
    public string? Status { get; init; }

    public string? Keyword { get; init; }
}
