namespace SportsCenterManagement.Application.DTOs.Reports.Responses;

/// <summary>Tăng trưởng hội viên theo tháng.</summary>
public sealed class MemberGrowthResponse
{
    /// <summary>Ngày đầu tháng (yyyy-MM-01).</summary>
    public DateOnly Month { get; init; }
    public int NewMembers { get; init; }

    /// <summary>Tổng hội viên luỹ kế tới hết tháng.</summary>
    public int TotalMembers { get; init; }
}
