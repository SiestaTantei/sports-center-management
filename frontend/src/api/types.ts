// Kiểu dữ liệu khớp với DTO backend (ASP.NET serialize camelCase).

export type RoleCode = 'CENTER_MANAGER' | 'RECEPTIONIST' | 'COACH' | 'MEMBER';

export interface ApiEnvelope<T> {
  success: boolean;
  message?: string | null;
  data?: T;
  errorCode?: string | null;
}

export interface Paged<T> {
  items: T[];
  pagination: { totalCount: number; page: number; pageSize: number; totalPages: number };
}

export interface UserTokenInfo {
  userId: number;
  fullName: string;
  phone: string;
  email?: string | null;
  roleCode: RoleCode;
  avatarUrl?: string | null;
}

export interface AuthResponse {
  accessToken: string;
  refreshToken: string;
  accessTokenExpiresAt: number;
  user: UserTokenInfo;
}

export interface MemberProfile {
  memberCode: string;
  fitnessGoal: string;
  experienceLevel: string;
  heightCm?: number | null;
  weightKg?: number | null;
  medicalNotes?: string | null;
  emergencyContact?: string | null;
}

export interface CoachProfile {
  bio?: string | null;
  specialties: string;
  certifications?: string | null;
  experienceYears: number;
}

export interface UserResponse {
  userId: number;
  fullName: string;
  phone: string;
  email?: string | null;
  roleCode: RoleCode;
  gender?: string | null;
  dateOfBirth?: string | null;
  avatarUrl?: string | null;
  status: string;
  createdAt?: string;
  memberProfile?: MemberProfile | null;
  coachProfile?: CoachProfile | null;
  /** Chỉ có ở danh sách học viên của một lớp (HLV): buổi sắp tới gần nhất; null = chỉ đặt các buổi đã qua. */
  nextSessionAt?: string | null;
  /** Chỉ có ở danh sách học viên của một lớp (HLV): buổi đã qua gần nhất. */
  lastSessionAt?: string | null;
  /** Chỉ có ở danh sách học viên của một lớp (HLV): giờ bắt đầu mọi buổi sắp tới học viên đã đặt trong lớp. */
  upcomingSessionStarts?: string[] | null;
}

export interface UpdateUserRequest {
  fullName?: string;
  email?: string | null;
  gender?: string | null;
  dateOfBirth?: string | null;
  avatarUrl?: string | null;
}

export type UserStatus = 'ACTIVE' | 'INACTIVE' | 'LOCKED';

export interface UserListQuery {
  keyword?: string;
  roleCode?: RoleCode;
  status?: UserStatus | '';
  page?: number;
  pageSize?: number;
}

export interface CreateUserRequest {
  roleCode: RoleCode;
  phone: string;
  email?: string | null;
  password: string;
  fullName: string;
  gender?: string | null;
  dateOfBirth?: string | null;
}

export interface UpdateCoachProfileRequest {
  bio?: string | null;
  specialties?: string[];
  certifications?: string | null;
  experienceYears?: number;
}

export interface UpdateMemberProfileRequest {
  fitnessGoal?: string | null;
  experienceLevel?: string | null;
  heightCm?: number | null;
  weightKg?: number | null;
  medicalNotes?: string | null;
  emergencyContact?: string | null;
}

export interface Plan {
  planId: number;
  code: string;
  name: string;
  description?: string | null;
  durationDays: number;
  maxClasses?: number | null;
  price: number;
  benefits: string; // JSON array string
  isActive: boolean;
}

export interface CreateMembershipPlanRequest {
  code: string;
  name: string;
  description?: string | null;
  durationDays: number;
  maxClasses?: number | null;
  price: number;
  /** Quyền lợi hiển thị trên thẻ gói (≤ 6 dòng, mỗi dòng ≤ 100 ký tự). */
  benefits?: string[];
}

export interface UpdateMembershipPlanRequest {
  name?: string;
  description?: string | null;
  durationDays?: number;
  maxClasses?: number;
  price?: number;
  isActive?: boolean;
  /** Bỏ trống = giữ nguyên; mảng (kể cả rỗng) = thay toàn bộ. */
  benefits?: string[];
}

export type SubscriptionStatus = 'PENDING_PAYMENT' | 'ACTIVE' | 'FROZEN' | 'EXPIRED' | 'CANCELLED';

