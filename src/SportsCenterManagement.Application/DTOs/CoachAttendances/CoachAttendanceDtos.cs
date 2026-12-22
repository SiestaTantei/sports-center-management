namespace SportsCenterManagement.Application.DTOs.CoachAttendances;

/// <summary>Lọc danh sách buổi dạy cần điểm danh HLV trong một ngày.</summary>
public sealed class CoachAttendanceQuery
{
    /// <summary>Ngày (giờ VN). Mặc định hôm nay.</summary>
    public DateOnly? Date { get; init; }

    /// <summary>Tìm theo tên HLV / SĐT HLV / tên lớp.</summary>
    public string? Keyword { get; init; }
}

public sealed class MarkCoachAttendanceRequest
{
    public string? Note { get; init; }

    /// <summary>Có mặt: giờ HLV đến thực tế (nhập bù sau). Bỏ trống ⇒ lấy giờ bấm.</summary>
    public DateTimeOffset? ArrivedAt { get; init; }

    /// <summary>Vắng: huỷ buổi học, hoàn lượt và báo cho hội viên (không có HLV thay).</summary>
    public bool CancelSession { get; init; }
}

/// <summary>Một buổi dạy + trạng thái điểm danh HLV (Status = null ⇒ chưa điểm danh).</summary>
public sealed class CoachAttendanceItem
{
    public long SessionId { get; init; }
    public string ClassName { get; init; } = string.Empty;
    public string RoomName { get; init; } = string.Empty;
    public DateTimeOffset StartTime { get; init; }
    public DateTimeOffset EndTime { get; init; }
    public string SessionStatus { get; init; } = string.Empty;

    public long CoachId { get; init; }
    public string CoachName { get; init; } = string.Empty;
    public string CoachPhone { get; init; } = string.Empty;
    public string? CoachAvatarUrl { get; init; }

    public long? AttendanceId { get; init; }
    public string? Status { get; init; }
    public DateTimeOffset? CheckedInAt { get; init; }
    public int? LateMinutes { get; init; }
    public string? RecordedByName { get; init; }
    public string? Note { get; init; }
}

public sealed class CoachAttendanceListResponse
{
    public DateOnly Date { get; init; }
    public int Total { get; init; }
    public int Present { get; init; }
    public int Late { get; init; }
    public int Absent { get; init; }
    public int Pending { get; init; }
    public IReadOnlyList<CoachAttendanceItem> Items { get; init; } = [];
}
