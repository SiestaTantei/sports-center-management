using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Memberships.Requests;

/// <summary>Hội viên tự đăng ký một gói tập đang mở bán.</summary>
public sealed class SubscribeSelfRequest
{
    [Required]
    [Range(1, int.MaxValue)]
    public int PlanId { get; init; }
}
