namespace SportsCenterManagement.Application.DTOs.Payments.Responses;

public sealed class InvoiceResponse
{
    public long InvoiceId { get; init; }
    public string InvoiceNumber { get; init; } = default!;
    public long PaymentId { get; init; }
    public string CustomerSnapshot { get; init; } = "{}"; // JSON string
    public string LineItems { get; init; } = "[]";         // JSON string
    public decimal Subtotal { get; init; }
    public decimal DiscountAmount { get; init; }
    public decimal TotalAmount { get; init; }
    public DateTimeOffset IssuedAt { get; init; }
}
