using SportsCenterManagement.Application.DTOs.Classes.Responses;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Application.Mappers;

public static class ClassMapper
{
    public static ClassSessionResponse ToSessionResponse(ClassSession session) => new()
    {
        SessionId    = session.Id,
        ClassId      = session.ClassId,
        ClassName    = session.Class?.Name ?? string.Empty,
        SportName    = session.Class?.Sport?.Name ?? string.Empty,
        CoachId      = session.CoachId,
        CoachName    = session.Coach?.FullName ?? string.Empty,
        RoomId       = session.RoomId,
        RoomName     = session.Room?.Name ?? string.Empty,
        StartTime    = session.StartTime,
        EndTime      = session.EndTime,
        MaxCapacity  = session.MaxCapacity,
        EnrolledCount = session.EnrolledCount,
        Status       = session.Status,
        Notes        = session.Notes,
    };
}
