using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.CoachAttendances;

namespace SportsCenterManagement.Application.Services.Interfaces;

/// <summary>Điểm danh HLV theo từng buổi dạy (Lễ tân / Quản lý).</summary>
public interface ICoachAttendanceService
{
    Task<ServiceResult<CoachAttendanceListResponse>> GetByDateAsync(CoachAttendanceQuery query, CancellationToken ct = default);
    Task<ServiceResult<CoachAttendanceItem>> MarkPresentAsync(long sessionId, string? note, long staffId, CancellationToken ct = default, DateTimeOffset? arrivedAt = null);
    Task<ServiceResult<CoachAttendanceItem>> MarkAbsentAsync(long sessionId, string? note, long staffId, CancellationToken ct = default, bool cancelSession = false);
}
