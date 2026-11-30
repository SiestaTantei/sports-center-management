namespace SportsCenterManagement.Domain.Entities;

public class Invoice
{
    public long Id { get; set; }
    public string InvoiceNumber { get; set; } = default!;
    public long PaymentId { get; set; }
    public long MemberId { get; set; }
    public long? IssuedBy { get; set; }
    public string CustomerSnapshot { get; set; } = "{}"; // JSONB snapshot tại thời điểm xuất HĐ
    public string LineItems { get; set; } = "[]";         // JSONB
    public decimal Subtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public DateTimeOffset IssuedAt { get; set; }

    // Navigation
    public Payment Payment { get; set; } = default!;
    public User Member { get; set; } = default!;
}
