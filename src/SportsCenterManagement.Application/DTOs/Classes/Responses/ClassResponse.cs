namespace SportsCenterManagement.Application.DTOs.Classes.Responses;

public sealed class ClassResponse
{
    public int ClassId { get; init; }
    public string Code { get; init; } = default!;
    public string Name { get; init; } = default!;
    public int SportId { get; init; }
    public string SportName { get; init; } = string.Empty;
    public long? DefaultCoachId { get; init; }
    public string? DefaultCoachName { get; init; }
    public int? DefaultRoomId { get; init; }
    public string? DefaultRoomName { get; init; }
    public string Level { get; init; } = default!;
    public int DefaultCapacity { get; init; }
    public int DurationMinutes { get; init; }
    /// <summary>Lịch cố định, tự suy ra từ các buổi đã xếp (VD "T2, T4, T6 - 18:00"); null nếu chưa xếp buổi nào.</summary>
    public string? SchedulePattern { get; init; }
    public string? Description { get; init; }
    public string Status { get; init; } = default!;
    /// <summary>Lớp đã từng có buổi học (kể cả đã huỷ) — khi đó không được xoá hẳn, chỉ tạm dừng.</summary>
    public bool HasSessions { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
    /// <summary>Kết quả chuyển các buổi sắp tới khi vừa đổi phòng mặc định (chỉ có trong response của PUT).</summary>
    public RoomMoveResponse? RoomMove { get; set; }

    /// <summary>Số buổi sắp tới đã huỷ khi tạm dừng lớp (CancelUpcomingSessions = true).</summary>
    public int CancelledSessions { get; set; }
}
