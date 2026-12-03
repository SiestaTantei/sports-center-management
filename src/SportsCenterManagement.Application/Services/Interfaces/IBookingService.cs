using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Bookings.Queries;
using SportsCenterManagement.Application.DTOs.Bookings.Requests;
using SportsCenterManagement.Application.DTOs.Bookings.Responses;

namespace SportsCenterManagement.Application.Services.Interfaces;

public interface IBookingService
{
    Task<ServiceResult<BookingResponse>> CreateBookingAsync(CreateBookingRequest request, long bookedBy, long? memberIdOverride, CancellationToken ct = default);
    Task<ServiceResult> CancelBookingAsync(long bookingId, CancelBookingRequest request, long actorId, string actorRole, CancellationToken ct = default);
    Task<ServiceResult<PagedResult<BookingResponse>>> GetPagedAsync(BookingFilterQuery query, CancellationToken ct = default);
    Task<ServiceResult> CheckInAsync(long bookingId, long actorId, string actorRole, CancellationToken ct = default);
}
