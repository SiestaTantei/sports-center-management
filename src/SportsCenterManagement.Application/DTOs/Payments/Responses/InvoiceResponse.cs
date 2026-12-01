namespace SportsCenterManagement.Application.DTOs.Payments.Responses;

public sealed class InvoiceResponse
{
    public long InvoiceId { get; init; }
    public string InvoiceNumber { get; init; } = default!;
    public long PaymentId { get; init; }
    public string PaymentCode { get; init; } = default!;
    public string PaymentMethod { get; init; } = default!;
    public long MemberId { get; init; }
    public long? IssuedBy { get; init; }

    /// <summary>Thông tin khách "đóng băng" tại thời điểm xuất hoá đơn.</summary>
    public InvoiceCustomerSnapshot Customer { get; init; } = new();
    public IReadOnlyList<InvoiceLineItem> LineItems { get; init; } = [];

    public decimal Subtotal { get; init; }
    public decimal DiscountAmount { get; init; }
    public decimal TotalAmount { get; init; }
    public DateTimeOffset IssuedAt { get; init; }
}

// Hai class dưới vừa là response, vừa là cấu trúc JSON lưu trong cột JSONB
// invoices.customer_snapshot / invoices.line_items (serialize snake_case, khớp seed.sql).

public sealed class InvoiceCustomerSnapshot
{
    public string FullName { get; init; } = string.Empty;
    public string? Phone { get; init; }
    public string? Email { get; init; }
    public string? MemberCode { get; init; }
}

public sealed class InvoiceLineItem
{
    public string PlanCode { get; init; } = string.Empty;
    public string PlanName { get; init; } = string.Empty;
    public int DurationDays { get; init; }
    public int? MaxClasses { get; init; }
    public DateOnly? StartDate { get; init; }
    public DateOnly? EndDate { get; init; }
    public decimal UnitPrice { get; init; }
    public int Qty { get; init; } = 1;
}
