using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Classes.Requests;

public sealed class CancelSessionRequest
{
    [MaxLength(255, ErrorMessage = "Lý do hủy tối đa 255 ký tự.")]
    public string? Reason { get; init; }
}
