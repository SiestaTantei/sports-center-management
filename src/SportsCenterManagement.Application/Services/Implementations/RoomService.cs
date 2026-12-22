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

/// <summary>
/// Quản lý phòng tập. Giảm sức chứa / ngừng dùng phòng đều xét các buổi học sắp tới trong phòng:
/// - Giảm sức chứa: buổi đã có nhiều người đặt hơn sức chứa mới ⇒ chặn; còn lại tự hạ sức chứa buổi & lớp.
/// - Chuyển MAINTENANCE / INACTIVE: còn buổi sắp tới ⇒ chặn (409), Quản lý chuyển phòng hoặc huỷ các buổi trước.
/// </summary>
public sealed class RoomService(
    IRoomRepository         roomRepo,
    IAuditLogRepository     auditLogRepo,
    IClassSessionRepository sessionRepo,
    IClassRepository        classRepo) : IRoomService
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

        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            var newStatus = request.Status.Trim().ToUpperInvariant();
            if (await CheckDeactivationAsync(room, newStatus, ct) is { } blocked)
                return ServiceResult<RoomResponse>.Failure(ErrorCodes.RoomHasUpcomingSessions, blocked);
            room.Status = newStatus;
        }

        var clamped = new ClampResult([], []);
        if (request.Capacity.HasValue && request.Capacity.Value != room.Capacity)
        {
            var (error, result) = await ApplyCapacityAsync(room, request.Capacity.Value, ct);
            if (error is not null)
                return ServiceResult<RoomResponse>.Failure(ErrorCodes.CapacityExceeded, error);
            clamped = result!;
            room.Capacity = request.Capacity.Value;
        }

        if (!string.IsNullOrWhiteSpace(request.Name))
            room.Name = request.Name.Trim();

        if (request.Location is not null)
            room.Location = request.Location.Trim();

        roomRepo.Update(room);
        await roomRepo.SaveChangesAsync(ct);   // lưu cùng lúc buổi học / lớp bị hạ sức chứa (chung DbContext)

        await auditLogRepo.LogAsync(
            actorId:    actorId,
            action:     "UPDATE_ROOM",
            entityType: "Room",
            entityId:   room.Id.ToString(),
            newValues:  JsonSerializer.Serialize(new
            {
                room.Code, room.Name, room.Capacity, room.Status,
                ClampedSessionIds = clamped.SessionIds,
                ClampedClassIds   = clamped.ClassIds,
            }),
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

        if (await CheckDeactivationAsync(room, newStatus, ct) is { } blocked)
            return ServiceResult<RoomResponse>.Failure(ErrorCodes.RoomHasUpcomingSessions, blocked);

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

    // ── Helpers ──────────────────────────────────────────────────────────────

    private sealed record ClampResult(List<long> SessionIds, List<int> ClassIds);

    /// <summary>Chuyển phòng sang MAINTENANCE / INACTIVE khi còn buổi học sắp tới ⇒ trả lý do chặn.</summary>
    private async Task<string?> CheckDeactivationAsync(Room room, string newStatus, CancellationToken ct)
    {
        if (newStatus == RoomStatus.Active || (newStatus == room.Status && room.Status != RoomStatus.Active))
            return null;

        var upcoming = await sessionRepo.GetUpcomingScheduledByRoomAsync(room.Id, DateTimeOffset.UtcNow, ct);
        if (upcoming.Count == 0) return null;

        return $"Phòng '{room.Name}' còn {upcoming.Count} buổi học sắp tới ({Describe(upcoming)}). "
             + "Hãy chuyển các buổi này sang phòng khác hoặc huỷ chúng trước khi chuyển phòng sang "
             + (newStatus == RoomStatus.Maintenance ? "bảo trì." : "ngừng sử dụng.");
    }

    /// <summary>
    /// Đổi sức chứa phòng. Giảm: buổi sắp tới đã có nhiều người đặt hơn ⇒ lỗi; buổi / lớp mặc định vượt
    /// sức chứa mới được hạ xuống (đang được EF theo dõi ⇒ lưu cùng phòng).
    /// </summary>
    private async Task<(string? Error, ClampResult? Result)> ApplyCapacityAsync(Room room, int newCapacity, CancellationToken ct)
    {
        var result = new ClampResult([], []);
        if (newCapacity >= room.Capacity) return (null, result);

        var upcoming = await sessionRepo.GetUpcomingScheduledByRoomAsync(room.Id, DateTimeOffset.UtcNow, ct);
        var over = upcoming.Where(s => s.EnrolledCount > newCapacity).ToList();
        if (over.Count > 0)
            return ($"Có {over.Count} buổi sắp tới đã có nhiều người đặt hơn sức chứa mới ({newCapacity}): {Describe(over)}. "
                  + "Hãy chuyển các buổi này sang phòng lớn hơn trước khi giảm sức chứa.", null);

        var now = DateTimeOffset.UtcNow;
        foreach (var s in upcoming.Where(s => s.MaxCapacity > newCapacity))
        {
            s.MaxCapacity = newCapacity;
            s.UpdatedAt   = now;
            sessionRepo.Update(s);
            result.SessionIds.Add(s.Id);
        }

        foreach (var c in await classRepo.GetByDefaultRoomAsync(room.Id, ct))
        {
            if (c.DefaultCapacity <= newCapacity) continue;
            c.DefaultCapacity = newCapacity;
            c.UpdatedAt       = now;
            classRepo.Update(c);
            result.ClassIds.Add(c.Id);
        }

        return (null, result);
    }

    private static readonly string[] VnWeekdays = ["CN", "T2", "T3", "T4", "T5", "T6", "T7"];

    /// <summary>"Yoga T7 05/12 07:00, Gym CN 06/12 18:00…" (tối đa 3 buổi).</summary>
    private static string Describe(IReadOnlyList<ClassSession> sessions) =>
        string.Join(", ", sessions.Take(3).Select(s =>
        {
            var local = s.StartTime.ToOffset(VietnamClock.Offset);
            return $"{s.Class?.Name ?? "Buổi #" + s.Id} {VnWeekdays[(int)local.DayOfWeek]} {local:dd/MM HH:mm}";
        })) + (sessions.Count > 3 ? "…" : "");
}
