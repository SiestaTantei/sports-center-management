using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Bookings.Requests;

public sealed class CreateBookingRequest
{
    [Required]
    [Range(1, long.MaxValue)]
    public long SessionId { get; init; }

    /// <summary>
    /// MemberId do Lễ tân nhập khi đặt hộ tại quầy.
    /// Khi MEMBER tự đặt qua app, field này bị ignore — dùng CurrentUserId từ token.
    /// </summary>
    public long? MemberId { get; init; }
}
