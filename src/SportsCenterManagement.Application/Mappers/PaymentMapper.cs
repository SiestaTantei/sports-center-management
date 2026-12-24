using System.Text.Json;
using SportsCenterManagement.Application.DTOs.Payments.Responses;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Application.Mappers;

public static class PaymentMapper
{
    /// <summary>snake_case — khớp định dạng JSONB trong seed.sql (full_name, plan_code, unit_price...).</summary>
    public static readonly JsonSerializerOptions SnapshotJson = new()
    {
        PropertyNamingPolicy        = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
    };

    public static PaymentResponse ToResponse(Payment payment, string? recordedByName = null) => new()
    {
        PaymentId             = payment.Id,
        PaymentCode           = payment.PaymentCode,
        SubscriptionId        = payment.SubscriptionId,
        SubscriptionStatus    = payment.Subscription?.Status ?? string.Empty,
        SubscriptionStartDate = payment.Subscription?.StartDate,
        SubscriptionEndDate   = payment.Subscription?.EndDate,
        MemberId              = payment.MemberId,
        MemberName            = payment.Member?.FullName ?? string.Empty,
        PlanId                = payment.Subscription?.PlanId ?? 0,
        PlanName              = payment.Subscription?.Plan?.Name ?? string.Empty,
        PurchaseType          = payment.Subscription?.PurchaseType,
        Amount                = payment.Amount,
        RefundedAmount        = payment.RefundedAmount,
        PaymentMethod         = payment.PaymentMethod,
        Status                = payment.Status,
        GatewayRef            = payment.GatewayRef,
        RecordedBy            = payment.RecordedBy,
        RecordedByName        = recordedByName,
        PaidAt                = payment.PaidAt,
        Note                  = payment.Note,
        InvoiceId             = payment.Invoice?.Id,
        InvoiceNumber         = payment.Invoice?.InvoiceNumber,
        CreatedAt             = payment.CreatedAt,
    };

    public static InvoiceResponse ToInvoiceResponse(Invoice invoice) => new()
    {
        InvoiceId      = invoice.Id,
        InvoiceNumber  = invoice.InvoiceNumber,
        PaymentId      = invoice.PaymentId,
        PaymentCode    = invoice.Payment?.PaymentCode ?? string.Empty,
        PaymentMethod  = invoice.Payment?.PaymentMethod ?? string.Empty,
        MemberId       = invoice.MemberId,
        IssuedBy       = invoice.IssuedBy,
        Customer       = Deserialize<InvoiceCustomerSnapshot>(invoice.CustomerSnapshot) ?? new(),
        LineItems      = Deserialize<List<InvoiceLineItem>>(invoice.LineItems) ?? [],
        Subtotal       = invoice.Subtotal,
        DiscountAmount = invoice.DiscountAmount,
        TotalAmount    = invoice.TotalAmount,
        IssuedAt       = invoice.IssuedAt,
    };

    public static string ToSnapshotJson<T>(T value) =>
        JsonSerializer.Serialize(value, SnapshotJson);

    private static T? Deserialize<T>(string json)
    {
        try { return JsonSerializer.Deserialize<T>(json, SnapshotJson); }
        catch (JsonException) { return default; }
    }
}
