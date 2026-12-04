import { api } from './client';
import type {
  AuthResponse, Booking, BookingStatus, BulkNotificationRequest, Checkout, ClassItem, ClassOccupancy, ClassSession, CoachClass, CounterPaymentResult, CreateNotificationRequest,
  CreateSessionResultRequest, CreateWorkoutPlanRequest, DailyRevenue, DashboardSummary, Invoice, MembershipOverview,
  NotificationResponse, Paged, Payment, PaymentMethod, PaymentStatus, Plan, SessionResultResponse, SessionRoster,
  Sport, Subscription, UpdateMemberProfileRequest, UpdateUserRequest, UpdateWorkoutPlanRequest, UserResponse,
  WorkoutPlanResponse,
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
};

export const notificationsApi = {
  mine: (page = 1, pageSize = 50) => api<NotificationResponse[]>('/notifications/me', { query: { page, pageSize } }),
  unreadCount: () => api<number>('/notifications/me/unread-count'),
  markRead: (id: number) => api<NotificationResponse>(`/notifications/me/${id}/read`, { method: 'PUT' }),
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

/* ── Coach abilities ────────────────────────────────────────────────────── */
export const coachApi = {
  roster: (sessionId: number) => api<SessionRoster>(`/coach/sessions/${sessionId}/roster`),
  memberProfile: (memberId: number) => api<UserResponse>(`/coach/members/${memberId}/profile`),
  myMembers: (keyword?: string) =>
    api<UserResponse[]>('/coach/members', { query: keyword ? { keyword } : {} }),
  myClasses: () => api<CoachClass[]>('/coach/classes'),
  classMembers: (classId: number) => api<UserResponse[]>(`/coach/classes/${classId}/members`),

  workoutPlans: {
    mine: () => api<WorkoutPlanResponse[]>('/coach/workout-plans'),
    create: (body: CreateWorkoutPlanRequest) => api<WorkoutPlanResponse>('/coach/workout-plans', { method: 'POST', body }),
    get: (id: number) => api<WorkoutPlanResponse>(`/coach/workout-plans/${id}`),
    update: (id: number, body: UpdateWorkoutPlanRequest) =>
      api<WorkoutPlanResponse>(`/coach/workout-plans/${id}`, { method: 'PUT', body }),
    byMember: (memberId: number) => api<WorkoutPlanResponse[]>(`/coach/members/${memberId}/workout-plans`),
  },

  sessionResults: {
    record: (sessionId: number, body: CreateSessionResultRequest) =>
      api<SessionResultResponse>(`/coach/sessions/${sessionId}/results`, { method: 'POST', body }),
    bySession: (sessionId: number) => api<SessionResultResponse[]>(`/coach/sessions/${sessionId}/results`),
    byMember: (memberId: number) => api<SessionResultResponse[]>(`/coach/members/${memberId}/results`),
  },

  notifications: {
    send: (body: CreateNotificationRequest) => api<NotificationResponse>('/coach/notifications', { method: 'POST', body }),
    broadcast: (body: { title: string; message: string; type?: string; relatedUrl?: string | null }) =>
      api<number>('/coach/notifications/broadcast', { method: 'POST', body }),
    bulk: (body: BulkNotificationRequest) => api<number>('/coach/notifications/bulk', { method: 'POST', body }),
    sent: (page = 1, pageSize = 20) => api<NotificationResponse[]>(`/coach/notifications/sent`, { query: { page, pageSize } }),
    mine: (page = 1, pageSize = 20) => api<NotificationResponse[]>(`/coach/me/notifications`, { query: { page, pageSize } }),
    unreadCount: () => api<number>(`/coach/me/notifications/unread-count`),
    markRead: (id: number) => api<NotificationResponse>(`/coach/me/notifications/${id}/read`, { method: 'PUT' }),
  },
};

/* ── Điểm danh (check-in / no-show) ─────────────────────────────────────── */
export const bookingApi = {
  checkIn: (id: number) => api<unknown>(`/bookings/${id}/checkin`, { method: 'PUT' }),
  markNoShow: (id: number) => api<unknown>(`/bookings/${id}/no-show`, { method: 'PUT' }),
};

export const catalogApi = {
  sports: () => api<Sport[]>('/sports', { auth: false }),
  classes: (q: { keyword?: string; sportId?: number; status?: string; page?: number; pageSize?: number }) =>
    api<Paged<ClassItem>>('/classes', { query: { page: 1, pageSize: 50, ...q } }),
  sessions: (q: { fromDate?: string; toDate?: string; sportId?: number; status?: string; pageSize?: number }) =>
    api<Paged<ClassSession>>('/class-sessions', { query: { page: 1, pageSize: 100, ...q } }),
  mySchedule: (q: { fromDate?: string; toDate?: string }) =>
    api<Paged<ClassSession>>('/class-sessions/my-schedule', { query: { page: 1, pageSize: 100, ...q } }),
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
