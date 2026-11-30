using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Classes.Requests;

public sealed class CreateSessionRequest
{
    [Required]
    [Range(1, int.MaxValue)]
    public int ClassId { get; init; }

    [Required]
    [Range(1, long.MaxValue)]
    public long CoachId { get; init; }

    [Required]
    [Range(1, int.MaxValue)]
    public int RoomId { get; init; }

    [Required]
    public DateTimeOffset StartTime { get; init; }

    [Required]
    public DateTimeOffset EndTime { get; init; }

    [Required]
    [Range(1, 500)]
    public int MaxCapacity { get; init; }

    [MaxLength(500)]
    public string? Notes { get; init; }
}
