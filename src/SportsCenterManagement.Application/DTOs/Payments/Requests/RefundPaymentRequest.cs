using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Payments.Requests;

public sealed class RefundPaymentRequest
{
    [Required]
    [MinLength(5)]
    [MaxLength(500)]
    public string Reason { get; init; } = default!;
}
