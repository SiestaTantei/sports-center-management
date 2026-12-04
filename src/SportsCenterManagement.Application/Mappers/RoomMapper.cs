using SportsCenterManagement.Application.DTOs.Rooms.Responses;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Application.Mappers;

public static class RoomMapper
{
    public static RoomResponse ToResponse(Room room) => new()
    {
        RoomId    = room.Id,
        Code      = room.Code,
        Name      = room.Name,
        Capacity  = room.Capacity,
        Location  = room.Location,
        Status    = room.Status,
        CreatedAt = room.CreatedAt,
    };
}
