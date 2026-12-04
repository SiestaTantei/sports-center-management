using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Memberships.Requests;

public sealed class UpdatePlanRequest
{
    [MinLength(2)]
    [MaxLength(120)]
    public string? Name { get; init; }

    [MaxLength(500)]
    public string? Description { get; init; }

    [Range(1, 3650)]
    public int? DurationDays { get; init; }

    /// <summary>0 = không giới hạn (set null), dương = giới hạn số buổi.</summary>
    [Range(0, 10000)]
    public int? MaxClasses { get; init; }

    [Range(0, 99999999)]
    public decimal? Price { get; init; }

    public bool? IsActive { get; init; }
}
