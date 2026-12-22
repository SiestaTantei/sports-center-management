using System.Text.Json;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Classes.Queries;
using SportsCenterManagement.Application.DTOs.Classes.Requests;
using SportsCenterManagement.Application.DTOs.Classes.Responses;
using SportsCenterManagement.Application.Mappers;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Exceptions;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Application.Services.Implementations;

public sealed class ClassService(
    IClassRepository        classRepo,
    IClassSessionRepository sessionRepo,
    ISportRepository        sportRepo,
    IRoomRepository         roomRepo,
    IUserRepository         userRepo,
    IAuditLogRepository     auditLogRepo,
    IClassBookingRepository bookingRepo,
    INotificationRepository notifRepo,
    IUnitOfWork?            unitOfWork = null) : IClassService
{
    // =========================================================================
    // CLASS TEMPLATES (LỚP HỌC MẪU)
    // =========================================================================

    public async Task<ServiceResult<PagedResult<ClassResponse>>> GetClassesPagedAsync(
        ClassFilterQuery query, CancellationToken ct = default)
    {
        var (items, total) = await classRepo.GetPagedAsync(
            query.SportId,
            query.CoachId,
            query.Level,
            query.Status,
            query.Keyword,
            query.Page,
            query.PageSize,
            ct);

        var mapped = await ToResponsesAsync(items, ct);
        return ServiceResult<PagedResult<ClassResponse>>.Success(
            PagedResult<ClassResponse>.From(mapped, total, query.Page, query.PageSize));
    }

    public async Task<ServiceResult<IReadOnlyList<ClassResponse>>> GetAllActiveClassesAsync(
        CancellationToken ct = default)
    {
        var classes = await classRepo.GetAllActiveAsync(ct);
        var mapped  = await ToResponsesAsync(classes, ct);
        return ServiceResult<IReadOnlyList<ClassResponse>>.Success(mapped);
    }

    public async Task<ServiceResult<ClassResponse>> GetClassByIdAsync(
        int classId, CancellationToken ct = default)
    {
        var cls = await classRepo.GetByIdWithDetailsAsync(classId, ct);
        return cls is null
            ? ServiceResult<ClassResponse>.Failure(ErrorCodes.ClassNotFound, "Không tìm thấy lớp học mẫu.")
            : ServiceResult<ClassResponse>.Success(await ToResponseAsync(cls, ct));
    }

    public async Task<ServiceResult<ClassResponse>> CreateClassAsync(
        CreateClassRequest request, long actorId, CancellationToken ct = default)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        if (await classRepo.GetByCodeAsync(code, ct) is not null)
            return ServiceResult<ClassResponse>.Failure(
                ErrorCodes.Conflict, $"Mã lớp '{code}' đã tồn tại.");

        var sport = await sportRepo.GetByIdAsync(request.SportId, ct);
        if (sport is null)
            return ServiceResult<ClassResponse>.Failure(ErrorCodes.SportNotFound, "Không tìm thấy bộ môn.");

        if (!sport.IsActive)
            return ServiceResult<ClassResponse>.Failure(ErrorCodes.SportInactive, "Bộ môn đang ngừng hoạt động.");

        User? defaultCoach = null;
        if (request.DefaultCoachId.HasValue)
        {
            defaultCoach = await userRepo.GetByIdWithProfileAsync(request.DefaultCoachId.Value, ct);
            if (!IsValidActiveCoach(defaultCoach))
                return ServiceResult<ClassResponse>.Failure(
                    ErrorCodes.CoachInvalid, "Huấn luyện viên mặc định không tồn tại, không hoạt động hoặc không có vai trò COACH.");
        }

        Room? defaultRoom = null;
        if (request.DefaultRoomId.HasValue)
        {
            defaultRoom = await roomRepo.GetByIdAsync(request.DefaultRoomId.Value, ct);
            if (defaultRoom is null)
                return ServiceResult<ClassResponse>.Failure(ErrorCodes.RoomNotFound, "Không tìm thấy phòng tập mặc định.");

            if (defaultRoom.Status != RoomStatus.Active)
                return ServiceResult<ClassResponse>.Failure(ErrorCodes.RoomInactive, "Phòng tập mặc định hiện không ở trạng thái ACTIVE.");

            if (request.DefaultCapacity > defaultRoom.Capacity)
                return ServiceResult<ClassResponse>.Failure(
                    ErrorCodes.CapacityExceeded,
                    $"Sức chứa mặc định ({request.DefaultCapacity}) vượt quá sức chứa của phòng '{defaultRoom.Name}' ({defaultRoom.Capacity}).");
        }

        var now   = DateTimeOffset.UtcNow;
        var level = string.IsNullOrWhiteSpace(request.Level)
            ? ClassLevel.All
            : request.Level.Trim().ToUpperInvariant();

        var cls = new Class
        {
            Code            = code,
            SportId         = sport.Id,
            DefaultCoachId  = defaultCoach?.Id,
            DefaultRoomId   = defaultRoom?.Id,
            Name            = request.Name.Trim(),
            Level           = level,
            DefaultCapacity = request.DefaultCapacity,
            DurationMinutes = request.DurationMinutes,
            Description     = request.Description?.Trim(),
            Status          = ClassStatus.Active,
            CreatedAt       = now,
            UpdatedAt       = now,
            Sport           = sport,
            DefaultCoach    = defaultCoach,
            DefaultRoom     = defaultRoom,
        };

        await classRepo.AddAsync(cls, ct);
        await classRepo.SaveChangesAsync(ct);

        await auditLogRepo.LogAsync(
            actorId:    actorId,
            action:     "CREATE_CLASS",
            entityType: "Class",
            entityId:   cls.Id.ToString(),
            newValues:  JsonSerializer.Serialize(new
            {
                cls.Code,
                cls.Name,
                cls.SportId,
                cls.DefaultCoachId,
                cls.DefaultRoomId,
                cls.DefaultCapacity,
                cls.DurationMinutes,
            }),
            ct: ct);

        var loaded = await classRepo.GetByIdWithDetailsAsync(cls.Id, ct) ?? cls;
        return ServiceResult<ClassResponse>.Success(await ToResponseAsync(loaded, ct));
    }

    public async Task<ServiceResult<ClassResponse>> UpdateClassAsync(
        int classId, UpdateClassRequest request, long actorId, CancellationToken ct = default)
    {
        var cls = await classRepo.GetByIdWithDetailsAsync(classId, ct);
        if (cls is null)
            return ServiceResult<ClassResponse>.Failure(ErrorCodes.ClassNotFound, "Không tìm thấy lớp học mẫu.");

        if (request.SportId.HasValue && request.SportId.Value != cls.SportId)
        {
            var sport = await sportRepo.GetByIdAsync(request.SportId.Value, ct);
            if (sport is null)
                return ServiceResult<ClassResponse>.Failure(ErrorCodes.SportNotFound, "Không tìm thấy bộ môn.");

            if (!sport.IsActive)
                return ServiceResult<ClassResponse>.Failure(ErrorCodes.SportInactive, "Bộ môn đang ngừng hoạt động.");

            cls.SportId = sport.Id;
            cls.Sport   = sport;
        }

        if (request.DefaultCoachId.HasValue)
        {
            if (request.DefaultCoachId.Value == 0)
            {
                cls.DefaultCoachId = null;
                cls.DefaultCoach   = null;
            }
            else
            {
                var coach = await userRepo.GetByIdWithProfileAsync(request.DefaultCoachId.Value, ct);
                if (!IsValidActiveCoach(coach))
                    return ServiceResult<ClassResponse>.Failure(
                        ErrorCodes.CoachInvalid, "Huấn luyện viên được chọn không tồn tại, không hoạt động hoặc không có vai trò COACH.");

                cls.DefaultCoachId = coach!.Id;
                cls.DefaultCoach   = coach;
            }
        }

        var targetCapacity = request.DefaultCapacity ?? cls.DefaultCapacity;
        Room? movedToRoom = null;   // phòng mặc định mới (khác phòng cũ) ⇒ chuyển luôn các buổi sắp tới

        if (request.DefaultRoomId.HasValue)
        {
            if (request.DefaultRoomId.Value == 0)
            {
                cls.DefaultRoomId = null;
                cls.DefaultRoom   = null;
            }
            else
            {
                var room = await roomRepo.GetByIdAsync(request.DefaultRoomId.Value, ct);
                if (room is null)
                    return ServiceResult<ClassResponse>.Failure(ErrorCodes.RoomNotFound, "Không tìm thấy phòng tập mặc định.");

                if (room.Status != RoomStatus.Active)
                    return ServiceResult<ClassResponse>.Failure(ErrorCodes.RoomInactive, "Phòng tập mặc định hiện không ở trạng thái ACTIVE.");

                if (targetCapacity > room.Capacity)
                    return ServiceResult<ClassResponse>.Failure(
                        ErrorCodes.CapacityExceeded,
                        $"Sức chứa mặc định ({targetCapacity}) vượt quá sức chứa của phòng '{room.Name}' ({room.Capacity}).");

                // Chỉ khi lớp đã có phòng mặc định: lớp chưa có phòng thì các buổi được chọn phòng riêng, giữ nguyên.
                if (cls.DefaultRoomId.HasValue && room.Id != cls.DefaultRoomId) movedToRoom = room;
                cls.DefaultRoomId = room.Id;
                cls.DefaultRoom   = room;
            }
        }
        else if (cls.DefaultRoomId.HasValue && request.DefaultCapacity.HasValue)
        {
            var currentRoom = cls.DefaultRoom ?? await roomRepo.GetByIdAsync(cls.DefaultRoomId.Value, ct);
            if (currentRoom is not null && targetCapacity > currentRoom.Capacity)
                return ServiceResult<ClassResponse>.Failure(
                    ErrorCodes.CapacityExceeded,
                    $"Sức chứa mặc định ({targetCapacity}) vượt quá sức chứa của phòng '{currentRoom.Name}' ({currentRoom.Capacity}).");
        }

        if (!string.IsNullOrWhiteSpace(request.Name))
            cls.Name = request.Name.Trim();

        if (!string.IsNullOrWhiteSpace(request.Level))
            cls.Level = request.Level.Trim().ToUpperInvariant();

        if (request.DefaultCapacity.HasValue)
            cls.DefaultCapacity = request.DefaultCapacity.Value;

        if (request.DurationMinutes.HasValue)
            cls.DurationMinutes = request.DurationMinutes.Value;

        if (request.Description is not null)
            cls.Description = request.Description.Trim();

        var pausing = false;
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            var newStatus = request.Status.Trim().ToUpperInvariant();
            pausing    = cls.Status == ClassStatus.Active && newStatus == ClassStatus.Inactive;
            cls.Status = newStatus;
        }

        // Đổi phòng mặc định ⇒ chuyển các buổi chưa diễn ra (từ ngày áp dụng) sang phòng mới,
        // lưu cùng lúc với lớp; buổi trùng phòng / vượt sức chứa được bỏ qua để xử lý riêng.
        RoomMoveResponse? roomMove = null;
        if (movedToRoom is not null)
        {
            var fromDate = request.MoveSessionsFrom ?? VietnamClock.Today;
            if (fromDate < VietnamClock.Today)
                return ServiceResult<ClassResponse>.Failure(
                    ErrorCodes.ValidationError, "Ngày áp dụng đổi phòng không được ở quá khứ.");

            var (plan, toMove) = await PlanRoomMoveAsync(cls, movedToRoom, fromDate, dryRun: false, ct);
            roomMove = plan;
            var nowMove = DateTimeOffset.UtcNow;
            foreach (var session in toMove)
            {
                var oldRoomName = session.Room?.Name ?? "cũ";
                session.RoomId      = movedToRoom.Id;
                session.Room        = movedToRoom;
                session.MaxCapacity = Math.Min(session.MaxCapacity, movedToRoom.Capacity);
                session.UpdatedAt   = nowMove;
                sessionRepo.Update(session);

                if (session.EnrolledCount > 0)
                {
                    foreach (var memberId in await bookingRepo.GetBookedMemberIdsAsync(session.Id, ct))
                        await AddScheduleNotificationAsync(
                            memberId, actorId,
                            $"Lịch học thay đổi: {cls.Name}",
                            $"Buổi {cls.Name} lúc {FormatSlot(session.StartTime, session.EndTime)} bạn đã đặt đổi phòng:\n"
                                + $"Phòng: {oldRoomName} → {movedToRoom.Name}\nChỗ của bạn vẫn được giữ.",
                            nowMove, ct);
                }
            }
        }

        cls.UpdatedAt = DateTimeOffset.UtcNow;
        classRepo.Update(cls);
        try
        {
            await classRepo.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex is ScheduleConflictException || TryExtractExclusionConflict(ex, out _))
        {
            return ServiceResult<ClassResponse>.Failure(ErrorCodes.ScheduleConflict,
                "Lịch phòng mới vừa thay đổi trong lúc chuyển — vui lòng thử lại.");
        }

        await auditLogRepo.LogAsync(
            actorId:    actorId,
            action:     "UPDATE_CLASS",
            entityType: "Class",
            entityId:   cls.Id.ToString(),
            newValues:  JsonSerializer.Serialize(new
            {
                cls.Name,
                cls.SportId,
                cls.DefaultCoachId,
                cls.DefaultRoomId,
                cls.DefaultCapacity,
                cls.Status,
                MovedSessions   = roomMove?.Items.Where(i => i.Result == "MOVE").Select(i => i.SessionId),
                SkippedSessions = roomMove?.Items.Where(i => i.Result != "MOVE").Select(i => i.SessionId),
            }),
            ct: ct);

        var cancelledSessions = pausing && request.CancelUpcomingSessions
            ? await CancelUpcomingSessionsOfClassAsync(cls.Id, actorId, ct)
            : 0;

        var loaded   = await classRepo.GetByIdWithDetailsAsync(cls.Id, ct) ?? cls;
        var response = await ToResponseAsync(loaded, ct);
        response.RoomMove = roomMove;
        response.CancelledSessions = cancelledSessions;
        return ServiceResult<ClassResponse>.Success(response);
    }

    /// <summary>Tạm dừng lớp kèm huỷ các buổi chưa diễn ra: mỗi buổi huỷ như huỷ thường (hoàn lượt, báo hội viên).</summary>
    private async Task<int> CancelUpcomingSessionsOfClassAsync(int classId, long actorId, CancellationToken ct)
    {
        var count = 0;
        foreach (var s in await sessionRepo.GetUpcomingScheduledByClassAsync(classId, DateTimeOffset.UtcNow, ct))
        {
            var r = await CancelSessionCoreAsync(s.Id, actorId, "Lớp học tạm dừng.", coachAbsent: false, ct);
            if (r.IsSuccess) count++;
        }
        return count;
    }

    public async Task<ServiceResult<RoomMoveResponse>> PreviewRoomMoveAsync(
        int classId, int roomId, DateOnly? fromDate, CancellationToken ct = default)
    {
        var cls = await classRepo.GetByIdWithDetailsAsync(classId, ct);
        if (cls is null)
            return ServiceResult<RoomMoveResponse>.Failure(ErrorCodes.ClassNotFound, "Không tìm thấy lớp học mẫu.");

        var room = await roomRepo.GetByIdAsync(roomId, ct);
        if (room is null)
            return ServiceResult<RoomMoveResponse>.Failure(ErrorCodes.RoomNotFound, "Không tìm thấy phòng tập.");
        if (room.Status != RoomStatus.Active)
            return ServiceResult<RoomMoveResponse>.Failure(ErrorCodes.RoomInactive, $"Phòng tập '{room.Name}' hiện không ở trạng thái ACTIVE.");

        var from = fromDate ?? VietnamClock.Today;
        if (from < VietnamClock.Today)
            return ServiceResult<RoomMoveResponse>.Failure(ErrorCodes.ValidationError, "Ngày áp dụng đổi phòng không được ở quá khứ.");

        var (plan, _) = await PlanRoomMoveAsync(cls, room, from, dryRun: true, ct);
        return ServiceResult<RoomMoveResponse>.Success(plan);
    }

    /// <summary>
    /// Xét các buổi SCHEDULED của lớp từ <paramref name="fromDate"/> (giờ VN, không sớm hơn hiện tại):
    /// buổi đã ở phòng đích bỏ qua; vượt sức chứa phòng mới hoặc trùng giờ phòng mới ⇒ không chuyển.
    /// </summary>
    private async Task<(RoomMoveResponse Plan, List<ClassSession> ToMove)> PlanRoomMoveAsync(
        Class cls, Room room, DateOnly fromDate, bool dryRun, CancellationToken ct)
    {
        var fromUtc = NormalizeToUtc(new DateTimeOffset(fromDate.ToDateTime(TimeOnly.MinValue), VietnamClock.Offset));
        var nowUtc  = DateTimeOffset.UtcNow;
        if (fromUtc < nowUtc) fromUtc = nowUtc;

        var sessions = await sessionRepo.GetUpcomingScheduledByClassAsync(cls.Id, fromUtc, ct) ?? [];
        var items  = new List<RoomMoveItem>();
        var toMove = new List<ClassSession>();
        foreach (var s in sessions)
        {
            if (s.RoomId == room.Id) continue;

            string result; string? message = null;
            if (s.EnrolledCount > room.Capacity)
                (result, message) = ("OVER_CAPACITY", $"Đã có {s.EnrolledCount} người đặt, phòng '{room.Name}' chỉ chứa {room.Capacity}.");
            else if (await sessionRepo.HasRoomConflictAsync(room.Id, s.StartTime, s.EndTime, s.Id, ct))
                (result, message) = ("ROOM_CONFLICT", $"Phòng '{room.Name}' đã có buổi khác giờ này.");
            else
            {
                result = "MOVE";
                toMove.Add(s);
            }
            items.Add(new RoomMoveItem
            {
                SessionId = s.Id, StartTime = s.StartTime, EndTime = s.EndTime,
                Result = result, Message = message, EnrolledCount = s.EnrolledCount,
            });
        }

        return (new RoomMoveResponse
        {
            DryRun   = dryRun,
            RoomId   = room.Id,
            RoomName = room.Name,
            FromDate = fromDate,
            Total    = items.Count,
            Moved    = toMove.Count,
            Skipped  = items.Count - toMove.Count,
            Items    = items,
        }, toMove);
    }

    // Lịch cố định không nhập tay: suy ra từ các buổi đã xếp để luôn khớp với lịch thật.
    private async Task<ClassResponse> ToResponseAsync(Class cls, CancellationToken ct) =>
        (await ToResponsesAsync([cls], ct))[0];

    private async Task<List<ClassResponse>> ToResponsesAsync(IReadOnlyList<Class> classes, CancellationToken ct)
    {
        var now    = DateTimeOffset.UtcNow;
        var starts = await sessionRepo.GetSessionStartsAsync(
            classes.Select(c => c.Id).ToList(), now - SchedulePatternBuilder.Lookback, ct);
        var byClass = starts.ToLookup(s => s.ClassId, s => s.StartTime);
        var withSessions = (await sessionRepo.GetClassIdsWithSessionsAsync(
            classes.Select(c => c.Id).ToList(), ct)).ToHashSet();
        return classes
            .Select(c => ClassMapper.ToClassResponse(
                c, SchedulePatternBuilder.Describe(byClass[c.Id], now), withSessions.Contains(c.Id)))
            .ToList();
    }

    /// <summary>
    /// Xoá hẳn lớp học mẫu — chỉ cho phép khi lớp đang tạm dừng VÀ chưa từng có buổi học nào
    /// (lớp tạo nhầm). Lớp đã có buổi học giữ lại để không mất lịch sử đặt chỗ / điểm danh.
    /// </summary>
    public async Task<ServiceResult> DeleteClassPermanentlyAsync(
        int classId, long actorId, CancellationToken ct = default)
    {
        var cls = await classRepo.GetByIdWithDetailsAsync(classId, ct);
        if (cls is null)
            return ServiceResult.Failure(ErrorCodes.ClassNotFound, "Không tìm thấy lớp học mẫu.");

        if (cls.Status != ClassStatus.Inactive)
            return ServiceResult.Failure(ErrorCodes.ClassActive,
                "Chỉ xoá được lớp đang tạm dừng. Hãy tạm dừng lớp trước.");

        if ((await sessionRepo.GetClassIdsWithSessionsAsync([classId], ct)).Count > 0)
            return ServiceResult.Failure(ErrorCodes.ClassHasSessions,
                "Lớp đã có buổi học nên không thể xoá hẳn (để giữ lịch sử đặt chỗ, điểm danh). Lớp vẫn ở trạng thái tạm dừng.");

        var snapshot = JsonSerializer.Serialize(new { cls.Code, cls.Name, cls.SportId, cls.Status });
        classRepo.Remove(cls);
        try
        {
            await classRepo.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (HasSqlState(ex, "23503"))
        {
            // Có buổi học vừa được xếp giữa lúc kiểm tra và lúc xoá — FK RESTRICT chặn lại.
            return ServiceResult.Failure(ErrorCodes.ClassHasSessions,
                "Lớp vừa được xếp buổi học nên không thể xoá hẳn.");
        }

        await auditLogRepo.LogAsync(
            actorId:    actorId,
            action:     "DELETE_CLASS",
            entityType: "Class",
            entityId:   classId.ToString(),
            oldValues:  snapshot,
            newValues:  null,
            ct:         ct);

        return ServiceResult.Success();
    }

    public async Task<ServiceResult> DeactivateClassAsync(
        int classId, long actorId, CancellationToken ct = default, bool cancelUpcomingSessions = false)
    {
        var cls = await classRepo.GetByIdWithDetailsAsync(classId, ct);
        if (cls is null)
            return ServiceResult.Failure(ErrorCodes.ClassNotFound, "Không tìm thấy lớp học mẫu.");

        if (cls.Status == ClassStatus.Inactive)
            return ServiceResult.Success();

        cls.Status    = ClassStatus.Inactive;
        cls.UpdatedAt = DateTimeOffset.UtcNow;
        classRepo.Update(cls);
        await classRepo.SaveChangesAsync(ct);

        await auditLogRepo.LogAsync(
            actorId:    actorId,
            action:     "DEACTIVATE_CLASS",
            entityType: "Class",
            entityId:   cls.Id.ToString(),
            oldValues:  JsonSerializer.Serialize(new { Status = ClassStatus.Active }),
            newValues:  JsonSerializer.Serialize(new { Status = ClassStatus.Inactive }),
            ct:         ct);

        if (cancelUpcomingSessions)
            await CancelUpcomingSessionsOfClassAsync(cls.Id, actorId, ct);

        return ServiceResult.Success();
    }

    // =========================================================================
    // CLASS SESSIONS (XẾP LỊCH & QUẢN LÝ BUỔI HỌC)
    // =========================================================================

    public async Task<ServiceResult<PagedResult<ClassSessionResponse>>> GetSessionsAsync(
        SessionFilterQuery query, CancellationToken ct = default)
    {
        var fromUtc = query.EffectiveFrom?.ToUniversalTime();
        var toUtc   = query.EffectiveTo?.ToUniversalTime();

        if (fromUtc.HasValue && toUtc.HasValue && toUtc.Value < fromUtc.Value)
            return ServiceResult<PagedResult<ClassSessionResponse>>.Failure(
                ErrorCodes.ValidationError, "Ngày kết thúc lọc (toDate) phải lớn hơn hoặc bằng ngày bắt đầu (fromDate).");

        var (items, total) = await sessionRepo.GetPagedAsync(
            query.ClassId,
            query.SportId,
            query.RoomId,
            query.CoachId,
            fromUtc,
            toUtc,
            query.Status,
            query.Page,
            query.PageSize,
            ct);

        var mapped = items.Select(ClassMapper.ToSessionResponse).ToList();
        return ServiceResult<PagedResult<ClassSessionResponse>>.Success(
            PagedResult<ClassSessionResponse>.From(mapped, total, query.Page, query.PageSize));
    }

    public async Task<ServiceResult<ClassSessionResponse>> GetSessionByIdAsync(
        long sessionId, CancellationToken ct = default)
    {
        var session = await sessionRepo.GetByIdWithDetailsAsync(sessionId, ct);
        return session is null
            ? ServiceResult<ClassSessionResponse>.Failure(ErrorCodes.SessionNotFound, "Không tìm thấy buổi học.")
            : ServiceResult<ClassSessionResponse>.Success(ClassMapper.ToSessionResponse(session));
    }

    public async Task<ServiceResult<ClassSessionResponse>> CreateSessionAsync(
        CreateSessionRequest request, long createdBy, CancellationToken ct = default)
    {
        var startUtc = NormalizeToUtc(request.StartTime);
        var endUtc   = NormalizeToUtc(request.EndTime);

        if (endUtc <= startUtc)
            return ServiceResult<ClassSessionResponse>.Failure(
                ErrorCodes.ValidationError, "Giờ kết thúc buổi học phải lớn hơn giờ bắt đầu.");

        if (startUtc <= DateTimeOffset.UtcNow)
            return ServiceResult<ClassSessionResponse>.Failure(
                ErrorCodes.ValidationError, "Giờ bắt đầu buổi học phải ở tương lai.");

        // 1. Validate Class template
        var cls = await classRepo.GetByIdWithDetailsAsync(request.ClassId, ct);
        if (cls is null)
            return ServiceResult<ClassSessionResponse>.Failure(ErrorCodes.ClassNotFound, "Không tìm thấy lớp học mẫu.");

        if (cls.Status != ClassStatus.Active)
            return ServiceResult<ClassSessionResponse>.Failure(ErrorCodes.ClassInactive, "Lớp học mẫu đang ở trạng thái INACTIVE.");

        if (cls.Sport is not null && !cls.Sport.IsActive)
            return ServiceResult<ClassSessionResponse>.Failure(ErrorCodes.SportInactive, "Bộ môn của lớp học đang ngừng hoạt động.");

        // 2. Validate Room status & capacity
        var room = await roomRepo.GetByIdAsync(request.RoomId, ct);
        if (room is null)
            return ServiceResult<ClassSessionResponse>.Failure(ErrorCodes.RoomNotFound, "Không tìm thấy phòng tập.");

        if (room.Status != RoomStatus.Active)
            return ServiceResult<ClassSessionResponse>.Failure(
                ErrorCodes.RoomInactive, $"Phòng tập '{room.Name}' hiện không ở trạng thái ACTIVE (hiện tại: {room.Status}).");

        if (request.MaxCapacity > room.Capacity)
            return ServiceResult<ClassSessionResponse>.Failure(
                ErrorCodes.CapacityExceeded,
                $"Sức chứa tối đa ({request.MaxCapacity}) vượt quá sức chứa của phòng '{room.Name}' ({room.Capacity}).");

        // 3. Validate Coach role & active status
        var coach = await userRepo.GetByIdWithProfileAsync(request.CoachId, ct);
        if (!IsValidActiveCoach(coach))
            return ServiceResult<ClassSessionResponse>.Failure(
                ErrorCodes.CoachInvalid, "Huấn luyện viên không tồn tại, không hoạt động hoặc không có vai trò COACH.");

        // 4. Validate Room & Coach schedule overlap
        if (await sessionRepo.HasRoomConflictAsync(room.Id, startUtc, endUtc, excludeSessionId: null, ct))
            return ServiceResult<ClassSessionResponse>.Failure(
                ErrorCodes.RoomConflict, $"Phòng '{room.Name}' đã có buổi học khác trùng khung giờ này.");

        if (await sessionRepo.HasCoachConflictAsync(coach!.Id, startUtc, endUtc, excludeSessionId: null, ct))
            return ServiceResult<ClassSessionResponse>.Failure(
                ErrorCodes.CoachConflict, $"Huấn luyện viên '{coach.FullName}' đã có lịch dạy khác trùng khung giờ này.");

        var now = DateTimeOffset.UtcNow;
        var session = new ClassSession
        {
            ClassId       = cls.Id,
            CoachId       = coach.Id,
            RoomId        = room.Id,
            StartTime     = startUtc,
            EndTime       = endUtc,
            MaxCapacity   = request.MaxCapacity,
            EnrolledCount = 0,
            Status        = SessionStatus.Scheduled,
            Notes         = request.Notes?.Trim(),
            CreatedAt     = now,
            UpdatedAt     = now,
            Class         = cls,
            Coach         = coach,
            Room          = room,
        };

        try
        {
            await sessionRepo.AddAsync(session, ct);
            await sessionRepo.SaveChangesAsync(ct);
        }
        catch (ScheduleConflictException ex)
        {
            return MapExclusionConflict(ex.ConstraintName);
        }
        catch (Exception ex) when (TryExtractExclusionConflict(ex, out var constraintName))
        {
            return MapExclusionConflict(constraintName);
        }

        await auditLogRepo.LogAsync(
            actorId:    createdBy,
            action:     "CREATE_CLASS_SESSION",
            entityType: "ClassSession",
            entityId:   session.Id.ToString(),
            newValues:  JsonSerializer.Serialize(new
            {
                session.ClassId,
                session.CoachId,
                session.RoomId,
                StartTime = session.StartTime.ToString("O"),
                EndTime   = session.EndTime.ToString("O"),
                session.MaxCapacity,
            }),
            ct: ct);

        var loaded = await sessionRepo.GetByIdWithDetailsAsync(session.Id, ct) ?? session;
        return ServiceResult<ClassSessionResponse>.Success(ClassMapper.ToSessionResponse(loaded));
    }

    public async Task<ServiceResult<ClassSessionResponse>> UpdateSessionAsync(
        long sessionId, UpdateSessionRequest request, long actorId, CancellationToken ct = default)
    {
        var session = await sessionRepo.GetByIdWithDetailsAsync(sessionId, ct);
        if (session is null)
            return ServiceResult<ClassSessionResponse>.Failure(ErrorCodes.SessionNotFound, "Không tìm thấy buổi học.");

        if (session.Status is SessionStatus.Cancelled or SessionStatus.Completed)
            return ServiceResult<ClassSessionResponse>.Failure(
                ErrorCodes.SessionInvalidStatus,
                $"Không thể chỉnh sửa buổi học đã ở trạng thái '{session.Status}'.");

        var targetClassId   = request.ClassId ?? session.ClassId;
        var targetRoomId    = request.RoomId ?? session.RoomId;
        var targetCoachId   = request.CoachId ?? session.CoachId;
        var targetCapacity  = request.MaxCapacity ?? session.MaxCapacity;
        var targetStartUtc  = NormalizeToUtc(request.StartTime ?? session.StartTime);
        var targetEndUtc    = NormalizeToUtc(request.EndTime ?? session.EndTime);

        if (targetEndUtc <= targetStartUtc)
            return ServiceResult<ClassSessionResponse>.Failure(
                ErrorCodes.ValidationError, "Giờ kết thúc buổi học phải lớn hơn giờ bắt đầu.");

        if (targetCapacity < session.EnrolledCount)
            return ServiceResult<ClassSessionResponse>.Failure(
                ErrorCodes.ValidationError,
                $"Sức chứa mới ({targetCapacity}) không thể nhỏ hơn số học viên đã đăng ký ({session.EnrolledCount}).");

        var nowUtc        = DateTimeOffset.UtcNow;
        var started       = session.StartTime <= nowUtc;
        var classChanged  = targetClassId  != session.ClassId;
        var roomChanged   = targetRoomId   != session.RoomId;
        var coachChanged  = targetCoachId  != session.CoachId;
        var timeChanged   = targetStartUtc != NormalizeToUtc(session.StartTime) || targetEndUtc != NormalizeToUtc(session.EndTime);
        var targetStatus  = string.IsNullOrWhiteSpace(request.Status) ? session.Status : request.Status.Trim().ToUpperInvariant();

        // Buổi đã bắt đầu: chỉ được thay HLV (nghỉ đột xuất), ghi chú hoặc trạng thái.
        if (started && (classChanged || roomChanged || timeChanged))
            return ServiceResult<ClassSessionResponse>.Failure(
                ErrorCodes.SessionStarted,
                "Buổi học đã bắt đầu — chỉ được đổi huấn luyện viên, ghi chú hoặc trạng thái.");

        if (timeChanged && targetStartUtc <= nowUtc)
            return ServiceResult<ClassSessionResponse>.Failure(
                ErrorCodes.ValidationError, "Giờ bắt đầu mới của buổi học phải ở tương lai.");

        // Đã có người đặt mà chuyển sang lớp khác ⇒ hội viên bị đổi lớp không hay biết.
        if (classChanged && session.EnrolledCount > 0)
            return ServiceResult<ClassSessionResponse>.Failure(
                ErrorCodes.ValidationError,
                $"Buổi học đã có {session.EnrolledCount} người đặt nên không thể chuyển sang lớp khác. Hãy huỷ buổi này rồi tạo buổi mới cho lớp kia.");

        // Chỉ chuyển "Đang diễn ra" / "Hoàn thành" khi buổi học đã tới giờ.
        if (targetStatus != session.Status
            && targetStatus is SessionStatus.Ongoing or SessionStatus.Completed
            && targetStartUtc > nowUtc)
            return ServiceResult<ClassSessionResponse>.Failure(
                ErrorCodes.SessionInvalidStatus,
                "Buổi học chưa tới giờ bắt đầu nên chưa thể chuyển sang Đang diễn ra / Hoàn thành.");

        // 1. Lớp học: chỉ yêu cầu ACTIVE khi chuyển sang lớp khác — buổi đã xếp của lớp tạm dừng vẫn sửa được.
        var cls = !classChanged && session.Class is not null
            ? session.Class
            : await classRepo.GetByIdWithDetailsAsync(targetClassId, ct);

        if (cls is null)
            return ServiceResult<ClassSessionResponse>.Failure(ErrorCodes.ClassNotFound, "Không tìm thấy lớp học mẫu.");

        if (classChanged && cls.Status != ClassStatus.Active)
            return ServiceResult<ClassSessionResponse>.Failure(ErrorCodes.ClassInactive, "Lớp học mẫu đang ở trạng thái INACTIVE.");

        // 2. Phòng: chỉ yêu cầu ACTIVE khi đổi sang phòng khác (phòng đang bảo trì không chặn việc đổi HLV / giờ).
        var room = !roomChanged && session.Room is not null
            ? session.Room
            : await roomRepo.GetByIdAsync(targetRoomId, ct);
        if (room is null)
            return ServiceResult<ClassSessionResponse>.Failure(ErrorCodes.RoomNotFound, "Không tìm thấy phòng tập.");

        if (roomChanged && room.Status != RoomStatus.Active)
            return ServiceResult<ClassSessionResponse>.Failure(
                ErrorCodes.RoomInactive, $"Phòng tập '{room.Name}' hiện không ở trạng thái ACTIVE (hiện tại: {room.Status}).");

        if (targetCapacity > room.Capacity)
            return ServiceResult<ClassSessionResponse>.Failure(
                ErrorCodes.CapacityExceeded,
                $"Sức chứa tối đa ({targetCapacity}) vượt quá sức chứa của phòng '{room.Name}' ({room.Capacity}).");

        // 3. HLV: chỉ kiểm tra khi đổi HLV.
        var coach = !coachChanged && session.Coach is not null
            ? session.Coach
            : await userRepo.GetByIdWithProfileAsync(targetCoachId, ct);
        if (coach is null || (coachChanged && !IsValidActiveCoach(coach)))
            return ServiceResult<ClassSessionResponse>.Failure(
                ErrorCodes.CoachInvalid, "Huấn luyện viên không tồn tại, không hoạt động hoặc không có vai trò COACH.");

        // 4. Trùng lịch (loại trừ chính buổi đang sửa) — chỉ xét khi giờ / phòng / HLV thay đổi.
        if ((roomChanged || timeChanged)
            && await sessionRepo.HasRoomConflictAsync(room.Id, targetStartUtc, targetEndUtc, excludeSessionId: session.Id, ct))
            return ServiceResult<ClassSessionResponse>.Failure(
                ErrorCodes.RoomConflict, $"Phòng '{room.Name}' đã có buổi học khác trùng khung giờ này.");

        if ((coachChanged || timeChanged)
            && await sessionRepo.HasCoachConflictAsync(coach.Id, targetStartUtc, targetEndUtc, excludeSessionId: session.Id, ct))
            return ServiceResult<ClassSessionResponse>.Failure(
                ErrorCodes.CoachConflict, $"Huấn luyện viên '{coach.FullName}' đã có lịch dạy khác trùng khung giờ này.");

        var before = (session.StartTime, session.EndTime, RoomName: session.Room?.Name, session.RoomId, CoachName: session.Coach?.FullName, session.CoachId);

        session.ClassId     = cls.Id;
        session.Class       = cls;
        session.RoomId      = room.Id;
        session.Room        = room;
        session.CoachId     = coach.Id;
        session.Coach       = coach;
        session.StartTime   = targetStartUtc;
        session.EndTime     = targetEndUtc;
        session.MaxCapacity = targetCapacity;

        session.Status = targetStatus;

        if (request.Notes is not null)
            session.Notes = request.Notes.Trim();

        session.UpdatedAt = DateTimeOffset.UtcNow;

        // Báo cho hội viên đã giữ chỗ khi đổi giờ / phòng / HLV — lưu cùng transaction với buổi học.
        var changeLines = new List<string>();
        if (before.StartTime != targetStartUtc || before.EndTime != targetEndUtc)
            changeLines.Add($"Thời gian: {FormatSlot(before.StartTime, before.EndTime)} → {FormatSlot(targetStartUtc, targetEndUtc)}");
        if (before.RoomId != room.Id)
            changeLines.Add($"Phòng: {before.RoomName ?? "cũ"} → {room.Name}");
        if (before.CoachId != coach.Id)
            changeLines.Add($"Huấn luyện viên: {before.CoachName ?? "cũ"} → {coach.FullName}");

        if (changeLines.Count > 0 && session.EnrolledCount > 0)
        {
            var memberIds = await bookingRepo.GetBookedMemberIdsAsync(session.Id, ct);
            var now = DateTimeOffset.UtcNow;
            foreach (var memberId in memberIds)
            {
                await AddScheduleNotificationAsync(
                    memberId, actorId,
                    $"Lịch học thay đổi: {cls.Name}",
                    $"Buổi {cls.Name} bạn đã đặt có thay đổi:\n" + string.Join("\n", changeLines)
                        + "\nChỗ của bạn vẫn được giữ. Nếu không tham gia được, vui lòng huỷ đặt chỗ để nhận lại lượt.",
                    now, ct);
            }
        }

        try
        {
            sessionRepo.Update(session);
            await sessionRepo.SaveChangesAsync(ct);
        }
        catch (ScheduleConflictException ex)
        {
            return MapExclusionConflict(ex.ConstraintName);
        }
        catch (Exception ex) when (TryExtractExclusionConflict(ex, out var constraintName))
        {
            return MapExclusionConflict(constraintName);
        }

        await auditLogRepo.LogAsync(
            actorId:    actorId,
            action:     "UPDATE_CLASS_SESSION",
            entityType: "ClassSession",
            entityId:   session.Id.ToString(),
            newValues:  JsonSerializer.Serialize(new
            {
                session.ClassId,
                session.CoachId,
                session.RoomId,
                StartTime = session.StartTime.ToString("O"),
                EndTime   = session.EndTime.ToString("O"),
                session.MaxCapacity,
                session.Status,
            }),
            ct: ct);

        var loaded = await sessionRepo.GetByIdWithDetailsAsync(session.Id, ct) ?? session;
        return ServiceResult<ClassSessionResponse>.Success(ClassMapper.ToSessionResponse(loaded));
    }

    public Task<ServiceResult> CancelSessionAsync(
        long sessionId, long actorId, string? reason = null, CancellationToken ct = default) =>
        CancelSessionCoreAsync(sessionId, actorId, reason, coachAbsent: false, ct);

    public Task<ServiceResult> CancelSessionForCoachAbsenceAsync(
        long sessionId, long actorId, string? reason = null, CancellationToken ct = default) =>
        CancelSessionCoreAsync(sessionId, actorId, reason, coachAbsent: true, ct);

    /// <summary>
    /// Huỷ buổi: khoá dòng buổi học (cùng thứ tự khoá với đặt chỗ) để không lọt lượt đặt mới trong lúc huỷ.
    /// - Huỷ thường: chỉ huỷ được buổi CHƯA bắt đầu; huỷ các lượt BOOKED và hoàn lượt.
    /// - HLV vắng: huỷ được cả buổi đã bắt đầu (trong 24 giờ sau khi kết thúc); hoàn lượt cho mọi lượt chưa huỷ
    ///   (kể cả đã bị đánh vắng) vì buổi học không diễn ra do trung tâm.
    /// Lượt chỉ hoàn vào gói còn hiệu lực (ACTIVE/FROZEN); gói đã huỷ/hết hạn thì ghi nhận là không hoàn được.
    /// </summary>
    private async Task<ServiceResult> CancelSessionCoreAsync(
        long sessionId, long actorId, string? reason, bool coachAbsent, CancellationToken ct)
    {
        await using var tx = unitOfWork is null ? null : await unitOfWork.BeginTransactionAsync(ct);
        if (unitOfWork is not null && await sessionRepo.GetByIdForUpdateAsync(sessionId, ct) is null)
            return ServiceResult.Failure(ErrorCodes.SessionNotFound, "Không tìm thấy buổi học.");

        var session = await sessionRepo.GetByIdWithBookingsAsync(sessionId, ct);
        if (session is null)
            return ServiceResult.Failure(ErrorCodes.SessionNotFound, "Không tìm thấy buổi học.");

        if (session.Status == SessionStatus.Cancelled)
            return ServiceResult.Failure(ErrorCodes.SessionCancelled, "Buổi học này đã được hủy trước đó.");

        if (session.Status == SessionStatus.Completed)
            return ServiceResult.Failure(
                ErrorCodes.SessionInvalidStatus, "Không thể hủy buổi học đã hoàn thành (COMPLETED).");

        var now = DateTimeOffset.UtcNow;
        if (!coachAbsent && now >= session.StartTime)
            return ServiceResult.Failure(ErrorCodes.SessionStarted,
                "Buổi học đã bắt đầu nên không huỷ được. Nếu HLV không đến dạy, hãy đánh dấu HLV vắng ở màn Điểm danh HLV "
                + "và chọn huỷ buổi để hoàn lượt cho hội viên.");
        if (coachAbsent && now > session.EndTime + TimeSpan.FromHours(24))
            return ServiceResult.Failure(ErrorCodes.AttendanceNotOpen,
                "Đã quá 24 giờ sau khi buổi học kết thúc, không thể huỷ buổi.");

        var cancelReasonText = coachAbsent
            ? "HLV vắng — trung tâm hủy buổi học" + (string.IsNullOrWhiteSpace(reason) ? "." : $": {reason.Trim()}")
            : string.IsNullOrWhiteSpace(reason)
                ? "Trung tâm hủy lịch buổi học."
                : $"Trung tâm hủy lịch buổi học: {reason.Trim()}";

        // Huỷ thường: chỉ lượt đang giữ chỗ. HLV vắng: mọi lượt chưa huỷ (BOOKED / ATTENDED / NO_SHOW).
        var activeBookings = session.Bookings
            .Where(b => coachAbsent
                ? b.Status != BookingStatus.Cancelled
                : b.Status is BookingStatus.Booked or "CONFIRMED")
            .ToList();

        var refundedCount = 0;
        var refundedMembers = new HashSet<long>();
        var notRefundedMembers = new HashSet<long>();
        foreach (var booking in activeBookings)
        {
            booking.Status       = BookingStatus.Cancelled;
            booking.CancelledAt  = now;
            booking.CancelReason = cancelReasonText.Length > 255 ? cancelReasonText[..255] : cancelReasonText;

            if (booking.Subscription is { RemainingClasses: not null } sub)
            {
                if (SubscriptionQueue.CanReceiveRefundedClass(sub))
                {
                    sub.RemainingClasses += 1;
                    sub.UpdatedAt = now;
                    refundedCount++;
                    refundedMembers.Add(booking.MemberId);
                }
                else notRefundedMembers.Add(booking.MemberId);
            }
        }

        // Báo cho từng hội viên bị huỷ chỗ — lưu cùng transaction với việc huỷ.
        var className = session.Class?.Name ?? "lớp học";
        foreach (var booking in activeBookings.DistinctBy(b => b.MemberId))
        {
            var refundNote = refundedMembers.Contains(booking.MemberId)
                ? "\nLượt tập đã được hoàn lại vào gói của bạn."
                : notRefundedMembers.Contains(booking.MemberId)
                    ? "\nGói dùng để đặt buổi này đã hết hiệu lực nên không hoàn được lượt — vui lòng liên hệ lễ tân nếu cần hỗ trợ."
                    : "";
            await AddScheduleNotificationAsync(
                booking.MemberId, actorId,
                $"Buổi học bị huỷ: {className}",
                $"Buổi {className} lúc {FormatSlot(session.StartTime, session.EndTime)} đã bị trung tâm huỷ"
                    + (coachAbsent ? " do HLV vắng." : ".")
                    + (string.IsNullOrWhiteSpace(reason) ? "" : $"\nLý do: {reason.Trim()}")
                    + refundNote
                    + "\nBạn có thể đặt buổi khác trong lịch học.",
                now, ct);
        }

        session.Status        = SessionStatus.Cancelled;
        session.EnrolledCount = 0;
        session.UpdatedAt     = now;
        var noteText = coachAbsent ? $"[HLV VẮNG]{(string.IsNullOrWhiteSpace(reason) ? "" : $": {reason.Trim()}")}"
                     : string.IsNullOrWhiteSpace(reason) ? null : $"[HỦY LỊCH]: {reason.Trim()}";
        if (noteText is not null)
            session.Notes = string.IsNullOrWhiteSpace(session.Notes) ? noteText : $"{session.Notes} | {noteText}";

        sessionRepo.Update(session);
        await sessionRepo.SaveChangesAsync(ct);

        await auditLogRepo.LogAsync(
            actorId:    actorId,
            action:     coachAbsent ? "CANCEL_CLASS_SESSION_COACH_ABSENT" : "CANCEL_CLASS_SESSION",
            entityType: "ClassSession",
            entityId:   session.Id.ToString(),
            newValues:  JsonSerializer.Serialize(new
            {
                Status            = SessionStatus.Cancelled,
                Reason            = reason?.Trim(),
                CancelledBookings = activeBookings.Count,
                RefundedBookings  = refundedCount,
                NotRefunded       = notRefundedMembers.Count,
            }),
            ct: ct);

        if (tx is not null) await tx.CommitAsync(ct);
        return ServiceResult.Success();
    }

    // =========================================================================
    // BULK / RECURRING SESSIONS — xếp lịch lặp lại theo tuần
    // =========================================================================

    private const int MaxBulkOccurrences = 100;
    private const int MaxBulkRangeDays   = 184;   // ~6 tháng

    public async Task<ServiceResult<BulkCreateSessionsResponse>> BulkCreateSessionsAsync(
        BulkCreateSessionsRequest request, long actorId, CancellationToken ct = default)
    {
        static ServiceResult<BulkCreateSessionsResponse> Fail(string code, string msg) =>
            ServiceResult<BulkCreateSessionsResponse>.Failure(code, msg);

        // 0. Khoảng ngày & thứ trong tuần
        if (request.ToDate < request.FromDate)
            return Fail(ErrorCodes.ValidationError, "Ngày kết thúc phải sau hoặc bằng ngày bắt đầu.");
        if (request.ToDate.DayNumber - request.FromDate.DayNumber > MaxBulkRangeDays)
            return Fail(ErrorCodes.ValidationError, "Chỉ xếp lịch tối đa khoảng 6 tháng mỗi lần.");
        if (request.DaysOfWeek.Any(d => d is < 0 or > 6))
            return Fail(ErrorCodes.ValidationError, "Thứ trong tuần không hợp lệ (0 = Chủ nhật … 6 = Thứ 7).");

        // 1. Lớp học
        var cls = await classRepo.GetByIdWithDetailsAsync(request.ClassId, ct);
        if (cls is null)
            return Fail(ErrorCodes.ClassNotFound, "Không tìm thấy lớp học mẫu.");
        if (cls.Status != ClassStatus.Active)
            return Fail(ErrorCodes.ClassInactive, "Lớp học mẫu đang ở trạng thái INACTIVE.");
        if (cls.Sport is not null && !cls.Sport.IsActive)
            return Fail(ErrorCodes.SportInactive, "Bộ môn của lớp học đang ngừng hoạt động.");

        // 2. Phòng: lớp đã có phòng mặc định thì luôn dùng phòng đó (đổi cho cả lớp ở "Sửa lớp",
        //    chuyển riêng 1 buổi ở "Sửa buổi"); chỉ lớp chưa có phòng mới được chọn ở đây.
        if (cls.DefaultRoomId.HasValue && request.RoomId.HasValue && request.RoomId != cls.DefaultRoomId)
            return Fail(ErrorCodes.ValidationError,
                "Lớp đã có phòng mặc định — xếp lịch phải dùng phòng của lớp. Muốn đổi phòng, hãy sửa lớp.");
        var roomId = cls.DefaultRoomId ?? request.RoomId;
        if (roomId is null)
            return Fail(ErrorCodes.ValidationError, "Lớp chưa có phòng mặc định — vui lòng chọn phòng.");
        var room = await roomRepo.GetByIdAsync(roomId.Value, ct);
        if (room is null)
            return Fail(ErrorCodes.RoomNotFound, "Không tìm thấy phòng tập.");
        if (room.Status != RoomStatus.Active)
            return Fail(ErrorCodes.RoomInactive, $"Phòng tập '{room.Name}' hiện không ở trạng thái ACTIVE.");

        var capacity = request.MaxCapacity ?? Math.Min(cls.DefaultCapacity, room.Capacity);
        if (capacity > room.Capacity)
            return Fail(ErrorCodes.CapacityExceeded,
                $"Sức chứa ({capacity}) vượt quá sức chứa của phòng '{room.Name}' ({room.Capacity}).");

        // 3. HLV (mặc định của lớp nếu không chọn)
        var coachId = request.CoachId ?? cls.DefaultCoachId;
        if (coachId is null)
            return Fail(ErrorCodes.ValidationError, "Lớp chưa có HLV mặc định — vui lòng chọn huấn luyện viên.");
        var coach = await userRepo.GetByIdWithProfileAsync(coachId.Value, ct);
        if (!IsValidActiveCoach(coach))
            return Fail(ErrorCodes.CoachInvalid, "Huấn luyện viên không tồn tại, không hoạt động hoặc không có vai trò COACH.");

        // 4. Sinh các buổi theo giờ VN
        var duration = request.DurationMinutes ?? cls.DurationMinutes;
        var days     = request.DaysOfWeek.ToHashSet();
        var slots    = new List<(DateTimeOffset Start, DateTimeOffset End)>();
        for (var d = request.FromDate; d <= request.ToDate; d = d.AddDays(1))
        {
            if (!days.Contains((int)d.DayOfWeek)) continue;
            var start = NormalizeToUtc(new DateTimeOffset(d.ToDateTime(request.StartTime), VietnamClock.Offset));
            slots.Add((start, start.AddMinutes(duration)));
        }

        if (slots.Count == 0)
            return Fail(ErrorCodes.ValidationError, "Không có ngày nào khớp với các thứ đã chọn trong khoảng này.");
        if (slots.Count > MaxBulkOccurrences)
            return Fail(ErrorCodes.ValidationError,
                $"Tối đa {MaxBulkOccurrences} buổi mỗi lần (đang là {slots.Count}). Hãy thu hẹp khoảng ngày.");

        // 5. Kiểm tra từng buổi — buổi lỗi bị bỏ qua, không chặn cả đợt
        var now   = DateTimeOffset.UtcNow;
        var items = new List<BulkSessionItem>(slots.Count);
        var toCreate = new List<ClassSession>();
        foreach (var (start, end) in slots)
        {
            string result; string? message = null;
            if (start <= now)
                (result, message) = ("PAST", "Đã qua thời điểm này.");
            else if (await sessionRepo.HasRoomConflictAsync(room.Id, start, end, null, ct))
                (result, message) = ("ROOM_CONFLICT", $"Phòng '{room.Name}' đã có buổi khác.");
            else if (await sessionRepo.HasCoachConflictAsync(coach!.Id, start, end, null, ct))
                (result, message) = ("COACH_CONFLICT", $"HLV '{coach.FullName}' đã có lịch dạy khác.");
            else
            {
                result = request.DryRun ? "OK" : "CREATED";
                if (!request.DryRun)
                    toCreate.Add(new ClassSession
                    {
                        ClassId = cls.Id, CoachId = coach!.Id, RoomId = room.Id,
                        StartTime = start, EndTime = end, MaxCapacity = capacity, EnrolledCount = 0,
                        Status = SessionStatus.Scheduled, Notes = request.Notes?.Trim(),
                        CreatedAt = now, UpdatedAt = now,
                    });
            }
            items.Add(new BulkSessionItem { StartTime = start, EndTime = end, Result = result, Message = message });
        }

        // 6. Ghi DB một lần (nguyên tử): nếu ràng buộc CSDL bắt được trùng lịch do race ⇒ không tạo buổi nào
        if (!request.DryRun && toCreate.Count > 0)
        {
            try
            {
                foreach (var s in toCreate) await sessionRepo.AddAsync(s, ct);
                await sessionRepo.SaveChangesAsync(ct);
            }
            catch (Exception ex) when (ex is ScheduleConflictException || TryExtractExclusionConflict(ex, out _))
            {
                return Fail(ErrorCodes.ScheduleConflict,
                    "Lịch vừa thay đổi trong lúc xếp — vui lòng xem trước lại rồi thử lần nữa.");
            }

            // Gắn SessionId cho các buổi vừa tạo (cùng thứ tự)
            var byStart = toCreate.ToDictionary(s => s.StartTime, s => s.Id);
            items = items.Select(i => i.Result == "CREATED"
                ? new BulkSessionItem { StartTime = i.StartTime, EndTime = i.EndTime, Result = i.Result, SessionId = byStart[i.StartTime] }
                : i).ToList();

            await auditLogRepo.LogAsync(
                actorId:    actorId,
                action:     "BULK_CREATE_CLASS_SESSIONS",
                entityType: "Class",
                entityId:   cls.Id.ToString(),
                newValues:  JsonSerializer.Serialize(new
                {
                    CoachId = coach!.Id, RoomId = room.Id, MaxCapacity = capacity, DurationMinutes = duration,
                    FromDate = request.FromDate.ToString("O"), ToDate = request.ToDate.ToString("O"),
                    request.DaysOfWeek, StartTime = request.StartTime.ToString("HH:mm"),
                    Created = toCreate.Count, SessionIds = toCreate.Select(s => s.Id),
                }),
                ct: ct);
        }

        var okCount = items.Count(i => i.Result is "OK" or "CREATED");
        return ServiceResult<BulkCreateSessionsResponse>.Success(new BulkCreateSessionsResponse
        {
            DryRun          = request.DryRun,
            Total           = items.Count,
            Ok              = okCount,
            Skipped         = items.Count - okCount,
            CoachId         = coach!.Id,
            CoachName       = coach.FullName,
            RoomId          = room.Id,
            RoomName        = room.Name,
            MaxCapacity     = capacity,
            DurationMinutes = duration,
            Items           = items,
        });
    }

    // =========================================================================
    // HELPERS
    // =========================================================================

    private static DateTimeOffset NormalizeToUtc(DateTimeOffset value)
    {
        // Đảm bảo Offset = 0 (UTC) tương thích tuyệt đối với cột TIMESTAMPTZ của PostgreSQL / Npgsql
        var utcDateTime = DateTime.SpecifyKind(value.UtcDateTime, DateTimeKind.Utc);
        return new DateTimeOffset(utcDateTime, TimeSpan.Zero);
    }

    private static bool IsValidActiveCoach(User? user) =>
        user is not null &&
        user.Status == UserStatus.Active &&
        user.Role?.Code == RoleCodes.Coach;

    /// <summary>Thêm (chưa lưu) thông báo SCHEDULE_CHANGE — caller SaveChanges cùng thay đổi lịch.</summary>
    private Task AddScheduleNotificationAsync(
        long memberId, long actorId, string title, string message, DateTimeOffset now, CancellationToken ct) =>
        notifRepo.AddAsync(new Notification
        {
            UserId     = memberId,
            CreatedBy  = actorId,
            Title      = title,
            Message    = message,
            Type       = NotificationType.ScheduleChange,
            RelatedUrl = "/app/schedule",
            IsRead     = false,
            CreatedAt  = now,
        }, ct);

    private static readonly string[] VnWeekdays = ["CN", "T2", "T3", "T4", "T5", "T6", "T7"];

    /// <summary>"T7 05/12 07:00–08:00" theo giờ Việt Nam.</summary>
    private static string FormatSlot(DateTimeOffset startUtc, DateTimeOffset endUtc)
    {
        var s = startUtc.ToOffset(VietnamClock.Offset);
        var e = endUtc.ToOffset(VietnamClock.Offset);
        return $"{VnWeekdays[(int)s.DayOfWeek]} {s:dd/MM HH:mm}–{e:HH:mm}";
    }

    private static ServiceResult<ClassSessionResponse> MapExclusionConflict(string? constraintName) =>
        constraintName switch
        {
            "ex_room_schedule_overlap"  => ServiceResult<ClassSessionResponse>.Failure(
                ErrorCodes.RoomConflict, "Phòng tập đã có buổi học khác giao thời gian (chặn bởi ràng buộc CSDL 23P01)."),
            "ex_coach_schedule_overlap" => ServiceResult<ClassSessionResponse>.Failure(
                ErrorCodes.CoachConflict, "Huấn luyện viên đã có lịch dạy khác giao thời gian (chặn bởi ràng buộc CSDL 23P01)."),
            _ => ServiceResult<ClassSessionResponse>.Failure(
                ErrorCodes.ScheduleConflict, "Lịch buổi học bị trùng khung giờ phòng tập hoặc huấn luyện viên (23P01)."),
        };

    private static bool HasSqlState(Exception ex, string state)
    {
        for (var curr = ex; curr is not null; curr = curr.InnerException)
            if (curr.GetType().GetProperty("SqlState")?.GetValue(curr) as string == state)
                return true;
        return false;
    }

    private static bool TryExtractExclusionConflict(Exception ex, out string? constraintName)
    {
        constraintName = null;
        for (var curr = ex; curr is not null; curr = curr.InnerException)
        {
            var type = curr.GetType();
            var sqlState = type.GetProperty("SqlState")?.GetValue(curr) as string;
            if (sqlState == "23P01")
            {
                constraintName = type.GetProperty("ConstraintName")?.GetValue(curr) as string;
                return true;
            }
        }

        return false;
    }
}
