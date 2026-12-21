namespace SportsCenterManagement.Application.DTOs.Bookings.Responses;

/// <summary>Gói sẽ bị trừ 1 buổi nếu đặt buổi học này (hiện trong hộp thoại xác nhận đặt chỗ).</summary>
public sealed class BookingSubscriptionPreviewResponse
{
    public long SubscriptionId { get; init; }
    public string PlanName { get; init; } = default!;
    /// <summary>Số buổi còn lại TRƯỚC khi đặt (null = không giới hạn).</summary>
    public int? RemainingClasses { get; init; }
    public DateOnly StartDate { get; init; }
    public DateOnly EndDate { get; init; }
    /// <summary>true = gói đang dùng hôm nay; false = gói kế tiếp (đặt lớp vào ngày gói sau đã bắt đầu).</summary>
    public bool IsCurrentPackage { get; init; }
    /// <summary>Gói đang dùng hết buổi ⇒ đặt buổi này sẽ kích hoạt sớm gói kế tiếp từ hôm nay.</summary>
    public bool ActivatesEarly { get; init; }
}
