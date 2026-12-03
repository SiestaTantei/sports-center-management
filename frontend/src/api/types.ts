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
}

export interface UpdateUserRequest {
  fullName?: string;
  email?: string | null;
  gender?: string | null;
  dateOfBirth?: string | null;
  avatarUrl?: string | null;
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
}

export type PaymentStatus = 'PENDING' | 'PAID' | 'FAILED' | 'REFUNDED';
export type PaymentMethod = 'CASH' | 'BANK_TRANSFER' | 'CARD_POS' | 'ONLINE_GATEWAY';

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
  amount: number;
  paymentMethod: PaymentMethod;
  status: PaymentStatus;
  gatewayRef?: string | null;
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
  gateway: 'Mock' | 'VietQr' | string;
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

export type SessionStatus = 'SCHEDULED' | 'ONGOING' | 'COMPLETED' | 'CANCELLED';

export interface ClassSession {
  sessionId: number;
  classId: number;
  classCode: string;
  className: string;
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
  defaultCoachName?: string | null;
  defaultRoomName?: string | null;
  level: 'BEGINNER' | 'INTERMEDIATE' | 'ADVANCED' | 'ALL';
  defaultCapacity: number;
  durationMinutes: number;
  schedulePattern?: string | null;
  description?: string | null;
  status: 'ACTIVE' | 'INACTIVE';
}

export interface Sport { sportId: number; code: string; name: string; isActive: boolean }

export interface DashboardSummary {
  today: string;
  revenueToday: number;
  revenueThisMonth: number;
  paidTransactionsThisMonth: number;
  pendingPayments: number;
  activeSubscriptions: number;
  expiringIn7Days: number;
  totalMembers: number;
  newMembersThisMonth: number;
}

export interface DailyRevenue { reportDate: string; paymentMethod: PaymentMethod; transactionCount: number; grossRevenue: number }
export interface ClassOccupancy {
  sessionId: number; className: string; sportName: string; coachName: string; roomName: string;
  startTime: string; sessionStatus: SessionStatus; enrolledCount: number; maxCapacity: number; fillRatePercent: number;
}
export interface MembershipOverview { planCode: string; planName: string; activeSubscriptions: number; expiredSubscriptions: number; pendingSubscriptions: number }

export type BookingStatus = 'BOOKED' | 'CANCELLED' | 'ATTENDED' | 'NO_SHOW';

export interface BookingItem {
  bookingId: number;
  sessionId: number;
  className: string;
  sportName: string;
  roomName: string;
  coachName: string;
  sessionStartTime: string;
  sessionEndTime: string;
  memberId: number;
  memberCode: string;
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

export type SupportStatus = 'PENDING' | 'IN_PROGRESS' | 'RESOLVED';
export type SupportPriority = 'LOW' | 'NORMAL' | 'HIGH' | 'URGENT';
export type SupportCategory = 'MEMBERSHIP' | 'BOOKING' | 'PAYMENT' | 'FACILITY' | 'COACH' | 'OTHER';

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
