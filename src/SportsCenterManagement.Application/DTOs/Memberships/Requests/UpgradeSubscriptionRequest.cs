using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Memberships.Requests;

/// <summary>Yêu cầu nâng cấp gói tập: đổi sang gói cao hơn, tính lại tiền chênh lệch theo buổi còn lại của gói cũ.</summary>
public sealed class UpgradeSubscriptionRequest
{
    [Required]
    [Range(1, int.MaxValue)]
    public int NewPlanId { get; init; }
}
