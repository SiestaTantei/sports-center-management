namespace SportsCenterManagement.Application.DTOs.Payments.Responses;

/// <summary>Một mốc trong hành trình đơn hàng (timeline).</summary>
public sealed class PaymentEventResponse
{
    public long Id { get; init; }
    public string? PreviousStatus { get; init; }
    public string Status { get; init; } = default!;
    public string Action { get; init; } = default!;
    public decimal? Amount { get; init; }
    public string? Note { get; init; }
    public long? ActorId { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

/// <summary>Chi tiết đơn + toàn bộ mốc lịch sử (để tra cứu theo mã giao dịch).</summary>
public sealed class PaymentTimelineResponse
{
    public long PaymentId { get; init; }
    public string PaymentCode { get; init; } = default!;
    public string Status { get; init; } = default!;
    public string PaymentMethod { get; init; } = default!;
    public decimal Amount { get; init; }
    public long MemberId { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public IReadOnlyList<PaymentEventResponse> Events { get; init; } = [];
}
