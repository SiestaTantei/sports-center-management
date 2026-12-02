using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Rooms.Queries;
using SportsCenterManagement.Application.DTOs.Rooms.Requests;
using SportsCenterManagement.Application.DTOs.Rooms.Responses;

namespace SportsCenterManagement.Application.Services.Interfaces;

public interface IRoomService
{
    Task<ServiceResult<IReadOnlyList<RoomResponse>>> GetAllAsync(RoomFilterQuery query, CancellationToken ct = default);
    Task<ServiceResult<RoomResponse>> GetByIdAsync(int roomId, CancellationToken ct = default);
    Task<ServiceResult<RoomResponse>> CreateAsync(CreateRoomRequest request, long actorId, CancellationToken ct = default);
    Task<ServiceResult<RoomResponse>> UpdateAsync(int roomId, UpdateRoomRequest request, long actorId, CancellationToken ct = default);
    Task<ServiceResult<RoomResponse>> UpdateStatusAsync(int roomId, UpdateRoomStatusRequest request, long actorId, CancellationToken ct = default);
}
