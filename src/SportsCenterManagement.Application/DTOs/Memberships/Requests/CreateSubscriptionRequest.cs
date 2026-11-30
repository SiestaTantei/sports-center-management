using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Memberships.Requests;

public sealed class CreateSubscriptionRequest
{
    [Required]
    [Range(1, long.MaxValue)]
    public long MemberId { get; init; }

    [Required]
    [Range(1, int.MaxValue)]
    public int PlanId { get; init; }

    [Required]
    public DateOnly StartDate { get; init; }

    /// <summary>Gói gia hạn — ID subscription trước đó (tuỳ chọn).</summary>
    public long? SourceSubscriptionId { get; init; }
}
