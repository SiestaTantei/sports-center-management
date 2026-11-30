using SportsCenterManagement.Application.DTOs.Payments.Responses;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Application.Mappers;

public static class PaymentMapper
{
    public static PaymentResponse ToResponse(Payment payment) => new()
    {
        PaymentId     = payment.Id,
        PaymentCode   = payment.PaymentCode,
        SubscriptionId = payment.SubscriptionId,
        MemberId      = payment.MemberId,
        MemberName    = payment.Member?.FullName ?? string.Empty,
        Amount        = payment.Amount,
        PaymentMethod = payment.PaymentMethod,
        Status        = payment.Status,
        GatewayRef    = payment.GatewayRef,
        PaidAt        = payment.PaidAt,
        Note          = payment.Note,
        CreatedAt     = payment.CreatedAt,
    };

    public static InvoiceResponse ToInvoiceResponse(Invoice invoice) => new()
    {
        InvoiceId        = invoice.Id,
        InvoiceNumber    = invoice.InvoiceNumber,
        PaymentId        = invoice.PaymentId,
        CustomerSnapshot = invoice.CustomerSnapshot,
        LineItems        = invoice.LineItems,
        Subtotal         = invoice.Subtotal,
        DiscountAmount   = invoice.DiscountAmount,
        TotalAmount      = invoice.TotalAmount,
        IssuedAt         = invoice.IssuedAt,
    };
}
