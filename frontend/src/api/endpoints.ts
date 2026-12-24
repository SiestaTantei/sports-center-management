import { api } from './client';
import type {
  RefundPreview, AuditLogItem, AuthResponse, Booking, BookingStatus, BulkNotificationRequest, BulkSessionsRequest, BulkSessionsResponse,
  BookingSubscriptionPreview, CheckinLookup, CheckinRecord, Checkout, CheckoutPreview, ClassItem, ClassOccupancy, ClassSession, ClassUpsertRequest,
  CoachAttendanceItem, CoachAttendanceList, CoachClass, RoomMoveResponse,
  CreateMembershipPlanRequest,
  CounterPaymentResult, CreateInternalUserPayload, CreateNotificationRequest, CreateSessionResultRequest,
  CreateUserRequest, CreateWorkoutPlanRequest, DailyRevenue, DashboardSummary, InternalRoleCode, InternalUser, Invoice,
  MembershipOverview, NotificationAudience, NotificationRecipient, NotificationResponse, Paged, StaffSendNotificationRequest,
  Payment, PaymentMethod, PaymentStatus, PaymentTimeline, Plan, Room, RoomCreateRequest, RoomStatus, SessionResultResponse, SessionRoster, Sport, SportUpsertRequest,
  UpdateMembershipPlanRequest,
  Subscription, SupportCategory, SupportPriority, SupportStatus, SupportTicket, TodayCheckinList, UpdateCoachProfileRequest,
  UpgradeSubscriptionResult, MemberPackageSummary,
  AiWorkoutRecommendationResponse,
  AiAssistantResponse,
  AiClassRecommendationResponse,
  UpdateMemberProfileRequest, UpdateUserRequest, UpdateWorkoutPlanRequest, UserListQuery, UserResponse, UserStatus,
  WorkoutPlanResponse, WorkoutScheduleDay,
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
  updateMemberProfileById: (userId: number, body: {
    fitnessGoal?: string;
    experienceLevel?: string;
    heightCm?: number | null;
    weightKg?: number | null;
    medicalNotes?: string;
    emergencyContact?: string;
  }) => api<UserResponse>(`/users/${userId}/member-profile`, { method: 'PUT', body }),

  // ── Quản lý người dùng (STAFF; đổi trạng thái & hồ sơ HLV chỉ CENTER_MANAGER) ──
  /** Danh sách — hồ sơ kèm theo đã ẩn ghi chú sức khoẻ & liên hệ khẩn cấp. */
  list: (q: UserListQuery) => api<Paged<UserResponse>>('/users', { query: { page: 1, pageSize: 20, ...q } }),
  create: (body: CreateUserRequest) => api<UserResponse>('/users', { method: 'POST', body }),
  update: (id: number, body: UpdateUserRequest) => api<UserResponse>(`/users/${id}`, { method: 'PUT', body }),
  /** confirmUpcomingSessions: xác nhận vẫn khoá HLV còn buổi dạy sắp tới (lần đầu server trả 409 kèm danh sách). */
  setStatus: (id: number, status: UserStatus, reason?: string, confirmUpcomingSessions?: boolean) =>
    api<UserResponse>(`/users/${id}/status`, { method: 'PATCH', body: { status, reason: reason || undefined, confirmUpcomingSessions } }),
  updateCoachProfile: (id: number, body: UpdateCoachProfileRequest) =>
    api<UserResponse>(`/users/${id}/coach-profile`, { method: 'PUT', body }),
};

export const notificationsApi = {
  mine: (page = 1, pageSize = 50) => api<NotificationResponse[]>('/notifications/me', { query: { page, pageSize } }),
  unreadCount: () => api<number>('/notifications/me/unread-count'),
  markRead: (id: number) => api<NotificationResponse>(`/notifications/me/${id}/read`, { method: 'PUT' }),
  markAllRead: () => api<number>('/notifications/me/read-all', { method: 'PUT' }),
};

