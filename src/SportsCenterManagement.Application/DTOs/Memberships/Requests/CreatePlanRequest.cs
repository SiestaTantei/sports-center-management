using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Memberships.Requests;

public sealed class CreatePlanRequest
{
    [Required]
    [MaxLength(30)]
    public string Code { get; init; } = default!;

    [Required]
    [MaxLength(120)]
    public string Name { get; init; } = default!;

    [MaxLength(500)]
    public string? Description { get; init; }

    [Required]
    [Range(1, 3650)]
    public int DurationDays { get; init; }

    [Range(1, 10000)]
    public int? MaxClasses { get; init; }   // null = không giới hạn

    [Required]
    [Range(0, 99999999)]
    public decimal Price { get; init; }
}
