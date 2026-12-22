namespace SportsCenterManagement.Application.Common;

public static class RoleCodes
{
    public const string CenterManager = "CENTER_MANAGER";
    public const string Coach         = "COACH";
    public const string Member        = "MEMBER";
    public const string Receptionist  = "RECEPTIONIST";
}

public static class ErrorCodes
{
    // Auth
    public const string InvalidCredentials = "INVALID_CREDENTIALS";
    public const string AccountLocked      = "ACCOUNT_LOCKED";
    public const string AccountInactive    = "ACCOUNT_INACTIVE";
    public const string TokenExpired       = "TOKEN_EXPIRED";

    // User / Registration
    public const string PhoneTaken         = "PHONE_TAKEN";
    public const string EmailTaken         = "EMAIL_TAKEN";
    public const string UserNotFound       = "USER_NOT_FOUND";
    public const string UserRoleMismatch   = "USER_ROLE_MISMATCH";   // 400 — thao tác không áp dụng cho role của người dùng này

    // Membership
    public const string PlanNotFound       = "PLAN_NOT_FOUND";
    public const string PlanInactive       = "PLAN_INACTIVE";
    public const string SubscriptionNotFound = "SUBSCRIPTION_NOT_FOUND";
    public const string NoActiveSubscription = "NO_ACTIVE_SUBSCRIPTION";
    public const string SubscriptionUpgradeIneligible = "SUBSCRIPTION_UPGRADE_INELIGIBLE";
    public const string SubscriptionUpgradeSamePlan = "SUBSCRIPTION_UPGRADE_SAME_PLAN";

    // Catalog & Schedule
    public const string SportNotFound        = "SPORT_NOT_FOUND";
    public const string SportInactive        = "SPORT_INACTIVE";
    public const string RoomNotFound         = "ROOM_NOT_FOUND";
    public const string RoomInactive         = "ROOM_INACTIVE";
    public const string CapacityExceeded     = "CAPACITY_EXCEEDED";
    public const string ClassNotFound        = "CLASS_NOT_FOUND";
    public const string ClassInactive        = "CLASS_INACTIVE";
    public const string ClassActive          = "CLASS_ACTIVE";                // 400 — phải tạm dừng trước khi xoá hẳn
    public const string ClassHasSessions     = "CLASS_HAS_SESSIONS_CONFLICT"; // 409 — đã có buổi học, chỉ được tạm dừng
    public const string CoachInvalid         = "COACH_INVALID";
    public const string RoomConflict         = "ROOM_CONFLICT";
    public const string CoachConflict        = "COACH_CONFLICT";
    public const string ScheduleConflict     = "SCHEDULE_CONFLICT";
    public const string SessionInvalidStatus = "SESSION_INVALID_STATUS";

    // Booking
    public const string SessionNotFound      = "SESSION_NOT_FOUND";
    public const string SessionFull          = "SESSION_FULL";
    public const string SessionCancelled     = "SESSION_CANCELLED";
    public const string AlreadyBooked        = "ALREADY_BOOKED";
    public const string BookingNotFound      = "BOOKING_NOT_FOUND";
    public const string BookingTimeConflict  = "BOOKING_TIME_CONFLICT";
    public const string BookingInvalidStatus = "BOOKING_INVALID_STATUS";   // 400 — trạng thái booking không cho phép thao tác
    public const string SessionStarted       = "SESSION_STARTED";          // 400 — buổi học đã bắt đầu, không đặt/huỷ được nữa
    public const string AttendanceNotOpen    = "ATTENDANCE_NOT_OPEN";      // 400 — ngoài khung giờ điểm danh
    public const string MemberInvalid        = "MEMBER_INVALID";           // 400 — người được đặt hộ không phải hội viên ACTIVE

    // Check-in & Support
    public const string SubscriptionFrozen     = "SUBSCRIPTION_FROZEN";
    public const string SubscriptionExpired    = "SUBSCRIPTION_EXPIRED";
    public const string RemainingClassesZero   = "REMAINING_CLASSES_ZERO";
    public const string DuplicateCheckin       = "DUPLICATE_CHECKIN_CONFLICT";
    public const string CheckinNotFound        = "CHECKIN_NOT_FOUND";
    public const string SupportRequestNotFound = "SUPPORT_REQUEST_NOT_FOUND";

    // Payment
    public const string PaymentNotFound    = "PAYMENT_NOT_FOUND";
    public const string PaymentAlreadyPaid = "PAYMENT_ALREADY_PAID";
    public const string PaymentStatusConflict      = "PAYMENT_STATUS_CONFLICT";      // 409 — trạng thái không cho phép thao tác
    public const string PaymentExpired             = "PAYMENT_EXPIRED";              // 400 — quá hạn chờ thanh toán
    public const string SubscriptionStatusConflict = "SUBSCRIPTION_STATUS_CONFLICT"; // 409
    public const string AmountReceivedInsufficient = "AMOUNT_RECEIVED_INSUFFICIENT"; // 400 — khách đưa thiếu tiền
    public const string GatewaySignatureInvalid    = "GATEWAY_SIGNATURE_INVALID";    // 400 — callback giả mạo
    public const string InvoiceNotFound            = "INVOICE_NOT_FOUND";
    public const string GatewaySimulationDisabled  = "GATEWAY_SIMULATION_DISABLED";  // 400 — đang dùng VietQR thật
    public const string GatewayError               = "GATEWAY_ERROR";                // 400 — cổng (payOS) từ chối / không phản hồi

