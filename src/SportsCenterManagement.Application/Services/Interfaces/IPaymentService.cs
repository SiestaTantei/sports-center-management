using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Payments.Queries;
using SportsCenterManagement.Application.DTOs.Payments.Requests;
using SportsCenterManagement.Application.DTOs.Payments.Responses;

namespace SportsCenterManagement.Application.Services.Interfaces;

public interface IPaymentService
{
    Task<ServiceResult<PaymentResponse>> RecordPaymentAsync(CreatePaymentRequest request, long recordedBy, CancellationToken ct = default);
    Task<ServiceResult<InvoiceResponse>> GetInvoiceByPaymentAsync(long paymentId, CancellationToken ct = default);
    Task<ServiceResult<PagedResult<PaymentResponse>>> GetPagedAsync(PaymentFilterQuery query, CancellationToken ct = default);
}