export interface Subscription {
  subscriptionId: number;
  memberId: number;
  memberName: string;
  planId: number;
  planName: string;
  startDate: string;
  endDate: string;
  remainingClasses?: number | null;
  status: SubscriptionStatus;
  frozenAt?: string | null;
  frozenUntil?: string | null;
  freezeReason?: string | null;
  frozenDaysUsed?: number;
  /** NEW = gói đầu, RENEW = gia hạn (xếp sau gói hiện có), UPGRADE = nâng cấp. */
  purchaseType?: PurchaseType | null;
  /** Số buổi chuyển từ gói trước (đã nằm trong remainingClasses). */
  carriedOverClasses?: number;
  /** Tổng buổi của gói (null = không giới hạn). */
  planMaxClasses?: number | null;
  planDurationDays?: number;
}

export type PurchaseType = 'NEW' | 'RENEW' | 'UPGRADE';

/** IN_USE = đang dùng, USED_UP = trong hạn nhưng hết buổi, FROZEN = bảo lưu, QUEUED = chờ tới lượt. */
export type PackageState = 'IN_USE' | 'USED_UP' | 'FROZEN' | 'QUEUED';

export interface MemberPackageSummary {
  totalPackages: number;
  totalRemainingClasses?: number | null;
  hasUnlimited: boolean;
  validUntil?: string | null;
  nextActivatesOnBooking: boolean;
  packages: { state: PackageState; subscription: Subscription }[];
  /** Đơn mua online đang chờ thanh toán. */
  pendingOrders: { paymentId: number; paymentCode: string; planId: number; planName: string; amount: number; purchaseType?: PurchaseType | null; createdAt: string }[];
}

export interface CheckoutPreview {
  planId: number;
  planName: string;
  price: number;
  renew: { purchaseType: 'NEW' | 'RENEW'; startDate: string; endDate: string; amount: number; afterPlanName?: string | null };
  upgrade: {
    allowed: boolean;
    reason?: string | null;
    currentSubscriptionId?: number | null;
    currentPlanName?: string | null;
    currentRemainingClasses?: number | null;
    currentMaxClasses?: number | null;
    creditAmount: number;
    amountDue: number;
    startDate?: string | null;
    endDate?: string | null;
    /** Gói đã gia hạn trước: giữ nguyên, xếp lại ngày nối sau gói nâng cấp. */
    queuedPackages: {
      subscriptionId: number;
      planName: string;
      remainingClasses?: number | null;
      startDate: string;
      endDate: string;
      newStartDate: string;
      newEndDate: string;
      shifted: boolean;
    }[];
  };
}

export interface UpgradeSubscriptionResult {
  subscriptionId: number;
  memberId: number;
  memberName: string;
  oldPlanId: number;
  oldPlanName: string;
  oldMaxClasses?: number | null;
  oldRemainingClasses?: number | null;
  oldUsedClasses: number;
  oldPrice: number;
  creditAmount: number;
  newPlanId: number;
  newPlanName: string;
  newMaxClasses?: number | null;
  newPrice: number;
  amountDue: number;
  startDate: string;
  endDate: string;
  status: SubscriptionStatus;
  /** Đơn thu phần chênh lệch (null = không phải trả thêm, đã nâng cấp ngay). */
  paymentId?: number | null;
  /** QR thanh toán phần chênh lệch. */
  checkout?: Checkout | null;
}

export type PaymentStatus = 'PENDING' | 'PAID' | 'FAILED' | 'REFUNDED';
export type PaymentMethod = 'CASH' | 'BANK_TRANSFER' | 'CARD_POS' | 'ONLINE_GATEWAY';

export interface RefundPreview {
  paymentId: number;
  paymentCode: string;
  amount: number;
  subscriptionId: number;
  planName: string;
  subscriptionStatus: string;
  willCancelSubscription: boolean;
  /** Giá gói lúc mua (đơn nâng cấp: giá đầy đủ gói mới). */
  planPrice: number;
  maxClasses: number | null;
  /** Số buổi chưa dùng (gồm buổi đã đặt sắp bị huỷ). */
  unusedClasses: number | null;
  durationDays: number;
  remainingDays: number | null;
  unusedValue: number;
  /** Đơn nâng cấp: phần gói cũ đã trừ vào đơn, trả lại bằng cách khôi phục gói cũ. */
  restoredCredit: number;
  suggestedRefundAmount: number;
  blockedReason: string | null;
  cancelledBookings: { bookingId: number; sessionId: number; className: string; startTime: string }[];
  restoredPlanName: string | null;
  restoredStatus: string | null;
  restoredRemainingClasses: number | null;
  restoredEndDate: string | null;
}

