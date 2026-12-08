using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Users.Queries;

public sealed class UserFilterQuery
{
    [MaxLength(100)]
    public string? Keyword { get; init; }   // tìm theo tên / phone / email / memberCode

    public short? RoleId { get; init; }

    [RegularExpression(@"^(ADMIN|CENTER_MANAGER|COACH|MEMBER|RECEPTIONIST)$")]
    public string? RoleCode { get; init; }

    [RegularExpression(@"^(ACTIVE|INACTIVE|LOCKED)$")]
    public string? Status { get; init; }

    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, 100)]
    public int PageSize { get; init; } = 20;
}
