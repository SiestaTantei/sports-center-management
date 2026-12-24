namespace SportsCenterManagement.Application.Common;

/// <summary>
/// Chính sách gói tập có thể cấu hình (appsettings section "MembershipPolicy").
/// Mặc định trùng hành vi cũ khi chưa cấu hình.
/// </summary>
public sealed class MembershipPolicyOptions
{
    public const string SectionName = "MembershipPolicy";

    public static MembershipPolicyOptions Default { get; } = new();

    /// <summary>Buổi dư chuyển sang gói sau tối đa = tỉ lệ này × số buổi của gói sau (0..1).</summary>
    public decimal CarryOverMaxRatio { get; init; } = 0.5m;

    /// <summary>Tổng số ngày bảo lưu tối đa của một gói (cộng dồn các lần bảo lưu).</summary>
    public int MaxFreezeDays { get; init; } = 60;

    /// <summary>Không nhập ngày kết thúc bảo lưu ⇒ mặc định bảo lưu chừng này ngày.</summary>
    public int DefaultFreezeDays { get; init; } = 30;
}
