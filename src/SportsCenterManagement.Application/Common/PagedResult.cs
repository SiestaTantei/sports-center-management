namespace SportsCenterManagement.Application.Common;

/// <summary>Kết quả phân trang dùng chung cho mọi endpoint list.</summary>
public sealed class PagedResult<T>
{
    public IReadOnlyList<T> Items { get; init; } = [];
    public PaginationMeta Pagination { get; init; } = default!;

    public static PagedResult<T> From(IReadOnlyList<T> items, int totalCount, int page, int pageSize) =>
        new()
        {
            Items = items,
            Pagination = new PaginationMeta
            {
                TotalCount  = totalCount,
                Page        = page,
                PageSize    = pageSize,
                TotalPages  = pageSize > 0 ? (int)Math.Ceiling(totalCount / (double)pageSize) : 0,
            },
        };
}

public sealed class PaginationMeta
{
    public int TotalCount { get; init; }
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalPages { get; init; }
    public bool HasNextPage => Page < TotalPages;
    public bool HasPreviousPage => Page > 1;
}
