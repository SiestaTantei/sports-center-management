namespace SportsCenterManagement.Application.DTOs.AuditLogs.Queries;

/// <summary>Bộ lọc nhật ký thao tác (audit log) từ query string.</summary>
public sealed class AuditLogFilterQuery
{
    public string? Action { get; set; }
    public string? EntityType { get; set; }
    public long? ActorId { get; set; }
    public string? Keyword { get; set; }
    public DateOnly? FromDate { get; set; }
    public DateOnly? ToDate { get; set; }

    private int _page = 1;
    private int _pageSize = 20;

    public int Page
    {
        get => _page;
        set => _page = value < 1 ? 1 : value;
    }

    public int PageSize
    {
        get => _pageSize;
        set => _pageSize = value is < 1 or > 100 ? 20 : value;
    }
}