export interface Payment {
  paymentId: number;
  paymentCode: string;
  subscriptionId: number;
  subscriptionStatus: SubscriptionStatus;
  subscriptionStartDate?: string | null;
  subscriptionEndDate?: string | null;
  memberId: number;
  memberName: string;
  planId: number;
  planName: string;
  purchaseType?: PurchaseType | null;
  amount: number;
  /** Số tiền thực hoàn (chỉ có khi status = REFUNDED). */
  refundedAmount?: number | null;
  paymentMethod: PaymentMethod;
  status: PaymentStatus;
  gatewayRef?: string | null;
  recordedBy?: number | null;
  recordedByName?: string | null;
  paidAt?: string | null;
  note?: string | null;
  invoiceId?: number | null;
  invoiceNumber?: string | null;
  createdAt: string;
}

export interface Checkout {
  paymentId: number;
  paymentCode: string;
  subscriptionId: number;
  planName: string;
  amount: number;
  status: PaymentStatus;
  expectedStartDate: string;
  expectedEndDate: string;
  gateway: 'Mock' | 'VietQr' | 'PayOS' | string;
  payUrl?: string | null;
  qrCodeDataUrl: string;
  bankTransfer?: {
    bankName: string;
    bankBin: string;
    accountNo: string;
    accountName: string;
    amount: number;
    transferContent: string;
  } | null;
  expiresAt: string;
  isExistingOrder: boolean;
  /** NEW | RENEW | UPGRADE. */
  purchaseType?: PurchaseType | null;
  /** Nâng cấp: giá trị còn lại của gói cũ đã trừ. */
  creditAmount?: number;
  /** Nâng cấp không phải trả thêm ⇒ đã áp dụng ngay, không có QR. */
  noPaymentRequired?: boolean;
}

/** Buổi học sắp đặt sẽ trừ vào gói nào. */
export interface BookingSubscriptionPreview {
  subscriptionId: number;
  planName: string;
  remainingClasses?: number | null;
  startDate: string;
  endDate: string;
  isCurrentPackage: boolean;
  activatesEarly: boolean;
}

export interface Invoice {
  invoiceId: number;
  invoiceNumber: string;
  paymentId: number;
  paymentCode: string;
  paymentMethod: PaymentMethod;
  memberId: number;
  customer: { fullName: string; phone?: string | null; email?: string | null; memberCode?: string | null };
  lineItems: {
    planCode: string;
    planName: string;
    durationDays: number;
    maxClasses?: number | null;
    startDate?: string | null;
    endDate?: string | null;
    unitPrice: number;
    qty: number;
  }[];
  subtotal: number;
  discountAmount: number;
  totalAmount: number;
  issuedAt: string;
}

export interface CounterPaymentResult {
  payment: Payment;
  invoice: Invoice;
  amountReceived?: number | null;
  changeAmount?: number | null;
}

export interface PaymentEventItem {
  id: number;
  previousStatus?: PaymentStatus | null;
  status: PaymentStatus;
  action: string;
  amount?: number | null;
  note?: string | null;
  actorId?: number | null;
  createdAt: string;
}

export interface PaymentTimeline {
  paymentId: number;
  paymentCode: string;
  status: PaymentStatus;
  paymentMethod: PaymentMethod;
  amount: number;
  memberId: number;
  createdAt: string;
  events: PaymentEventItem[];
}

export type SessionStatus = 'SCHEDULED' | 'ONGOING' | 'COMPLETED' | 'CANCELLED';

export interface ClassSession {
  sessionId: number;
  classId: number;
  classCode: string;
  className: string;
  /** Trình độ của lớp mẫu: BEGINNER | INTERMEDIATE | ADVANCED | ALL. */
  classLevel?: string;
  sportId: number;
  sportName: string;
  coachId: number;
  coachName: string;
  roomId: number;
  roomName: string;
  startTime: string;
  endTime: string;
  maxCapacity: number;
  enrolledCount: number;
  availableSlots: number;
  status: SessionStatus;
  notes?: string | null;
}