/** Lễ tân/quản lý gửi thông báo cho học viên, HLV, nhân viên. */
export const staffNotificationsApi = {
  recipients: (audience: NotificationAudience, keyword?: string) =>
    api<NotificationRecipient[]>('/staff-notifications/recipients', { query: { audience, keyword } }),
  send: (body: StaffSendNotificationRequest) =>
    api<number>('/staff-notifications/send', { method: 'POST', body }),
  sent: (page = 1, pageSize = 50) =>
    api<NotificationResponse[]>('/staff-notifications/sent', { query: { page, pageSize } }),
};

export const membershipApi = {
  plans: () => api<Plan[]>('/memberships/plans', { auth: false }),
  adminPlans: (q: { page?: number; pageSize?: number; isActive?: boolean }) =>
    api<Paged<Plan>>('/memberships/plans/paged', { query: { page: 1, pageSize: 20, ...q } }),
  createPlan: (body: CreateMembershipPlanRequest) =>
    api<Plan>('/memberships/plans', { method: 'POST', body }),
  updatePlan: (id: number, body: UpdateMembershipPlanRequest) =>
    api<Plan>(`/memberships/plans/${id}`, { method: 'PUT', body }),
  deletePlan: (id: number) =>
    api<void>(`/memberships/plans/${id}`, { method: 'DELETE' }),
  mySubscription: () => api<Subscription>('/memberships/my-subscription'),
  mySubscriptions: (q: { status?: string; page?: number; pageSize?: number } = {}) =>
    api<Paged<Subscription>>('/memberships/my-subscriptions', { query: { page: 1, pageSize: 20, ...q } }),
  myPackageSummary: () => api<MemberPackageSummary>('/memberships/my-package-summary'),
  upgradeMySubscription: (newPlanId: number) =>
    api<UpgradeSubscriptionResult>('/memberships/subscriptions/upgrade', { method: 'POST', body: { newPlanId } }),
  subscriptions: (q: { memberId?: number; status?: string; pageSize?: number }) =>
    api<Paged<Subscription>>('/memberships/subscriptions', { query: { page: 1, pageSize: 20, ...q } }),
  freeze: (subscriptionId: number, body: { frozenUntil?: string; reason?: string }) =>
    api<Subscription>(`/memberships/subscriptions/${subscriptionId}/freeze`, { method: 'POST', body }),
  unfreeze: (subscriptionId: number) =>
    api<Subscription>(`/memberships/subscriptions/${subscriptionId}/unfreeze`, { method: 'POST' }),
  cancelSubscription: (subscriptionId: number) =>
    api<void>(`/memberships/subscriptions/${subscriptionId}/cancel`, { method: 'POST' }),
};

export interface PaymentQuery {
  memberId?: number;
  code?: string;
  status?: PaymentStatus | '';
  paymentMethod?: PaymentMethod | '';
  from?: string;
  to?: string;
  page?: number;
  pageSize?: number;
}

export const paymentsApi = {
  /** mode RENEW = mua mới / gia hạn (xếp sau gói đã có); UPGRADE = nâng cấp gói đang dùng, trả phần chênh lệch. */
  checkout: (planId: number, mode: 'RENEW' | 'UPGRADE' = 'RENEW') =>
    api<Checkout>('/payments/checkout', { method: 'POST', body: { planId, mode } }),
  previewCheckout: (planId: number) => api<CheckoutPreview>('/payments/checkout/preview', { query: { planId } }),
  get: (id: number) => api<Payment>(`/payments/${id}`),
  mine: (pageOrQuery: number | Omit<PaymentQuery, 'memberId'> = 1, pageSize = 20) => {
    const query = typeof pageOrQuery === 'number'
      ? { page: pageOrQuery, pageSize }
      : { page: 1, pageSize: 20, ...pageOrQuery };
    return api<Paged<Payment>>('/payments/my', { query });
  },
  timeline: (id: number) => api<PaymentTimeline>(`/payments/${id}/timeline`),
  timelineByCode: (code: string) => api<PaymentTimeline>(`/payments/by-code/${encodeURIComponent(code)}/timeline`),
  list: (q: PaymentQuery) => api<Paged<Payment>>('/payments', { query: { page: 1, pageSize: 20, ...q } }),
  invoice: (id: number) => api<Invoice>(`/payments/${id}/invoice`),
  cancel: (id: number) => api<Payment>(`/payments/${id}/cancel`, { method: 'POST' }),
  refundPreview: (id: number) => api<RefundPreview>(`/payments/${id}/refund-preview`),
  refund: (id: number, reason: string, amount?: number) =>
    api<Payment>(`/payments/${id}/refund`, { method: 'POST', body: { reason, amount } }),
  counter: (body: {
    memberId?: number; planId?: number; subscriptionId?: number;
    paymentMethod: 'CASH' | 'CARD_POS' | 'BANK_TRANSFER'; amountReceived?: number; gatewayRef?: string; note?: string;
  }) => api<CounterPaymentResult>('/payments/counter', { method: 'POST', body }),
};

