using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Payments.Queries;

public sealed class PaymentFilterQuery
{
    public long? MemberId { get; init; }

    /// <summary>Tìm theo mã đơn thanh toán (PAY...), không phân biệt hoa/thường, khớp một phần.</summary>
    public string? Code { get; init; }

    [RegularExpression(@"^(PENDING|PAID|FAILED|REFUNDED)$")]
    public string? Status { get; init; }

    [RegularExpression(@"^(CASH|BANK_TRANSFER|CARD_POS|ONLINE_GATEWAY)$")]
    public string? PaymentMethod { get; init; }

    /// <summary>Lọc theo ngày tạo giao dịch (giờ VN), tính cả 2 đầu.</summary>
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }

    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, 100)]
    public int PageSize { get; init; } = 20;
}
