import { api } from './client';
import type {
  AuthResponse, BookingItem, CheckinLookup, CheckinRecord, Checkout, ClassItem, ClassOccupancy, ClassSession,
  CounterPaymentResult, DailyRevenue, DashboardSummary, Invoice, MembershipOverview, Paged, Payment, PaymentMethod,
  PaymentStatus, Plan, Sport, Subscription, SupportCategory, SupportPriority, SupportStatus, SupportTicket,
  TodayCheckinList, UpdateMemberProfileRequest, UpdateUserRequest, UserResponse,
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
  listMembers: (q: { keyword?: string; status?: string; page?: number; pageSize?: number }) =>
    api<Paged<UserResponse>>('/users', { query: { roleCode: 'MEMBER', page: 1, pageSize: 20, ...q } }),
  get: (userId: number) => api<UserResponse>(`/users/${userId}`),
  createWalkIn: (body: {
    fullName: string;
    phone: string;
    email?: string;
    password?: string;
    gender?: string;
    dateOfBirth?: string;
    fitnessGoal?: string;
    emergencyContact?: string;
    medicalNotes?: string;
  }) => api<UserResponse>('/users/walk-in', { method: 'POST', body }),
  update: (userId: number, body: { fullName?: string; email?: string; gender?: string; dateOfBirth?: string }) =>
    api<UserResponse>(`/users/${userId}`, { method: 'PUT', body }),
  updateMemberProfileById: (userId: number, body: {
    fitnessGoal?: string;
    experienceLevel?: string;
    heightCm?: number | null;
    weightKg?: number | null;
    medicalNotes?: string;
    emergencyContact?: string;
  }) => api<UserResponse>(`/users/${userId}/member-profile`, { method: 'PUT', body }),
};

export const membershipApi = {
  plans: () => api<Plan[]>('/memberships/plans', { auth: false }),
  mySubscription: () => api<Subscription>('/memberships/my-subscription'),
  subscriptions: (q: { memberId?: number; status?: string; pageSize?: number }) =>
    api<Paged<Subscription>>('/memberships/subscriptions', { query: { page: 1, pageSize: 20, ...q } }),
  freeze: (subscriptionId: number, body: { frozenUntil?: string; reason?: string }) =>
    api<Subscription>(`/memberships/subscriptions/${subscriptionId}/freeze`, { method: 'POST', body }),
  unfreeze: (subscriptionId: number) =>
    api<Subscription>(`/memberships/subscriptions/${subscriptionId}/unfreeze`, { method: 'POST' }),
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
  sessions: (q: { fromDate?: string; toDate?: string; sportId?: number; status?: string; pageSize?: number }) =>
    api<Paged<ClassSession>>('/class-sessions', { query: { page: 1, pageSize: 100, ...q } }),
  mySchedule: (q: { fromDate?: string; toDate?: string }) =>
    api<Paged<ClassSession>>('/class-sessions/my-schedule', { query: { page: 1, pageSize: 100, ...q } }),
  cancelSession: (id: number, reason: string) =>
    api<unknown>(`/class-sessions/${id}/cancel`, { method: 'POST', body: { reason } }),
};

export const bookingsApi = {
  list: (q: { sessionId?: number; memberId?: number; status?: string; fromDate?: string; toDate?: string; page?: number; pageSize?: number }) =>
    api<Paged<BookingItem>>('/bookings', { query: { page: 1, pageSize: 50, ...q } }),
  create: (body: { sessionId: number; memberId?: number }) =>
    api<BookingItem>('/bookings', { method: 'POST', body }),
  cancel: (bookingId: number, cancelReason?: string) =>
    api<unknown>(`/bookings/${bookingId}/cancel`, { method: 'POST', body: { cancelReason } }),
  checkin: (bookingId: number) =>
    api<unknown>(`/bookings/${bookingId}/checkin`, { method: 'PUT' }),
};

export const checkinsApi = {
  lookup: (identifier: string) =>
    api<CheckinLookup>('/checkins/lookup', { query: { identifier } }),
  create: (body: { memberId: number; classBookingId?: number; note?: string }) =>
    api<CheckinRecord>('/checkins', { method: 'POST', body }),
  checkout: (checkinId: number) =>
    api<CheckinRecord>(`/checkins/${checkinId}/checkout`, { method: 'POST' }),
  today: (q: { date?: string; keyword?: string; status?: string; page?: number; pageSize?: number }) =>
    api<TodayCheckinList>('/checkins/today', { query: { page: 1, pageSize: 30, ...q } }),
};

export const supportApi = {
  list: (q: { status?: SupportStatus | ''; priority?: SupportPriority | ''; category?: SupportCategory | ''; memberId?: number; keyword?: string; page?: number; pageSize?: number }) =>
    api<Paged<SupportTicket>>('/support-requests', { query: { page: 1, pageSize: 20, ...q } }),
  create: (body: { memberId: number; category: SupportCategory; priority: SupportPriority; subject: string; description: string }) =>
    api<SupportTicket>('/support-requests', { method: 'POST', body }),
  updateStatus: (id: number, body: { status: SupportStatus; resolutionNote?: string }) =>
    api<SupportTicket>(`/support-requests/${id}/status`, { method: 'PATCH', body }),
};

export const reportsApi = {
  summary: () => api<DashboardSummary>('/reports/summary'),
  dailyRevenue: (from: string, to: string) => api<DailyRevenue[]>('/reports/daily-revenue', { query: { from, to } }),
  occupancy: (from: string, to: string) => api<ClassOccupancy[]>('/reports/class-occupancy', { query: { from, to } }),
  membershipOverview: () => api<MembershipOverview[]>('/reports/membership-overview'),
};
