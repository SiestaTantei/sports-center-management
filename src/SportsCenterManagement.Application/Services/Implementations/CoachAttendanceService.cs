using System.Text.Json;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.CoachAttendances;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Application.Services.Implementations;

/// <summary>
/// Điểm danh HLV theo từng buổi dạy — Lễ tân / Quản lý ghi nhận tại quầy.
/// <list type="bullet">
/// <item>Có mặt: mở từ 30 phút trước giờ học; đến sau giờ bắt đầu quá 5 phút ⇒ LATE.</item>
/// <item>Vắng: chỉ sau khi buổi học đã bắt đầu.</item>
/// <item>Khoá sổ 24 giờ sau khi buổi học kết thúc; trong khung được sửa qua lại.</item>
/// </list>
/// </summary>
public sealed class CoachAttendanceService(
    ICoachAttendanceRepository attendanceRepo,
    IClassSessionRepository    sessionRepo,
    IAuditLogRepository        auditLogRepo,
    IClassService?             classService = null) : ICoachAttendanceService
{
    private static readonly TimeSpan OpensBefore    = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan LateAfter      = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan ClosesAfterEnd = TimeSpan.FromHours(24);

    public async Task<ServiceResult<CoachAttendanceListResponse>> GetByDateAsync(
        CoachAttendanceQuery query, CancellationToken ct = default)
    {
        var date     = query.Date ?? VietnamClock.Today;
        var startUtc = VietnamClock.StartOfDay(date);
        var endUtc   = VietnamClock.StartOfDay(date.AddDays(1));

        var sessions    = await attendanceRepo.GetSessionsInRangeAsync(startUtc, endUtc, query.Keyword, ct);
        var attendances = await attendanceRepo.GetBySessionIdsAsync(sessions.Select(s => s.Id).ToList(), ct);
        var bySession   = attendances.ToDictionary(a => a.SessionId);

        var items = sessions
            .Select(s => ToItem(s, bySession.GetValueOrDefault(s.Id), bySession.GetValueOrDefault(s.Id)?.RecordedByStaff?.FullName))
            .ToList();

        return ServiceResult<CoachAttendanceListResponse>.Success(new CoachAttendanceListResponse
        {
            Date    = date,
            Total   = items.Count,
            Present = items.Count(i => i.Status == CoachAttendanceStatus.Present),
            Late    = items.Count(i => i.Status == CoachAttendanceStatus.Late),
            Absent  = items.Count(i => i.Status == CoachAttendanceStatus.Absent),
            Pending = items.Count(i => i.Status is null),
            Items   = items,
        });
    }

    public Task<ServiceResult<CoachAttendanceItem>> MarkPresentAsync(
        long sessionId, string? note, long staffId, CancellationToken ct = default, DateTimeOffset? arrivedAt = null) =>
        MarkAsync(sessionId, absent: false, note, staffId, arrivedAt, ct);

    public async Task<ServiceResult<CoachAttendanceItem>> MarkAbsentAsync(
        long sessionId, string? note, long staffId, CancellationToken ct = default, bool cancelSession = false)
    {
        var result = await MarkAsync(sessionId, absent: true, note, staffId, null, ct);
        if (!result.IsSuccess || !cancelSession || classService is null)
            return result;

        // HLV vắng, không có người dạy thay ⇒ huỷ buổi: hoàn lượt mọi hội viên đã đặt và gửi thông báo.
        var cancel = await classService.CancelSessionForCoachAbsenceAsync(sessionId, staffId, note, ct);
        if (!cancel.IsSuccess)
            return Fail(cancel.ErrorCode!, $"Đã ghi HLV vắng nhưng chưa huỷ được buổi: {cancel.ErrorMessage}");

        var session = await sessionRepo.GetByIdWithDetailsAsync(sessionId, ct);
        var record  = await attendanceRepo.GetBySessionIdAsync(sessionId, ct);
        return ServiceResult<CoachAttendanceItem>.Success(ToItem(session!, record, null));
    }

    private async Task<ServiceResult<CoachAttendanceItem>> MarkAsync(
        long sessionId, bool absent, string? note, long staffId, DateTimeOffset? arrivedAt, CancellationToken ct)
    {
        var session = await sessionRepo.GetByIdWithDetailsAsync(sessionId, ct);
        if (session is null)
            return Fail(ErrorCodes.SessionNotFound, "Không tìm thấy buổi dạy.");
        if (session.Status == SessionStatus.Cancelled)
            return Fail(ErrorCodes.SessionCancelled, "Buổi dạy đã bị huỷ, không thể điểm danh HLV.");

        var now    = DateTimeOffset.UtcNow;
        var opens  = absent ? session.StartTime : session.StartTime - OpensBefore;
        var closes = session.EndTime + ClosesAfterEnd;

        if (now < opens)
            return Fail(ErrorCodes.AttendanceNotOpen, absent
                ? "Chỉ đánh dấu HLV vắng sau khi buổi dạy đã bắt đầu."
                : $"Chỉ điểm danh HLV được từ {OpensBefore.TotalMinutes:0} phút trước giờ dạy.");
        if (now > closes)
            return Fail(ErrorCodes.AttendanceNotOpen,
                $"Đã khoá sổ điểm danh ({ClosesAfterEnd.TotalHours:0} giờ sau khi buổi dạy kết thúc).");

        var existing  = await attendanceRepo.GetBySessionIdAsync(sessionId, ct);
        var oldStatus = existing?.Status;
        var trimmed   = string.IsNullOrWhiteSpace(note) ? null : note.Trim();

        // Đã có mặt/muộn mà bấm "Có mặt" lại ⇒ giữ nguyên giờ đến ban đầu (idempotent)
        if (!absent && arrivedAt is null && existing is not null && existing.Status != CoachAttendanceStatus.Absent)
        {
            if (trimmed is not null && trimmed != existing.Note)
            {
                existing.Note      = trimmed;
                existing.UpdatedAt = now;
                await attendanceRepo.SaveChangesAsync(ct);
            }
            return ServiceResult<CoachAttendanceItem>.Success(ToItem(session, existing, null));
        }
        if (absent && existing?.Status == CoachAttendanceStatus.Absent)
            return ServiceResult<CoachAttendanceItem>.Success(ToItem(session, existing, null));

        // Đi muộn tính theo giờ HLV đến thực tế (lễ tân nhập bù sau giờ học vẫn đúng), không theo giờ bấm.
        var arrival = arrivedAt ?? now;
        if (!absent && arrivedAt is not null)
        {
            if (arrival > now)
                return Fail(ErrorCodes.ValidationError, "Giờ đến không được ở tương lai.");
            if (arrival < session.StartTime - OpensBefore || arrival > session.EndTime)
                return Fail(ErrorCodes.ValidationError,
                    $"Giờ đến phải trong khoảng từ {OpensBefore.TotalMinutes:0} phút trước giờ dạy tới lúc buổi dạy kết thúc.");
        }

        var newStatus = absent
            ? CoachAttendanceStatus.Absent
            : arrival > session.StartTime + LateAfter ? CoachAttendanceStatus.Late : CoachAttendanceStatus.Present;

        var record = existing ?? new CoachAttendance { SessionId = session.Id, CreatedAt = now };
        record.CoachId     = session.CoachId;
        record.Status      = newStatus;
        record.CheckedInAt = absent ? null : arrival;
        record.RecordedBy  = staffId;
        record.Note        = trimmed ?? record.Note;
        record.UpdatedAt   = now;

        if (existing is null)
            await attendanceRepo.AddAsync(record, ct);

        try
        {
            await attendanceRepo.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (IsUniqueViolation(ex))
        {
            return Fail(ErrorCodes.Conflict, "Buổi dạy này vừa được người khác điểm danh. Vui lòng tải lại.");
        }

        await auditLogRepo.LogAsync(
            actorId:    staffId,
            action:     absent ? "COACH_ATTENDANCE_ABSENT" : "COACH_ATTENDANCE_PRESENT",
            entityType: "CoachAttendance",
            entityId:   record.Id.ToString(),
            oldValues:  oldStatus is null ? null : JsonSerializer.Serialize(new { Status = oldStatus }),
            newValues:  JsonSerializer.Serialize(new { record.SessionId, record.CoachId, record.Status, record.CheckedInAt }),
            ct: ct);

        return ServiceResult<CoachAttendanceItem>.Success(ToItem(session, record, null));
    }

    private static CoachAttendanceItem ToItem(ClassSession s, CoachAttendance? a, string? recordedByName) => new()
    {
        SessionId      = s.Id,
        ClassName      = s.Class?.Name ?? string.Empty,
        RoomName       = s.Room?.Name ?? string.Empty,
        StartTime      = s.StartTime,
        EndTime        = s.EndTime,
        SessionStatus  = s.Status,
        CoachId        = s.CoachId,
        CoachName      = s.Coach?.FullName ?? string.Empty,
        CoachPhone     = s.Coach?.Phone ?? string.Empty,
        CoachAvatarUrl = s.Coach?.AvatarUrl,
        AttendanceId   = a?.Id,
        Status         = a?.Status,
        CheckedInAt    = a?.CheckedInAt,
        LateMinutes    = a is { Status: CoachAttendanceStatus.Late, CheckedInAt: not null }
            ? (int)Math.Floor((a.CheckedInAt.Value - s.StartTime).TotalMinutes)
            : null,
        RecordedByName = recordedByName ?? a?.RecordedByStaff?.FullName,
        Note           = a?.Note,
    };

    private static ServiceResult<CoachAttendanceItem> Fail(string code, string message) =>
        ServiceResult<CoachAttendanceItem>.Failure(code, message);

    private static bool IsUniqueViolation(Exception ex)
    {
        for (var curr = ex; curr is not null; curr = curr.InnerException)
            if (curr.GetType().GetProperty("SqlState")?.GetValue(curr) as string == "23505")
                return true;
        return false;
    }
}
