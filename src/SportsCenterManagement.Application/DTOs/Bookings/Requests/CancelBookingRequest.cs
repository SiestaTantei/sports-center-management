using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Bookings.Requests;

public sealed class CancelBookingRequest
{
    [MaxLength(255)]
    public string? CancelReason { get; init; }
}