export interface ClassItem {
  classId: number;
  code: string;
  name: string;
  sportId: number;
  sportName: string;
  defaultCoachId?: number | null;
  defaultCoachName?: string | null;
  defaultRoomId?: number | null;
  defaultRoomName?: string | null;
  level: 'BEGINNER' | 'INTERMEDIATE' | 'ADVANCED' | 'ALL';
  defaultCapacity: number;
  durationMinutes: number;
  /** Lịch cố định — server tự suy ra từ các buổi đã xếp (chỉ đọc). */
  schedulePattern?: string | null;
  description?: string | null;
  status: 'ACTIVE' | 'INACTIVE';
  /** Lớp đã từng có buổi học (kể cả đã huỷ) — khi đó không được xoá hẳn. */
  hasSessions?: boolean;
  /** Chỉ có trong response khi vừa đổi phòng mặc định. */
  roomMove?: RoomMoveResponse | null;
  /** Số buổi sắp tới đã huỷ khi tạm dừng lớp. */
  cancelledSessions?: number;
}

export interface Sport { sportId: number; code: string; name: string; description?: string | null; isActive: boolean; createdAt?: string }

export interface SportUpsertRequest { code?: string; name?: string; description?: string | null; isActive?: boolean }

export type RoomStatus = 'ACTIVE' | 'MAINTENANCE' | 'INACTIVE';

export interface Room { roomId: number; code: string; name: string; capacity: number; location?: string | null; status: string }

export interface RoomCreateRequest { code: string; name: string; capacity: number; location?: string | null; status?: 'ACTIVE' | 'MAINTENANCE' | 'INACTIVE' }

export type ClassLevel = ClassItem['level'];

export interface ClassUpsertRequest {
  code?: string;
  sportId?: number;
  /** Khi sửa: 0 = bỏ HLV / phòng mặc định. */
  defaultCoachId?: number | null;
  defaultRoomId?: number | null;
  name?: string;
  level?: ClassLevel;
  defaultCapacity?: number;
  durationMinutes?: number;
  description?: string | null;
  status?: 'ACTIVE' | 'INACTIVE';
  /** Khi đổi phòng mặc định: chuyển các buổi sắp tới từ ngày này (yyyy-MM-dd, mặc định hôm nay). */
  moveSessionsFrom?: string;
  /** Khi tạm dừng lớp: huỷ các buổi chưa diễn ra (hoàn lượt, báo hội viên). */
  cancelUpcomingSessions?: boolean;
}

export type RoomMoveResult = 'MOVE' | 'ROOM_CONFLICT' | 'OVER_CAPACITY';

export interface RoomMoveItem {
  sessionId: number;
  startTime: string;
  endTime: string;
  result: RoomMoveResult;
  message?: string | null;
  enrolledCount: number;
}

/** Chuyển các buổi sắp tới của lớp sang phòng mặc định mới (xem trước / đã áp dụng). */
export interface RoomMoveResponse {
  dryRun: boolean;
  roomId: number;
  roomName: string;
  fromDate: string;
  total: number;
  moved: number;
  skipped: number;
  items: RoomMoveItem[];
}

export interface BulkSessionsRequest {
  classId: number;
  coachId?: number;
  roomId?: number;
  maxCapacity?: number;
  durationMinutes?: number;
  fromDate: string;   // yyyy-MM-dd
  toDate: string;
  daysOfWeek: number[]; // 0 = CN … 6 = T7
  startTime: string;  // HH:mm:ss
  notes?: string;
  dryRun: boolean;
}

export type BulkItemResult = 'OK' | 'CREATED' | 'ROOM_CONFLICT' | 'COACH_CONFLICT' | 'PAST';
export interface BulkSessionsResponse {
  dryRun: boolean;
  total: number;
  ok: number;
  skipped: number;
  coachId: number;
  coachName: string;
  roomId: number;
  roomName: string;
  maxCapacity: number;
  durationMinutes: number;
  items: { startTime: string; endTime: string; result: BulkItemResult; message?: string | null; sessionId?: number | null }[];
}

export interface DashboardSummary {
  today: string;
  revenueToday: number;
  revenueThisMonth: number;
  /** Hoàn tiền theo ngày hoàn; thực thu = doanh thu − hoàn tiền. */
  refundsToday: number;
  refundsThisMonth: number;
  netRevenueToday: number;
  netRevenueThisMonth: number;
  paidTransactionsThisMonth: number;
  refundedTransactionsThisMonth: number;
  pendingPayments: number;
  activeSubscriptions: number;
  expiringIn7Days: number;
  totalMembers: number;
  newMembersThisMonth: number;
}

