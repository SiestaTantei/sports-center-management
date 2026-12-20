namespace SportsCenterManagement.Domain.Entities;

/// <summary>
/// Một mốc trong "hành trình" của đơn thanh toán (timeline): tạo đơn → thanh toán → hoàn/huỷ…
/// Dùng để tra cứu lịch sử vận đơn theo mã giao dịch.
/// </summary>
public class PaymentEvent
{
    public long Id { get; set; }
    public long PaymentId { get; set; }
    public string? PreviousStatus { get; set; }
    public string Status { get; set; } = default!;
    public string Action { get; set; } = default!;
    public decimal? Amount { get; set; }
    public string? Note { get; set; }
    public long? ActorId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public Payment Payment { get; set; } = default!;
}
