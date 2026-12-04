using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Memberships.Requests;

public sealed class FreezeSubscriptionRequest
{
    public DateOnly? FrozenUntil { get; init; }

    [MaxLength(255)]
    public string? Reason { get; init; }
}