/* ── Coach: roster, kế hoạch tập, kết quả buổi tập, thông báo ─────────────── */

export type BookingStatus = 'BOOKED' | 'CANCELLED' | 'ATTENDED' | 'NO_SHOW';

export interface SessionRosterEntry {
  bookingId: number;
  memberId: number;
  memberName: string;
  status: BookingStatus;
  checkedInAt?: string | null;
}

export interface SessionRoster {
  sessionId: number;
  className: string;
  startTime: string;
  endTime: string;
  maxCapacity: number;
  enrolledCount: number;
  members: SessionRosterEntry[];
}

export type WorkoutPlanStatus = 'DRAFT' | 'ACTIVE' | 'COMPLETED' | 'ARCHIVED';

export interface WorkoutPlanExercise {
  dayOfWeek?: string | null;
  /** Ngày cụ thể (yyyy-MM-dd). Có ngày thì buổi chỉ rơi đúng ngày này (tập bù/đổi lịch). */
  date?: string | null;
  /** Giờ bắt đầu buổi tập, dạng "HH:mm" hoặc "HH:mm:ss". */
  startTime?: string | null;
  /** Ghi chú cho riêng buổi/ngày này. */
  dayNote?: string | null;
  exerciseName: string;
  sets?: number | null;
  reps?: number | null;
  durationMinutes?: number | null;
  notes?: string | null;
}

export interface WorkoutPlanResponse {
  planId: number;
  coachId: number;
  memberId?: number | null;
  classId?: number | null;
  title: string;
  description?: string | null;
  exercises: WorkoutPlanExercise[];
  startDate?: string | null;
  endDate?: string | null;
  status: WorkoutPlanStatus;
  createdAt: string;
  updatedAt: string;
}

/** Không có học viên => 1 kế hoạch cả lớp; có học viên => mỗi người 1 kế hoạch riêng. */
export interface CreateWorkoutPlanRequest {
  memberId?: number | null;
  memberIds?: number[] | null;
  classId?: number | null;
  title: string;
  description?: string | null;
  startDate?: string | null;
  endDate?: string | null;
  status?: WorkoutPlanStatus;
  exercises: WorkoutPlanExercise[];
}

export interface UpdateWorkoutPlanRequest {
  title?: string;
  description?: string | null;
  status?: WorkoutPlanStatus;
  startDate?: string | null;
  endDate?: string | null;
  exercises?: WorkoutPlanExercise[];
}

export interface SessionResultResponse {
  resultId: number;
  sessionId: number;
  sessionStartTime?: string | null;
  memberId: number;
  memberName?: string | null;
  coachId: number;
  attendanceStatus: string;
  performanceScore?: number | null;
  coachFeedback?: string | null;
  progressNote?: string | null;
  createdAt: string;
}

export interface CreateSessionResultRequest {
  memberId: number;
  attendanceStatus?: string | null;
  performanceScore?: number | null;
  coachFeedback?: string | null;
  progressNote?: string | null;
}

export type NotificationKind = 'GENERAL' | 'REMINDER' | 'SCHEDULE_CHANGE';

export interface NotificationResponse {
  notificationId: number;
  userId: number;
  createdBy?: number | null;
  title: string;
  message: string;
  type: string;
  relatedUrl?: string | null;
  isRead: boolean;
  createdAt: string;
  readAt?: string | null;
}

export interface CreateNotificationRequest {
  recipientUserId: number;
  title: string;
  message: string;
  type?: string;
  relatedUrl?: string | null;
}

export interface BulkNotificationRequest {
  recipientUserIds: number[];
  title: string;
  message: string;
  type?: string;
  relatedUrl?: string | null;
}

/** Nhóm người nhận: học viên / HLV / nhân viên (quản lý) / tất cả (quản lý). */
export type NotificationAudience = 'MEMBERS' | 'COACHES' | 'STAFF' | 'EVERYONE';

export interface NotificationRecipient {
  userId: number;
  fullName: string;
  phone: string;
  email?: string | null;
  roleCode: string;
}

export interface StaffSendNotificationRequest {
  recipientUserIds: number[];
  sendToAll?: boolean;
  audience?: NotificationAudience;
  title: string;
  message: string;
  type?: string;
  relatedUrl?: string | null;
}

