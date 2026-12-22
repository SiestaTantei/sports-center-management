using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Classes.Queries;
using SportsCenterManagement.Application.DTOs.Classes.Requests;
using SportsCenterManagement.Application.DTOs.Classes.Responses;

namespace SportsCenterManagement.Application.Services.Interfaces;

public interface IClassService
{
    // ── Class Templates (Lớp mẫu) ─────────────────────────────────────────────
    Task<ServiceResult<PagedResult<ClassResponse>>> GetClassesPagedAsync(ClassFilterQuery query, CancellationToken ct = default);
    Task<ServiceResult<IReadOnlyList<ClassResponse>>> GetAllActiveClassesAsync(CancellationToken ct = default);
    Task<ServiceResult<ClassResponse>> GetClassByIdAsync(int classId, CancellationToken ct = default);
    Task<ServiceResult<ClassResponse>> CreateClassAsync(CreateClassRequest request, long actorId, CancellationToken ct = default);
    Task<ServiceResult<ClassResponse>> UpdateClassAsync(int classId, UpdateClassRequest request, long actorId, CancellationToken ct = default);
    Task<ServiceResult<RoomMoveResponse>> PreviewRoomMoveAsync(int classId, int roomId, DateOnly? fromDate, CancellationToken ct = default);
    Task<ServiceResult> DeactivateClassAsync(int classId, long actorId, CancellationToken ct = default, bool cancelUpcomingSessions = false);
    Task<ServiceResult> DeleteClassPermanentlyAsync(int classId, long actorId, CancellationToken ct = default);

    // ── Class Sessions (Lịch buổi học) ────────────────────────────────────────
    Task<ServiceResult<PagedResult<ClassSessionResponse>>> GetSessionsAsync(SessionFilterQuery query, CancellationToken ct = default);
    Task<ServiceResult<ClassSessionResponse>> GetSessionByIdAsync(long sessionId, CancellationToken ct = default);
    Task<ServiceResult<ClassSessionResponse>> CreateSessionAsync(CreateSessionRequest request, long createdBy, CancellationToken ct = default);
    Task<ServiceResult<BulkCreateSessionsResponse>> BulkCreateSessionsAsync(BulkCreateSessionsRequest request, long actorId, CancellationToken ct = default);
    Task<ServiceResult<ClassSessionResponse>> UpdateSessionAsync(long sessionId, UpdateSessionRequest request, long actorId, CancellationToken ct = default);
    Task<ServiceResult> CancelSessionAsync(long sessionId, long actorId, string? reason = null, CancellationToken ct = default);
    /// <summary>HLV vắng: huỷ buổi (kể cả đã bắt đầu), hoàn lượt mọi lượt chưa huỷ và báo hội viên.</summary>
    Task<ServiceResult> CancelSessionForCoachAbsenceAsync(long sessionId, long actorId, string? reason = null, CancellationToken ct = default);
}
