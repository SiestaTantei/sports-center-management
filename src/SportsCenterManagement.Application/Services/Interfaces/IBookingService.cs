using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Bookings.Queries;
using SportsCenterManagement.Application.DTOs.Bookings.Requests;
using SportsCenterManagement.Application.DTOs.Bookings.Responses;

namespace SportsCenterManagement.Application.Services.Interfaces;

/// <summary>
/// Flow 2 — Đặt chỗ buổi học và điểm danh.
/// <paramref name="actorRole"/> là RoleCode của người thao tác (từ JWT) — service dùng để kiểm tra quyền sở hữu.
/// </summary>
public interface IBookingService
{
    /// <summary>MEMBER tự đặt (bỏ qua request.MemberId) hoặc Lễ tân / Quản lý đặt hộ (bắt buộc request.MemberId).</summary>
    Task<ServiceResult<BookingResponse>> CreateBookingAsync(
        CreateBookingRequest request, long actorId, string actorRole, CancellationToken ct = default);

    /// <summary>Buổi học <paramref name="sessionId"/> sẽ trừ vào gói nào của hội viên (chưa ghi gì).</summary>
    Task<ServiceResult<BookingSubscriptionPreviewResponse>> PreviewSubscriptionAsync(
        long memberId, long sessionId, CancellationToken ct = default);

    /// <summary>MEMBER chỉ xem booking của mình; COACH chỉ xem booking thuộc buổi mình dạy.</summary>
    Task<ServiceResult<BookingResponse>> GetByIdAsync(
        long bookingId, long actorId, string actorRole, CancellationToken ct = default);

    Task<ServiceResult<PagedResult<BookingResponse>>> GetPagedAsync(
        BookingFilterQuery query, CancellationToken ct = default);

    /// <summary>Huỷ booking BOOKED trước giờ học và hoàn lượt. MEMBER chỉ huỷ booking của mình.</summary>
    Task<ServiceResult<BookingResponse>> CancelBookingAsync(
        long bookingId, CancelBookingRequest request, long actorId, string actorRole, CancellationToken ct = default);

    /// <summary>Điểm danh CÓ MẶT (→ ATTENDED). COACH chỉ điểm danh buổi mình dạy.</summary>
    Task<ServiceResult<BookingResponse>> CheckInAsync(
        long bookingId, long actorId, string actorRole, CancellationToken ct = default);

    /// <summary>Đánh dấu VẮNG (→ NO_SHOW), chỉ sau khi buổi học đã bắt đầu. Không hoàn lượt.</summary>
    Task<ServiceResult<BookingResponse>> MarkNoShowAsync(
        long bookingId, long actorId, string actorRole, CancellationToken ct = default);
}
