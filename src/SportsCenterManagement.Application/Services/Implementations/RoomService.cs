using System.Text.Json;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Rooms.Queries;
using SportsCenterManagement.Application.DTOs.Rooms.Requests;
using SportsCenterManagement.Application.DTOs.Rooms.Responses;
using SportsCenterManagement.Application.Mappers;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Application.Services.Implementations;

public sealed class RoomService(
    IRoomRepository     roomRepo,
    IAuditLogRepository auditLogRepo) : IRoomService
{
    public async Task<ServiceResult<IReadOnlyList<RoomResponse>>> GetAllAsync(
        RoomFilterQuery query, CancellationToken ct = default)
    {
        var rooms = await roomRepo.GetAllAsync(query.Status, query.Keyword, ct);
        var result = rooms.Select(RoomMapper.ToResponse).ToList();
        return ServiceResult<IReadOnlyList<RoomResponse>>.Success(result);
    }

    public async Task<ServiceResult<RoomResponse>> GetByIdAsync(int roomId, CancellationToken ct = default)
    {
        var room = await roomRepo.GetByIdAsync(roomId, ct);
        return room is null
            ? ServiceResult<RoomResponse>.Failure(ErrorCodes.RoomNotFound, "Không tìm thấy phòng tập.")
            : ServiceResult<RoomResponse>.Success(RoomMapper.ToResponse(room));
    }

    public async Task<ServiceResult<RoomResponse>> CreateAsync(
        CreateRoomRequest request, long actorId, CancellationToken ct = default)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        if (await roomRepo.GetByCodeAsync(code, ct) is not null)
            return ServiceResult<RoomResponse>.Failure(
                ErrorCodes.Conflict, $"Mã phòng '{code}' đã tồn tại.");

        var status = string.IsNullOrWhiteSpace(request.Status)
            ? RoomStatus.Active
            : request.Status.Trim().ToUpperInvariant();

        var room = new Room
        {
            Code      = code,
            Name      = request.Name.Trim(),
            Capacity  = request.Capacity,
            Location  = request.Location?.Trim(),
            Status    = status,
            CreatedAt = DateTimeOffset.UtcNow,
        };

        await roomRepo.AddAsync(room, ct);
        await roomRepo.SaveChangesAsync(ct);

        await auditLogRepo.LogAsync(
            actorId:    actorId,
            action:     "CREATE_ROOM",
            entityType: "Room",
            entityId:   room.Id.ToString(),
            newValues:  JsonSerializer.Serialize(new { room.Code, room.Name, room.Capacity, room.Status }),
            ct:         ct);

        return ServiceResult<RoomResponse>.Success(RoomMapper.ToResponse(room));
    }

    public async Task<ServiceResult<RoomResponse>> UpdateAsync(
        int roomId, UpdateRoomRequest request, long actorId, CancellationToken ct = default)
    {
        var room = await roomRepo.GetByIdAsync(roomId, ct);
        if (room is null)
            return ServiceResult<RoomResponse>.Failure(ErrorCodes.RoomNotFound, "Không tìm thấy phòng tập.");

        if (!string.IsNullOrWhiteSpace(request.Code))
        {
            var newCode = request.Code.Trim().ToUpperInvariant();
            if (!string.Equals(room.Code, newCode, StringComparison.OrdinalIgnoreCase))
            {
                var existing = await roomRepo.GetByCodeAsync(newCode, ct);
                if (existing is not null && existing.Id != room.Id)
                    return ServiceResult<RoomResponse>.Failure(
                        ErrorCodes.Conflict, $"Mã phòng '{newCode}' đã tồn tại.");

                room.Code = newCode;
            }
        }

        if (!string.IsNullOrWhiteSpace(request.Name))
            room.Name = request.Name.Trim();

        if (request.Capacity.HasValue)
            room.Capacity = request.Capacity.Value;

        if (request.Location is not null)
            room.Location = request.Location.Trim();

        if (!string.IsNullOrWhiteSpace(request.Status))
            room.Status = request.Status.Trim().ToUpperInvariant();

        roomRepo.Update(room);
        await roomRepo.SaveChangesAsync(ct);

        await auditLogRepo.LogAsync(
            actorId:    actorId,
            action:     "UPDATE_ROOM",
            entityType: "Room",
            entityId:   room.Id.ToString(),
            newValues:  JsonSerializer.Serialize(new { room.Code, room.Name, room.Capacity, room.Status }),
            ct:         ct);

        return ServiceResult<RoomResponse>.Success(RoomMapper.ToResponse(room));
    }

    public async Task<ServiceResult<RoomResponse>> UpdateStatusAsync(
        int roomId, UpdateRoomStatusRequest request, long actorId, CancellationToken ct = default)
    {
        var room = await roomRepo.GetByIdAsync(roomId, ct);
        if (room is null)
            return ServiceResult<RoomResponse>.Failure(ErrorCodes.RoomNotFound, "Không tìm thấy phòng tập.");

        var oldStatus = room.Status;
        var newStatus = request.Status.Trim().ToUpperInvariant();

        room.Status = newStatus;
        roomRepo.Update(room);
        await roomRepo.SaveChangesAsync(ct);

        await auditLogRepo.LogAsync(
            actorId:    actorId,
            action:     "CHANGE_ROOM_STATUS",
            entityType: "Room",
            entityId:   room.Id.ToString(),
            oldValues:  JsonSerializer.Serialize(new { Status = oldStatus }),
            newValues:  JsonSerializer.Serialize(new { Status = newStatus }),
            ct:         ct);

        return ServiceResult<RoomResponse>.Success(RoomMapper.ToResponse(room));
    }
}