export interface CoachClass {
  classId: number;
  className: string;
  sportName: string;
  level: string;
  /** Số học viên từng đặt chỗ (kể cả chỉ đặt các buổi đã qua). */
  memberCount: number;
  /** Số học viên có ít nhất một buổi sắp tới. */
  upcomingMemberCount: number;
  /** Số buổi sắp tới của lớp do HLV dạy. */
  upcomingSessionCount: number;
}

export type WorkoutDayCode = 'MON' | 'TUE' | 'WED' | 'THU' | 'FRI' | 'SAT' | 'SUN';

/** Một ngày có bài tập theo giáo án (backend đã trải lịch theo thứ). */
export interface WorkoutScheduleItem {
  planId: number;
  title: string;
  coachId: number;
  classId?: number | null;
  startTime?: string | null;
  note?: string | null;
  exercises: WorkoutPlanExercise[];
}
export interface WorkoutScheduleDay {
  date: string;
  dayOfWeek: string;
  plans: WorkoutScheduleItem[];
}

export interface DailyRevenue {
  reportDate: string; paymentMethod: PaymentMethod; transactionCount: number; grossRevenue: number;
  /** Hoàn tiền ghi theo ngày hoàn. */
  refundCount: number; refundAmount: number; netRevenue: number;
}
export interface ClassOccupancy {
  sessionId: number; className: string; sportName: string; coachName: string; roomName: string;
  startTime: string; endTime: string; sessionStatus: SessionStatus; enrolledCount: number; maxCapacity: number; fillRatePercent: number;
  attendedCount: number; attendanceRatePercent: number;
}
export interface MembershipOverview {
  planCode: string; planName: string;
  /** Đang dùng (đã tới ngày bắt đầu, còn hạn). */
  activeSubscriptions: number;
  expiredSubscriptions: number; pendingSubscriptions: number;
  /** Đã thanh toán, chờ tới lượt. */
  queuedSubscriptions: number;
  frozenSubscriptions: number;
}

export interface Booking {
  bookingId: number;
  sessionId: number;
  className: string;
  sportName?: string | null;
  sessionStartTime: string;
  sessionEndTime: string;
  sessionStatus: SessionStatus;
  roomName: string;
  coachName: string;
  memberId: number;
  memberCode?: string | null;
  memberName: string;
  memberPhone: string;
  subscriptionId: number;
  bookedBy: number;
  status: BookingStatus;
  bookedAt: string;
  cancelledAt?: string | null;
  cancelReason?: string | null;
  checkedInAt?: string | null;
}

// Alias giữ tương thích với UI Lễ tân (vốn dùng tên BookingItem).
export type BookingItem = Booking;

export type CheckinStatus = 'ALLOWED' | 'WARNING' | 'DENIED';

export interface CheckinTodayBooking {
  bookingId: number;
  sessionId: number;
  className: string;
  roomName: string;
  coachName: string;
  startTime: string;
  endTime: string;
  status: BookingStatus;
}

export interface CheckinLookup {
  member: UserResponse;
  currentSubscription?: Subscription | null;
  canCheckin: boolean;
  evaluationStatus: CheckinStatus;
  evaluationMessage: string;
  todayBookings: CheckinTodayBooking[];
}

export interface CheckinRecord {
  checkinId: number;
  memberId: number;
  memberCode: string;
  memberName: string;
  memberPhone: string;
  subscriptionId?: number | null;
  planName?: string | null;
  subscriptionEndDate?: string | null;
  remainingClasses?: number | null;
  classBookingId?: number | null;
  className?: string | null;
  checkinStatus: CheckinStatus;
  warningMessage?: string | null;
  checkedInAt: string;
  checkedOutAt?: string | null;
  checkedInByName: string;
  note?: string | null;
}

export interface TodayCheckinList {
  date: string;
  totalToday: number;
  warningCount: number;
  checkins: Paged<CheckinRecord>;
}

export type CoachAttendanceStatus = 'PRESENT' | 'LATE' | 'ABSENT';

export interface CoachAttendanceItem {
  sessionId: number;
  className: string;
  roomName: string;
  startTime: string;
  endTime: string;
  sessionStatus: SessionStatus;
  coachId: number;
  coachName: string;
  coachPhone: string;
  coachAvatarUrl?: string | null;
  attendanceId?: number | null;
  status?: CoachAttendanceStatus | null;
  checkedInAt?: string | null;
  lateMinutes?: number | null;
  recordedByName?: string | null;
  note?: string | null;
}

export interface CoachAttendanceList {
  date: string;
  total: number;
  present: number;
  late: number;
  absent: number;
  pending: number;
  items: CoachAttendanceItem[];
}