/* ── Coach abilities ────────────────────────────────────────────────────── */
export const coachApi = {
  directory: () => api<UserResponse[]>('/coach/directory'),
  myWorkoutPlans: () => api<WorkoutPlanResponse[]>('/coach/me/workout-plans'),
  myResults: () => api<SessionResultResponse[]>('/coach/me/results'),
  roster: (sessionId: number) => api<SessionRoster>(`/coach/sessions/${sessionId}/roster`),
  memberProfile: (memberId: number) => api<UserResponse>(`/coach/members/${memberId}/profile`),
  myMembers: (keyword?: string) =>
    api<UserResponse[]>('/coach/members', { query: keyword ? { keyword } : {} }),
  myClasses: () => api<CoachClass[]>('/coach/classes'),
  classMembers: (classId: number) => api<UserResponse[]>(`/coach/classes/${classId}/members`),

  workoutPlans: {
    mine: () => api<WorkoutPlanResponse[]>('/coach/workout-plans'),
    /** Trả về các kế hoạch đã tạo (1 cho cả lớp, hoặc 1 cho mỗi học viên được chọn). */
    create: (body: CreateWorkoutPlanRequest) => api<WorkoutPlanResponse[]>('/coach/workout-plans', { method: 'POST', body }),
    get: (id: number) => api<WorkoutPlanResponse>(`/coach/workout-plans/${id}`),
    update: (id: number, body: UpdateWorkoutPlanRequest) =>
      api<WorkoutPlanResponse>(`/coach/workout-plans/${id}`, { method: 'PUT', body }),
    byMember: (memberId: number) => api<WorkoutPlanResponse[]>(`/coach/members/${memberId}/workout-plans`),
    /** Xoá hẳn — server chỉ cho phép với kế hoạch đã lưu trữ. */
    remove: (id: number) => api<unknown>(`/coach/workout-plans/${id}`, { method: 'DELETE' }),
  },

  sessionResults: {
    record: (sessionId: number, body: CreateSessionResultRequest) =>
      api<SessionResultResponse>(`/coach/sessions/${sessionId}/results`, { method: 'POST', body }),
    bySession: (sessionId: number) => api<SessionResultResponse[]>(`/coach/sessions/${sessionId}/results`),
    byMember: (memberId: number) => api<SessionResultResponse[]>(`/coach/members/${memberId}/results`),
  },

  /** Lịch tập theo giáo án (đã trải theo ngày) — của chính mình / của một học viên. */
  myWorkoutSchedule: (from: string, to: string) =>
    api<WorkoutScheduleDay[]>('/coach/me/workout-schedule', { query: { from, to } }),
  memberWorkoutSchedule: (memberId: number, from: string, to: string) =>
    api<WorkoutScheduleDay[]>(`/coach/members/${memberId}/workout-schedule`, { query: { from, to } }),

  notifications: {
    send: (body: CreateNotificationRequest) => api<NotificationResponse>('/coach/notifications', { method: 'POST', body }),
    broadcast: (body: { title: string; message: string; type?: string; relatedUrl?: string | null }) =>
      api<number>('/coach/notifications/broadcast', { method: 'POST', body }),
    bulk: (body: BulkNotificationRequest) => api<number>('/coach/notifications/bulk', { method: 'POST', body }),
    sent: (page = 1, pageSize = 20) => api<NotificationResponse[]>(`/coach/notifications/sent`, { query: { page, pageSize } }),
    mine: (page = 1, pageSize = 20) => api<NotificationResponse[]>(`/coach/me/notifications`, { query: { page, pageSize } }),
    unreadCount: () => api<number>(`/coach/me/notifications/unread-count`),
    markRead: (id: number) => api<NotificationResponse>(`/coach/me/notifications/${id}/read`, { method: 'PUT' }),
    markAllRead: () => api<number>('/coach/me/notifications/read-all', { method: 'PUT' }),
  },
};