    // Generic
    public const string Forbidden          = "FORBIDDEN";
    public const string ValidationError    = "VALIDATION_ERROR";
    public const string Conflict           = "CONFLICT";

    // Còn buổi học sắp tới phụ thuộc (409) — phải xử lý các buổi trước
    public const string RoomHasUpcomingSessions  = "ROOM_UPCOMING_SESSIONS_CONFLICT";
    public const string CoachHasUpcomingSessions = "COACH_UPCOMING_SESSIONS_CONFLICT";
}

public static class UserStatus
{
    public const string Active   = "ACTIVE";
    public const string Inactive = "INACTIVE";
    public const string Locked   = "LOCKED";
}

public static class SubscriptionStatus
{
    public const string PendingPayment = "PENDING_PAYMENT";
    public const string Active         = "ACTIVE";
    public const string Frozen         = "FROZEN";
    public const string Expired        = "EXPIRED";
    public const string Cancelled      = "CANCELLED";
}

/// <summary>Loại lần mua gói (cột subscriptions.purchase_type).</summary>
public static class SubscriptionPurchaseType
{
    public const string New     = "NEW";
    public const string Renew   = "RENEW";
    public const string Upgrade = "UPGRADE";
}

/// <summary>Quy tắc mua gói lần 2+ (đã chốt với nhóm).</summary>
public static class SubscriptionRules
{
    /// <summary>Buổi dư chuyển sang gói sau tối đa = tỉ lệ này × số buổi của gói sau.</summary>
    public const decimal CarryOverMaxRatio = 0.5m;

    /// <summary>Tổng số ngày bảo lưu tối đa của một gói (cộng dồn các lần bảo lưu).</summary>
    public const int MaxFreezeDays = 60;

    /// <summary>Không nhập ngày kết thúc bảo lưu ⇒ mặc định bảo lưu chừng này ngày (không vượt quá phần còn lại).</summary>
    public const int DefaultFreezeDays = 30;
}

public static class BookingStatus
{
    public const string Booked    = "BOOKED";
    public const string Cancelled = "CANCELLED";
    public const string Attended  = "ATTENDED";
    public const string NoShow    = "NO_SHOW";
}

public static class PaymentMethod
{
    public const string Cash           = "CASH";
    public const string BankTransfer   = "BANK_TRANSFER";
    public const string CardPos        = "CARD_POS";
    public const string OnlineGateway  = "ONLINE_GATEWAY";
}

public static class PaymentStatus
{
    public const string Pending  = "PENDING";
    public const string Paid     = "PAID";
    public const string Failed   = "FAILED";
    public const string Refunded = "REFUNDED";
}

public static class RoomStatus
{
    public const string Active      = "ACTIVE";
    public const string Maintenance = "MAINTENANCE";
    public const string Inactive    = "INACTIVE";
}

public static class ClassStatus
{
    public const string Active   = "ACTIVE";
    public const string Inactive = "INACTIVE";
}

public static class ClassLevel
{
    public const string Beginner     = "BEGINNER";
    public const string Intermediate = "INTERMEDIATE";
    public const string Advanced     = "ADVANCED";
    public const string All          = "ALL";
}

public static class SessionStatus
{
    public const string Scheduled = "SCHEDULED";
    public const string Ongoing   = "ONGOING";
    public const string Completed = "COMPLETED";
    public const string Cancelled = "CANCELLED";
}

public static class CheckinStatus
{
    public const string Allowed = "ALLOWED";
    public const string Warning = "WARNING";
    public const string Denied  = "DENIED";
}

/// <summary>Điểm danh HLV theo từng buổi dạy (Lễ tân / Quản lý ghi nhận).</summary>
public static class CoachAttendanceStatus
{
    public const string Present = "PRESENT";
    public const string Late    = "LATE";
    public const string Absent  = "ABSENT";
}

public static class SupportStatus
{
    public const string Pending    = "PENDING";
    public const string InProgress = "IN_PROGRESS";
    public const string Resolved   = "RESOLVED";
}

public static class SupportPriority
{
    public const string Low    = "LOW";
    public const string Normal = "NORMAL";
    public const string High   = "HIGH";
    public const string Urgent = "URGENT";
}

public static class SupportCategory
{
    public const string Membership = "MEMBERSHIP";
    public const string Booking    = "BOOKING";
    public const string Payment    = "PAYMENT";
    public const string Facility   = "FACILITY";
    public const string Coach      = "COACH";
    public const string Other      = "OTHER";
}