export type SupportStatus = 'PENDING' | 'IN_PROGRESS' | 'RESOLVED';
export type SupportPriority = 'LOW' | 'NORMAL' | 'HIGH' | 'URGENT';
export type SupportCategory = 'MEMBERSHIP' | 'BOOKING' | 'PAYMENT' | 'FACILITY' | 'COACH' | 'OTHER';

/* ── Flow 5 & 6 — AI ─────────────────────────────────────────────────── */
export interface AiExercise {
  dayOfWeek: string;
  startTime?: string | null;
  exerciseName: string;
  sets?: number | null;
  reps?: number | null;
  durationMinutes?: number | null;
  note?: string | null;
}

export interface AiStudentPlan {
  memberId: number;
  fullName: string;
  registeredSessions: number;
  existingPlans: number;
  conflictCount: number;
  rationale: string;
  exercises: AiExercise[];
}

export interface AiClassRecommendationResponse {
  classId: number;
  className: string;
  sport?: string | null;
  level: string;
  /** Số thứ trong tuần có buổi học — lấy từ lịch thật của lớp. */
  daysPerWeek: number;
  /** Thời lượng mỗi buổi của lớp (phút). */
  durationMinutes: number;
  /** Lịch cố định của lớp mà bài tập đã được xếp vào. */
  scheduleSlots: { dayOfWeek: string; startTime: string }[];
  summary: string;
  rationale: string;
  disclaimer: string;
  students: AiStudentPlan[];
  generatedAt: string;
}

export interface AiEnrolledClass {
  classId: number;
  className: string;
  code: string;
  sport?: string | null;
  level?: string | null;
}

export interface AiWorkoutRecommendationResponse {
  memberId: number;
  memberName: string;
  goal: string;
  level: string;
  recommendedDaysPerWeek: number;
  exercises: AiExercise[];
  summary: string;
  rationale: string;
  disclaimer: string;
  enrolledClasses?: AiEnrolledClass[];
  generatedAt: string;
}

export interface AiWorkoutRecommendationRequest {
  memberId?: number | null;
  goal?: string | null;
  level?: string | null;
  daysPerWeek?: number;
  focus?: string | null;
  notes?: string | null;
}

export interface AiAssistantResponse {
  answer: string;
  intent: string;
  answeredBy: string;
  canEscalate: boolean;
  groundingData?: unknown;
  actions?: AiAction[];
  generatedAt: string;
}

export interface AiAction {
  label: string;
  kind: 'NAVIGATE' | 'REGISTER_CLASS';
  sessionId?: number | null;
  url?: string | null;
  tone?: string | null;
}

export interface SupportTicket {
  id: number;
  ticketCode: string;
  memberId: number;
  memberCode: string;
  memberName: string;
  memberPhone: string;
  createdBy: number;
  createdByName: string;
  assignedTo?: number | null;
  assignedToName?: string | null;
  subscriptionId?: number | null;
  paymentId?: number | null;
  category: SupportCategory;
  priority: SupportPriority;
  subject: string;
  description: string;
  status: SupportStatus;
  resolutionNote?: string | null;
  resolvedAt?: string | null;
  createdAt: string;
  updatedAt: string;
}

export type InternalRoleCode = 'CENTER_MANAGER' | 'COACH' | 'RECEPTIONIST';

export interface InternalUser {
  userId: number;
  fullName: string;
  email: string;
  phone: string;
  roleCode: InternalRoleCode;
  roleName: string;
  gender?: string | null;
  dateOfBirth?: string | null;
  status: UserStatus;
  isActive: boolean;
  createdBy?: number | null;
  createdByName?: string | null;
  createdByEmail?: string | null;
  createdAt: string;
  updatedAt: string;
  coachProfile?: CoachProfile | null;
}

export interface CreateInternalUserPayload {
  fullName: string;
  email: string;
  phone: string;
  password: string;
  role: InternalRoleCode;
  gender?: string;
  dateOfBirth?: string;
  coachProfile?: {
    specialties?: string[];
    experienceYears?: number;
    bio?: string;
    certifications?: string;
  };
}

export interface AuditLogItem {
  id: number;
  actorId?: number | null;
  actorName?: string | null;
  action: string;
  entityType: string;
  entityId: string;
  oldValues?: string | null;
  newValues?: string | null;
  ipAddress?: string | null;
  createdAt: string;
}
