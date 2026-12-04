import { api } from './client';
import type {
  AuthResponse, Booking, BookingStatus, Checkout, ClassItem, ClassOccupancy, ClassSession, CounterPaymentResult, DailyRevenue,
  DashboardSummary, Invoice, MembershipOverview, Paged, Payment, PaymentMethod, PaymentStatus, Plan, Sport,
  Subscription, UpdateMemberProfileRequest, UpdateUserRequest, UserResponse,
  CreateUserRequest, UpdateCoachProfileRequest, UserListQuery, UserStatus,
  BulkSessionsRequest, BulkSessionsResponse, ClassUpsertRequest, Room,
} from './types';

export const authApi = {
  login: (email: string, password: string) =>
    api<AuthResponse>('/auth/login', { method: 'POST', body: { email, password, deviceInfo: navigator.userAgent.slice(0, 200) }, auth: false }),
  googleLogin: (idToken: string) =>
    api<AuthResponse>('/auth/google', { method: 'POST', body: { idToken, deviceInfo: navigator.userAgent.slice(0, 200) }, auth: false }),
  register: (body: { email: string; password: string; fullName: string; phone?: string }) =>
    api<AuthResponse>('/auth/register', { method: 'POST', body, auth: false }),
  logout: (refreshToken: string) => api<void>('/auth/logout', { method: 'POST', body: { refreshToken } }),
};

export const usersApi = {
  me: () => api<UserResponse>('/users/me'),
  updateMe: (body: UpdateUserRequest) => api<UserResponse>('/users/me', { method: 'PUT', body }),
  updateMemberProfile: (body: UpdateMemberProfileRequest) =>
    api<UserResponse>('/users/me/member-profile', { method: 'PUT', body }),
  changePassword: (body: { currentPassword: string; newPassword: string }) =>
    api<void>('/users/me/change-password', { method: 'POST', body }),
  searchMembers: (keyword: string) =>
    api<Paged<UserResponse>>('/users', { query: { keyword, roleCode: 'MEMBER', status: 'ACTIVE', page: 1, pageSize: 8 } }),

  // ── Quản lý người dùng (STAFF; đổi trạng thái & hồ sơ HLV chỉ CENTER_MANAGER) ──
  /** Danh sách — hồ sơ kèm theo đã ẩn ghi chú sức khoẻ & liên hệ khẩn cấp. */
  list: (q: UserListQuery) => api<Paged<UserResponse>>('/users', { query: { page: 1, pageSize: 20, ...q } }),
  get: (id: number) => api<UserResponse>(`/users/${id}`),
  create: (body: CreateUserRequest) => api<UserResponse>('/users', { method: 'POST', body }),
  update: (id: number, body: UpdateUserRequest) => api<UserResponse>(`/users/${id}`, { method: 'PUT', body }),
  setStatus: (id: number, status: UserStatus, reason?: string) =>
    api<UserResponse>(`/users/${id}/status`, { method: 'PATCH', body: { status, reason: reason || undefined } }),
  updateCoachProfile: (id: number, body: UpdateCoachProfileRequest) =>
    api<UserResponse>(`/users/${id}/coach-profile`, { method: 'PUT', body }),
};

export const membershipApi = {
  plans: () => api<Plan[]>('/memberships/plans', { auth: false }),
  mySubscription: () => api<Subscription>('/memberships/my-subscription'),
  subscriptions: (q: { memberId?: number; status?: string; pageSize?: number }) =>
    api<Paged<Subscription>>('/memberships/subscriptions', { query: { page: 1, pageSize: 20, ...q } }),
};

export interface PaymentQuery {
  memberId?: number;
  status?: PaymentStatus | '';
  paymentMethod?: PaymentMethod | '';
  from?: string;
  to?: string;
  page?: number;
  pageSize?: number;
}

