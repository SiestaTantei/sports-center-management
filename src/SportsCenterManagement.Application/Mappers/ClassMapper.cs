using SportsCenterManagement.Application.DTOs.Classes.Responses;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Application.Mappers;

public static class ClassMapper
{
    public static ClassResponse ToClassResponse(Class cls, string? schedulePattern = null, bool hasSessions = false) => new()
    {
        ClassId          = cls.Id,
        Code             = cls.Code,
        Name             = cls.Name,
        SportId          = cls.SportId,
        SportName        = cls.Sport?.Name ?? string.Empty,
        DefaultCoachId   = cls.DefaultCoachId,
        DefaultCoachName = cls.DefaultCoach?.FullName,
        DefaultRoomId    = cls.DefaultRoomId,
        DefaultRoomName  = cls.DefaultRoom?.Name,
        Level            = cls.Level,
        DefaultCapacity  = cls.DefaultCapacity,
        DurationMinutes  = cls.DurationMinutes,
        SchedulePattern  = schedulePattern,
        Description      = cls.Description,
        Status           = cls.Status,
        HasSessions      = hasSessions,
        CreatedAt        = cls.CreatedAt,
        UpdatedAt        = cls.UpdatedAt,
    };

    public static ClassSessionResponse ToSessionResponse(ClassSession session) => new()
    {
        SessionId     = session.Id,
        ClassId       = session.ClassId,
        ClassCode     = session.Class?.Code ?? string.Empty,
        ClassName     = session.Class?.Name ?? string.Empty,
        ClassLevel    = session.Class?.Level ?? string.Empty,
        SportId       = session.Class?.SportId ?? 0,
        SportName     = session.Class?.Sport?.Name ?? string.Empty,
        CoachId       = session.CoachId,
        CoachName     = session.Coach?.FullName ?? string.Empty,
        RoomId        = session.RoomId,
        RoomName      = session.Room?.Name ?? string.Empty,
        RoomCapacity  = session.Room?.Capacity ?? 0,
        StartTime     = session.StartTime,
        EndTime       = session.EndTime,
        MaxCapacity   = session.MaxCapacity,
        EnrolledCount = session.EnrolledCount,
        Status        = session.Status,
        Notes         = session.Notes,
    };
}
