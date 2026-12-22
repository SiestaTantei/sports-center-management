using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Coach;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Application.Services.Implementations;

/// <summary>Ghi nhận kết quả & đánh giá buổi tập của Huấn luyện viên.</summary>
public sealed class SessionResultService(
    ISessionResultRepository resultRepo,
    IClassSessionRepository sessionRepo,
    IUserRepository userRepo,
    IClassBookingRepository? bookingRepo = null) : ISessionResultService
{
    public async Task<ServiceResult<SessionResultResponse>> RecordAsync(
        long sessionId, CreateSessionResultRequest request, long coachId, CancellationToken ct = default)
    {
        var session = await sessionRepo.GetByIdAsync(sessionId, ct);
        if (session is null)
            return ServiceResult<SessionResultResponse>.Failure("SESSION_RESULT_NOT_FOUND", "Không tìm thấy buổi học.");
        if (session.CoachId != coachId)
            return ServiceResult<SessionResultResponse>.Failure(ErrorCodes.Forbidden, "Bạn chỉ đánh giá buổi học do mình phụ trách.");

        if (request.PerformanceScore is not null &&
            (request.PerformanceScore < 1 || request.PerformanceScore > 5))
        {
            return ServiceResult<SessionResultResponse>.Failure(ErrorCodes.ValidationError, "Điểm đánh giá phải trong khoảng 1–5.");
        }

        if (session.Status == SessionStatus.Cancelled)
            return ServiceResult<SessionResultResponse>.Failure(ErrorCodes.SessionCancelled, "Buổi học đã bị huỷ, không thể đánh giá.");
        if (DateTimeOffset.UtcNow < session.StartTime)
            return ServiceResult<SessionResultResponse>.Failure(ErrorCodes.AttendanceNotOpen, "Chỉ đánh giá được sau khi buổi học đã bắt đầu.");

        var status = string.IsNullOrWhiteSpace(request.AttendanceStatus)
            ? BookingStatus.Attended
            : request.AttendanceStatus.Trim();

        // Chỉ đánh giá hội viên thực sự có lượt đặt ở buổi này; trạng thái có mặt / vắng lấy theo điểm danh,
        // không cho nhập tay khác đi (tránh "có mặt" trong kết quả nhưng lượt đặt bị đánh vắng).
        if (bookingRepo is not null)
        {
            var booking = await bookingRepo.GetLatestBySessionAndMemberAsync(sessionId, request.MemberId, ct);
            if (booking is null || booking.Status == BookingStatus.Cancelled)
                return ServiceResult<SessionResultResponse>.Failure(ErrorCodes.BookingNotFound,
                    "Hội viên này không có lượt đặt ở buổi học này nên không thể đánh giá.");
            if (booking.Status == BookingStatus.Booked)
                return ServiceResult<SessionResultResponse>.Failure(ErrorCodes.BookingInvalidStatus,
                    "Hãy điểm danh hội viên (có mặt / vắng) trước khi ghi kết quả buổi tập.");
            status = booking.Status;
        }

        var now = DateTimeOffset.UtcNow;
        var existing = await resultRepo.GetAsync(sessionId, request.MemberId, ct);
        if (existing is null)
        {
            existing = new SessionResult
            {
                SessionId = sessionId,
                MemberId = request.MemberId,
                CoachId = coachId,
                AttendanceStatus = status,
                PerformanceScore = request.PerformanceScore,
                CoachFeedback = request.CoachFeedback?.Trim(),
                ProgressNote = request.ProgressNote?.Trim(),
                CreatedAt = now,
                UpdatedAt = now,
            };
            await resultRepo.AddAsync(existing, ct);
        }
        else
        {
            existing.AttendanceStatus = status;
            existing.PerformanceScore = request.PerformanceScore;
            existing.CoachFeedback = request.CoachFeedback?.Trim();
            existing.ProgressNote = request.ProgressNote?.Trim();
            existing.UpdatedAt = now;
            resultRepo.Update(existing);
        }
        await resultRepo.SaveChangesAsync(ct);

        var member = await userRepo.GetByIdAsync(request.MemberId, ct);
        var memberName = member?.FullName;

        // EF đã gán Id (identity) sau SaveChanges ở trên; dùng trực tiếp `existing`.
        return ServiceResult<SessionResultResponse>.Success(new SessionResultResponse
        {
            ResultId = existing.Id,
            SessionId = existing.SessionId,
            SessionStartTime = session.StartTime,
            MemberId = existing.MemberId,
            MemberName = memberName,
            CoachId = existing.CoachId,
            AttendanceStatus = existing.AttendanceStatus,
            PerformanceScore = existing.PerformanceScore,
            CoachFeedback = existing.CoachFeedback,
            ProgressNote = existing.ProgressNote,
            CreatedAt = existing.CreatedAt,
        });
    }

    public async Task<ServiceResult<IReadOnlyList<SessionResultResponse>>> GetBySessionAsync(
        long sessionId, long coachId, CancellationToken ct = default, string? actorRole = null)
    {
        var session = await sessionRepo.GetByIdAsync(sessionId, ct);
        if (session is null)
            return ServiceResult<IReadOnlyList<SessionResultResponse>>.Failure("SESSION_RESULT_NOT_FOUND", "Không tìm thấy buổi học.");
        // Quản lý / lễ tân xem được mọi buổi; HLV chỉ xem buổi mình phụ trách.
        var isStaff = actorRole is RoleCodes.CenterManager or RoleCodes.Receptionist;
        if (!isStaff && session.CoachId != coachId)
            return ServiceResult<IReadOnlyList<SessionResultResponse>>.Failure(ErrorCodes.Forbidden, "Bạn không có quyền xem kết quả buổi này.");

        var results = await resultRepo.GetBySessionAsync(sessionId, ct);
        var memberIds = results.Select(x => x.MemberId).Distinct().ToList();
        var names = new Dictionary<long, string>();
        foreach (var mId in memberIds)
        {
            var m = await userRepo.GetByIdAsync(mId, ct);
            names[mId] = m?.FullName ?? string.Empty;
        }

        return ServiceResult<IReadOnlyList<SessionResultResponse>>.Success(results.Select(r => new SessionResultResponse
        {
            ResultId = r.Id,
            SessionId = r.SessionId,
            SessionStartTime = session.StartTime,
            MemberId = r.MemberId,
            MemberName = names.TryGetValue(r.MemberId, out var n) ? n : string.Empty,
            CoachId = r.CoachId,
            AttendanceStatus = r.AttendanceStatus,
            PerformanceScore = r.PerformanceScore,
            CoachFeedback = r.CoachFeedback,
            ProgressNote = r.ProgressNote,
            CreatedAt = r.CreatedAt,
        }).ToList());
    }

    public async Task<ServiceResult<IReadOnlyList<SessionResultResponse>>> GetByMemberAsync(
        long memberId, CancellationToken ct = default)
    {
        var results = await resultRepo.GetByMemberAsync(memberId, ct);
        var member = await userRepo.GetByIdAsync(memberId, ct);
        var memberName = member?.FullName;

        // Điền thời điểm buổi tập để HLV xem lại đánh giá theo từng buổi (màn "review học viên").
        var sessionStarts = new Dictionary<long, DateTimeOffset>();
        foreach (var sessionId in results.Select(r => r.SessionId).Distinct())
        {
            var session = await sessionRepo.GetByIdAsync(sessionId, ct);
            if (session is not null) sessionStarts[sessionId] = session.StartTime;
        }

        var items = results
            .Select(r => new SessionResultResponse
            {
                ResultId = r.Id,
                SessionId = r.SessionId,
                SessionStartTime = sessionStarts.TryGetValue(r.SessionId, out var start) ? start : null,
                MemberId = r.MemberId,
                MemberName = memberName,
                CoachId = r.CoachId,
                AttendanceStatus = r.AttendanceStatus,
                PerformanceScore = r.PerformanceScore,
                CoachFeedback = r.CoachFeedback,
                ProgressNote = r.ProgressNote,
                CreatedAt = r.CreatedAt,
            })
            .OrderByDescending(r => r.SessionStartTime ?? r.CreatedAt)
            .ToList();

        return ServiceResult<IReadOnlyList<SessionResultResponse>>.Success(items);
    }
}