/* ── Điểm danh (check-in / no-show) ─────────────────────────────────────── */
export const bookingApi = {
  checkIn: (id: number) => api<unknown>(`/bookings/${id}/checkin`, { method: 'PUT' }),
  markNoShow: (id: number) => api<unknown>(`/bookings/${id}/no-show`, { method: 'PUT' }),
};

export const catalogApi = {
  sports: () => api<Sport[]>('/sports', { auth: false }),
  /** Danh mục bộ môn cho trang quản lý (lọc trạng thái & từ khoá). */
  sportsAdmin: (q: { isActive?: boolean; keyword?: string }) => api<Sport[]>('/sports', { query: q }),
  createSport: (body: SportUpsertRequest) => api<Sport>('/sports', { method: 'POST', body }),
  updateSport: (id: number, body: SportUpsertRequest) => api<Sport>(`/sports/${id}`, { method: 'PUT', body }),
  deactivateSport: (id: number) => api<unknown>(`/sports/${id}`, { method: 'DELETE' }),
  classes: (q: { keyword?: string; sportId?: number; status?: string; page?: number; pageSize?: number }) =>
    api<Paged<ClassItem>>('/classes', { query: { page: 1, pageSize: 50, ...q } }),
  sessions: (q: { fromDate?: string; toDate?: string; sportId?: number; classId?: number; coachId?: number; roomId?: number; status?: string; pageSize?: number }) =>
    api<Paged<ClassSession>>('/class-sessions', { query: { page: 1, pageSize: 100, ...q } }),
  mySchedule: (q: { fromDate?: string; toDate?: string; classId?: number; status?: string; pageSize?: number }) =>
    api<Paged<ClassSession>>('/class-sessions/my-schedule', { query: { page: 1, pageSize: 100, ...q } }),
  rooms: (status = 'ACTIVE') => api<Room[]>('/rooms', { query: { status }, auth: false }),
  /** Danh sách phòng cho trang quản lý (mọi trạng thái nếu không lọc). */
  roomsAdmin: (q: { status?: string; keyword?: string }) => api<Room[]>('/rooms', { query: q }),
  /** Tạo phòng tập (CENTER_MANAGER). */
  createRoom: (body: RoomCreateRequest) => api<Room>('/rooms', { method: 'POST', body }),
  /** Sửa phòng — giảm sức chứa bị chặn nếu buổi sắp tới đã có nhiều người đặt hơn. */
  updateRoom: (id: number, body: { code?: string; name?: string; capacity?: number; location?: string | null }) =>
    api<Room>(`/rooms/${id}`, { method: 'PUT', body }),
  /** Đổi trạng thái phòng — bảo trì / ngừng dùng bị chặn (409) khi còn buổi học sắp tới. */
  setRoomStatus: (id: number, status: RoomStatus) =>
    api<Room>(`/rooms/${id}/status`, { method: 'PATCH', body: { status } }),
  createClass: (body: ClassUpsertRequest) => api<ClassItem>('/classes', { method: 'POST', body }),
  updateClass: (id: number, body: ClassUpsertRequest) => api<ClassItem>(`/classes/${id}`, { method: 'PUT', body }),
  /** Xem trước: đổi phòng mặc định thì buổi sắp tới nào chuyển được (CENTER_MANAGER). */
  roomMovePreview: (id: number, roomId: number, fromDate: string) =>
    api<RoomMoveResponse>(`/classes/${id}/room-move-preview`, { query: { roomId, fromDate } }),
  /** Xoá hẳn lớp — server chỉ cho phép khi lớp đang tạm dừng và chưa có buổi học nào. */
  deleteClassPermanently: (id: number) => api<unknown>(`/classes/${id}/permanent`, { method: 'DELETE' }),
  updateSession: (id: number, body: { coachId?: number; roomId?: number; startTime?: string; endTime?: string; maxCapacity?: number; notes?: string }) =>
    api<ClassSession>(`/class-sessions/${id}`, { method: 'PUT', body }),
  /** Xếp lịch lặp lại theo tuần; dryRun = true để xem trước, không ghi DB. */
  bulkSessions: (body: BulkSessionsRequest) => api<BulkSessionsResponse>('/class-sessions/bulk', { method: 'POST', body }),
  cancelSession: (id: number, reason: string) =>
    api<unknown>(`/class-sessions/${id}/cancel`, { method: 'POST', body: { reason } }),
};

