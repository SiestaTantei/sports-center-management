using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Bookings.Responses;
using SportsCenterManagement.Application.DTOs.Coach;
using SportsCenterManagement.Application.DTOs.Users.Responses;
using SportsCenterManagement.Application.Mappers;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Application.Services.Implementations;

/// <summary>Năng lực của Huấn luyện viên theo spec: roster buổi học + hồ sơ/mục tiêu tập luyện học viên.</summary>
public sealed class CoachService(
    IClassSessionRepository sessionRepo,
    IUserRepository userRepo) : ICoachService
{
    public async Task<ServiceResult<IReadOnlyList<UserResponse>>> GetDirectoryAsync(CancellationToken ct = default)
    {
        var coaches = await userRepo.GetActiveCoachesAsync(ct);
        return ServiceResult<IReadOnlyList<UserResponse>>.Success(coaches.Select(UserMapper.ToResponse).ToList());
    }

    public async Task<ServiceResult<SessionRosterResponse>> GetSessionRosterAsync(
        long sessionId, long coachId, string actorRole, CancellationToken ct = default)
    {
        var isCoach = actorRole == RoleCodes.Coach;

        var session = await sessionRepo.GetByIdWithBookingsAsync(sessionId, ct);
        if (session is null)
            return ServiceResult<SessionRosterResponse>.Failure(
                ErrorCodes.SessionNotFound, "Không tìm thấy buổi học.");

        if (isCoach && session.CoachId != coachId)
            return ServiceResult<SessionRosterResponse>.Failure(
                ErrorCodes.Forbidden, "Bạn chỉ xem danh sách học viên của buổi mình phụ trách.");

        // Bộ nhớ đệm tên học viên (navigation Member không eager-load) — roster nhỏ nên N tra cứu chấp nhận được.
        var nameCache = new Dictionary<long, string>();
        async Task<string> ResolveNameAsync(long memberId)
        {
            if (nameCache.TryGetValue(memberId, out var cached)) return cached;
            var member = await userRepo.GetByIdAsync(memberId, ct);
            var name = member?.FullName ?? string.Empty;
            nameCache[memberId] = name;
            return name;
        }

        var roster = new List<SessionRosterEntryResponse>();
        foreach (var b in session.Bookings.Where(x => x.Status != BookingStatus.Cancelled))
        {
            roster.Add(new SessionRosterEntryResponse
            {
                BookingId = b.Id,
                MemberId = b.MemberId,
                MemberName = await ResolveNameAsync(b.MemberId),
                Status = b.Status,
                CheckedInAt = b.CheckedInAt,
            });
        }

        return ServiceResult<SessionRosterResponse>.Success(new SessionRosterResponse
        {
            SessionId = session.Id,
            ClassName = session.Class?.Name ?? string.Empty,
            StartTime = session.StartTime,
            EndTime = session.EndTime,
            MaxCapacity = session.MaxCapacity,
            EnrolledCount = session.EnrolledCount,
            Members = roster,
        });
    }

    public async Task<ServiceResult<UserResponse>> GetMemberProfileForCoachAsync(
        long memberId, long coachId, CancellationToken ct = default)
    {
        // Chỉ cho phép xem học viên có ít nhất một lần đặt chỗ trong lớp do HLV phụ trách.
        var memberInCoachClasses = await sessionRepo.HasMemberInCoachSessionsAsync(coachId, memberId, ct);
        if (!memberInCoachClasses)
            return ServiceResult<UserResponse>.Failure(
                ErrorCodes.Forbidden, "Học viên này không thuộc lớp bạn phụ trách.");

        var user = await userRepo.GetByIdWithProfileAsync(memberId, ct);
        if (user is null)
            return ServiceResult<UserResponse>.Failure(
                ErrorCodes.UserNotFound, "Không tìm thấy học viên.");

        return ServiceResult<UserResponse>.Success(UserMapper.ToResponse(user));
    }

    public async Task<ServiceResult<IReadOnlyList<UserResponse>>> GetMyMembersAsync(
        long coachId, string? keyword, CancellationToken ct = default)
    {
        var memberIds = await sessionRepo.GetCoachMemberIdsAsync(coachId, ct);
        if (memberIds.Count == 0)
            return ServiceResult<IReadOnlyList<UserResponse>>.Success([]);

        var users = await userRepo.GetByIdsAsync(memberIds, ct);

        IEnumerable<User> query = users;
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var kw = keyword.Trim().ToLower();
            query = query.Where(u =>
                u.FullName.ToLower().Contains(kw) ||
                u.Phone.Contains(kw) ||
                (u.Email != null && u.Email.ToLower().Contains(kw)));
        }

        var result = query
            .OrderBy(u => u.FullName)
            .Select(UserMapper.ToResponse)
            .ToList();

        return ServiceResult<IReadOnlyList<UserResponse>>.Success(result);
    }

    public async Task<ServiceResult<IReadOnlyList<CoachClassResponse>>> GetMyClassesAsync(
        long coachId, CancellationToken ct = default)
    {
        var classes = await sessionRepo.GetCoachClassesAsync(coachId, DateTimeOffset.UtcNow, ct);
        var result = classes
            .Select(c => new CoachClassResponse
            {
                ClassId = c.ClassId,
                ClassName = c.ClassName,
                SportName = c.SportName,
                Level = c.Level,
                MemberCount = c.MemberCount,
                UpcomingMemberCount = c.UpcomingMemberCount,
                UpcomingSessionCount = c.UpcomingSessionCount,
            })
            .ToList();

        return ServiceResult<IReadOnlyList<CoachClassResponse>>.Success(result);
    }

    public async Task<ServiceResult<IReadOnlyList<UserResponse>>> GetClassMembersAsync(
        long coachId, int classId, CancellationToken ct = default)
    {
        var nowUtc = DateTimeOffset.UtcNow;
        var activity = await sessionRepo.GetCoachClassMemberActivityAsync(coachId, classId, nowUtc, ct);
        if (activity.Count == 0)
            return ServiceResult<IReadOnlyList<UserResponse>>.Success([]);

        var byMember = activity.ToDictionary(a => a.MemberId);
        var upcomingStarts = await sessionRepo.GetCoachClassMemberUpcomingStartsAsync(coachId, classId, nowUtc, ct);
        var users = await userRepo.GetByIdsAsync(byMember.Keys.ToList(), ct);
        // Người còn buổi sắp tới lên trước, rồi tới người chỉ học các buổi đã qua.
        var result = users
            .OrderBy(u => byMember[u.Id].NextSessionAt is null)
            .ThenBy(u => u.FullName)
            .Select(u => UserMapper.ToCoachClassMemberResponse(
                u, byMember[u.Id].NextSessionAt, byMember[u.Id].LastSessionAt,
                upcomingStarts.TryGetValue(u.Id, out var starts) ? starts : []))
            .ToList();

        return ServiceResult<IReadOnlyList<UserResponse>>.Success(result);
    }
}
