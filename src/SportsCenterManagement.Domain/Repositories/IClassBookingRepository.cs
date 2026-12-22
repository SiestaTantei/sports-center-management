using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Domain.Repositories;

public interface IClassBookingRepository : IBaseRepository<ClassBooking>
{
    /// <summary>Booking kèm Session (Class, Coach, Room) và Member — dùng để trả response.</summary>
    Task<ClassBooking?> GetByIdWithDetailsAsync(long bookingId, CancellationToken ct = default);

    /// <summary>Booking đang giữ chỗ (BOOKED) của member trong buổi học — chặn đặt trùng.</summary>
    Task<ClassBooking?> GetActiveBookingAsync(long sessionId, long memberId, CancellationToken ct = default);

    /// <summary>Member đã giữ chỗ (BOOKED) một buổi khác giao với khoảng [start, end) chưa.</summary>
    Task<bool> HasOverlappingBookingAsync(
        long memberId, DateTimeOffset start, DateTimeOffset end, CancellationToken ct = default);

    /// <summary>Booking (chưa huỷ) của hội viên trong khoảng ngày — dùng cho tra cứu điểm danh.</summary>
    Task<IReadOnlyList<ClassBooking>> GetMemberBookingsForDateRangeAsync(
        long memberId, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct = default);

    /// <summary>Id các hội viên đang giữ chỗ (BOOKED) trong buổi học — dùng gửi thông báo khi đổi lịch.</summary>
    /// <summary>Lượt đặt mới nhất (mọi trạng thái) của hội viên ở một buổi.</summary>
    Task<ClassBooking?> GetLatestBySessionAndMemberAsync(long sessionId, long memberId, CancellationToken ct = default);

    Task<IReadOnlyList<long>> GetBookedMemberIdsAsync(long sessionId, CancellationToken ct = default);

    /// <summary>Lượt đang giữ chỗ (BOOKED) của gói ở các buổi chưa bắt đầu — kèm Session.Class. Dùng khi hoàn tiền / huỷ gói.</summary>
    Task<IReadOnlyList<ClassBooking>> GetUpcomingBookedBySubscriptionAsync(
        long subscriptionId, DateTimeOffset nowUtc, CancellationToken ct = default);

    /// <summary>
    /// Danh sách booking (mới nhất trước khi lọc theo member; theo tên khi lọc theo buổi học).
    /// <paramref name="coachId"/> giới hạn trong các buổi do HLV đó dạy.
    /// </summary>
    Task<(IReadOnlyList<ClassBooking> Items, int TotalCount)> GetPagedAsync(
        long? memberId, long? sessionId, long? coachId, string? status,
        int page, int pageSize, CancellationToken ct = default);
}