export const paymentsApi = {
  checkout: (planId: number) => api<Checkout>('/payments/checkout', { method: 'POST', body: { planId } }),
  get: (id: number) => api<Payment>(`/payments/${id}`),
  mine: (page = 1, pageSize = 20) => api<Paged<Payment>>('/payments/my', { query: { page, pageSize } }),
  list: (q: PaymentQuery) => api<Paged<Payment>>('/payments', { query: { page: 1, pageSize: 20, ...q } }),
  invoice: (id: number) => api<Invoice>(`/payments/${id}/invoice`),
  cancel: (id: number) => api<Payment>(`/payments/${id}/cancel`, { method: 'POST' }),
  refund: (id: number, reason: string) => api<Payment>(`/payments/${id}/refund`, { method: 'POST', body: { reason } }),
  counter: (body: {
    memberId?: number; planId?: number; subscriptionId?: number;
    paymentMethod: 'CASH' | 'CARD_POS' | 'BANK_TRANSFER'; amountReceived?: number; gatewayRef?: string; note?: string;
  }) => api<CounterPaymentResult>('/payments/counter', { method: 'POST', body }),
};

export const catalogApi = {
  sports: () => api<Sport[]>('/sports', { auth: false }),
  classes: (q: { keyword?: string; sportId?: number; status?: string; page?: number; pageSize?: number }) =>
    api<Paged<ClassItem>>('/classes', { query: { page: 1, pageSize: 50, ...q } }),
  sessions: (q: { fromDate?: string; toDate?: string; sportId?: number; classId?: number; coachId?: number; status?: string; pageSize?: number }) =>
    api<Paged<ClassSession>>('/class-sessions', { query: { page: 1, pageSize: 100, ...q } }),
  mySchedule: (q: { fromDate?: string; toDate?: string }) =>
    api<Paged<ClassSession>>('/class-sessions/my-schedule', { query: { page: 1, pageSize: 100, ...q } }),
  rooms: (status = 'ACTIVE') => api<Room[]>('/rooms', { query: { status }, auth: false }),
  createClass: (body: ClassUpsertRequest) => api<ClassItem>('/classes', { method: 'POST', body }),
  updateClass: (id: number, body: ClassUpsertRequest) => api<ClassItem>(`/classes/${id}`, { method: 'PUT', body }),
  updateSession: (id: number, body: { coachId?: number; roomId?: number; startTime?: string; endTime?: string; maxCapacity?: number; notes?: string }) =>
    api<ClassSession>(`/class-sessions/${id}`, { method: 'PUT', body }),
  /** Xếp lịch lặp lại theo tuần; dryRun = true để xem trước, không ghi DB. */
  bulkSessions: (body: BulkSessionsRequest) => api<BulkSessionsResponse>('/class-sessions/bulk', { method: 'POST', body }),
  cancelSession: (id: number, reason: string) =>
    api<unknown>(`/class-sessions/${id}/cancel`, { method: 'POST', body: { reason } }),
};

export const bookingsApi = {
  /** MEMBER tự đặt (bỏ memberId) hoặc lễ tân / quản lý đặt hộ (truyền memberId). */
  create: (sessionId: number, memberId?: number) =>
    api<Booking>('/bookings', { method: 'POST', body: { sessionId, memberId } }),
  cancel: (id: number, cancelReason?: string) =>
    api<Booking>(`/bookings/${id}/cancel`, { method: 'POST', body: { cancelReason: cancelReason || undefined } }),
  mine: (q: { status?: BookingStatus; pageSize?: number } = {}) =>
    api<Paged<Booking>>('/bookings/me', { query: { page: 1, pageSize: 100, ...q } }),
  /** Danh sách học viên của 1 buổi — dùng cho điểm danh. */
  bySession: (sessionId: number) =>
    api<Paged<Booking>>('/bookings', { query: { sessionId, page: 1, pageSize: 100 } }),
  checkIn: (id: number) => api<Booking>(`/bookings/${id}/checkin`, { method: 'PUT' }),
  noShow: (id: number) => api<Booking>(`/bookings/${id}/no-show`, { method: 'PUT' }),
};

export const reportsApi = {
  summary: () => api<DashboardSummary>('/reports/summary'),
  dailyRevenue: (from: string, to: string) => api<DailyRevenue[]>('/reports/daily-revenue', { query: { from, to } }),
  occupancy: (from: string, to: string) => api<ClassOccupancy[]>('/reports/class-occupancy', { query: { from, to } }),
  membershipOverview: () => api<MembershipOverview[]>('/reports/membership-overview'),
};