export const bookingsApi = {
  /** Buổi học sẽ trừ vào gói nào (member tự xem; lễ tân truyền memberId khi đặt hộ). */
  subscriptionPreview: (sessionId: number, memberId?: number) =>
    api<BookingSubscriptionPreview>('/bookings/subscription-preview', { query: { sessionId, memberId } }),
  /** Danh sách lượt đặt — Member chỉ thấy của mình; Staff/Coach lọc theo buổi/hội viên/HLV. */
  list: (q: { sessionId?: number; memberId?: number; status?: string; fromDate?: string; toDate?: string; page?: number; pageSize?: number }) =>
    api<Paged<Booking>>('/bookings', { query: { page: 1, pageSize: 50, ...q } }),
  /** MEMBER tự đặt (bỏ memberId) hoặc lễ tân / quản lý đặt hộ (truyền memberId). */
  create: (
    sessionOrBody: number | { sessionId: number; memberId?: number },
    memberId?: number,
  ) => {
    const body = typeof sessionOrBody === 'number'
      ? { sessionId: sessionOrBody, memberId }
      : sessionOrBody;
    return api<Booking>('/bookings', { method: 'POST', body });
  },
  cancel: (id: number, cancelReason?: string) =>
    api<Booking>(`/bookings/${id}/cancel`, { method: 'POST', body: { cancelReason: cancelReason || undefined } }),
  mine: (q: { status?: BookingStatus; pageSize?: number } = {}) =>
    api<Paged<Booking>>('/bookings/me', { query: { page: 1, pageSize: 100, ...q } }),
  /** Danh sách học viên của 1 buổi — dùng cho điểm danh. */
  bySession: (sessionId: number) =>
    api<Paged<Booking>>('/bookings', { query: { sessionId, page: 1, pageSize: 100 } }),
  checkIn: (id: number) => api<Booking>(`/bookings/${id}/checkin`, { method: 'PUT' }),
  noShow: (id: number) => api<Booking>(`/bookings/${id}/no-show`, { method: 'PUT' }),
  /** Alias cho UI Lễ tân viết theo tên 'checkin'. */
  checkin: (id: number) => api<Booking>(`/bookings/${id}/checkin`, { method: 'PUT' }),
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

/** Điểm danh HLV theo từng buổi dạy (Lễ tân / Quản lý ghi nhận). */
export const coachAttendancesApi = {
  byDate: (q: { date?: string; keyword?: string } = {}) =>
    api<CoachAttendanceList>('/coach-attendances', { query: q }),
  /** arrivedAt: giờ HLV đến thực tế (ISO) khi lễ tân nhập bù — bỏ trống ⇒ lấy giờ bấm. */
  markPresent: (sessionId: number, note?: string, arrivedAt?: string) =>
    api<CoachAttendanceItem>(`/coach-attendances/${sessionId}/present`, { method: 'POST', body: { note: note || undefined, arrivedAt } }),
  /** cancelSession: không có HLV dạy thay ⇒ huỷ buổi, hoàn lượt và báo hội viên. */
  markAbsent: (sessionId: number, note?: string, cancelSession = false) =>
    api<CoachAttendanceItem>(`/coach-attendances/${sessionId}/absent`, { method: 'POST', body: { note: note || undefined, cancelSession } }),
};

export const supportApi = {
  list: (q: { status?: SupportStatus | ''; priority?: SupportPriority | ''; category?: SupportCategory | ''; memberId?: number; keyword?: string; page?: number; pageSize?: number }) =>
    api<Paged<SupportTicket>>('/support-requests', { query: { page: 1, pageSize: 20, ...q } }),
  create: (body: { memberId: number; category: SupportCategory; priority: SupportPriority; subject: string; description: string }) =>
    api<SupportTicket>('/support-requests', { method: 'POST', body }),
  updateStatus: (id: number, body: { status: SupportStatus; resolutionNote?: string }) =>
    api<SupportTicket>(`/support-requests/${id}/status`, { method: 'PATCH', body }),
  /** Hội viên tự gửi yêu cầu (bảo lưu / huỷ gói / hoàn tiền). */
  createMine: (body: { category: SupportCategory; subject: string; description: string; priority?: SupportPriority; subscriptionId?: number; paymentId?: number }) =>
    api<SupportTicket>('/support-requests/my', { method: 'POST', body: { memberId: 0, priority: 'NORMAL', ...body } }),
  mine: (q: { status?: SupportStatus | ''; page?: number; pageSize?: number } = {}) =>
    api<Paged<SupportTicket>>('/support-requests/my', { query: { page: 1, pageSize: 20, ...q } }),
};

export const reportsApi = {
  summary: () => api<DashboardSummary>('/reports/summary'),
  dailyRevenue: (from: string, to: string) => api<DailyRevenue[]>('/reports/daily-revenue', { query: { from, to } }),
  occupancy: (from: string, to: string) => api<ClassOccupancy[]>('/reports/class-occupancy', { query: { from, to } }),
  membershipOverview: () => api<MembershipOverview[]>('/reports/membership-overview'),
};

export const adminUsersApi = {
  list: (q: { keyword?: string; role?: InternalRoleCode | ''; status?: UserStatus | ''; createdBy?: number; page?: number; pageSize?: number }) =>
    api<Paged<InternalUser>>('/admin/users', { query: { page: 1, pageSize: 20, ...q } }),
  get: (id: number) => api<InternalUser>(`/admin/users/${id}`),
  create: (body: CreateInternalUserPayload) => api<InternalUser>('/admin/users', { method: 'POST', body }),
  setStatus: (id: number, status: UserStatus, reason?: string, confirmUpcomingSessions?: boolean) =>
    api<InternalUser>(`/admin/users/${id}/status`, { method: 'PATCH', body: { status, reason: reason || undefined, confirmUpcomingSessions } }),
};

export const auditLogsApi = {
  list: (q: { keyword?: string; action?: string; entityType?: string; page?: number; pageSize?: number }) =>
    api<Paged<AuditLogItem>>('/audit-logs', { query: { page: 1, pageSize: 25, ...q } }),
};

/* ── Flow 5 & 6 — AI ─────────────────────────────────────────────────── */
export const aiApi = {
  /** Flow 5 — HLV/quản lý xin gợi ý kế hoạch tập cho một hội viên. */
  recommendForMember: (body: { memberId: number; daysPerWeek?: number; focus?: string; goal?: string; level?: string; notes?: string }) =>
    api<AiWorkoutRecommendationResponse>('/ai/workout-recommendation', { method: 'POST', body }),
  /** Flow 5 — HLV xin gợi ý kế hoạch tập cho CẢ LỚP. */
  recommendForClass: (body: { classId: number; memberIds?: number[]; shared?: boolean; focus?: string; notes?: string }) =>
    api<AiClassRecommendationResponse>('/ai/class-workout-recommendation', { method: 'POST', body }),
  /** Flow 5 — Hội viên tự xin gợi ý. */
  recommendForSelf: (q: { daysPerWeek?: number; focus?: string; goal?: string; level?: string } = {}) =>
    api<AiWorkoutRecommendationResponse>('/ai/me/workout-recommendation', { query: q }),
  /** Flow 6 — Hỏi trợ lý AI (kèm lịch sử hội thoại để hiểu câu nối tiếp). */
  ask: (message: string, history?: { role: string; content: string }[]) =>
    api<AiAssistantResponse>('/ai/assistant', { method: 'POST', body: { message, history } }),
};
