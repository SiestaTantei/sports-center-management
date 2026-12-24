import { useEffect } from 'react';
import { useQueryClient, type QueryClient } from '@tanstack/react-query';
import { HubConnectionBuilder, HubConnectionState, LogLevel, type HubConnection } from '@microsoft/signalr';
import { freshAccessToken } from '../api/client';
import { useAuth } from '../auth/authStore';
import { useToast } from '../components/ui';

/** URL hub SignalR: ưu tiên VITE_REALTIME_URL, không có thì suy ra từ VITE_API_BASE_URL, cuối cùng là '/hubs/realtime' (dev qua Vite proxy). */
function realtimeUrl(): string {
  const explicit = import.meta.env.VITE_REALTIME_URL as string | undefined;
  if (explicit) return explicit;
  const api = import.meta.env.VITE_API_BASE_URL as string | undefined;
  if (api) {
    try {
      return new URL('/hubs/realtime', api).toString();
    } catch {
      // VITE_API_BASE_URL không phải URL tuyệt đối (vd: '/api/v1') → dùng tương đối như dev.
    }
  }
  return '/hubs/realtime';
}

/**
 * Realtime cho mọi trang của mọi vai trò.
 *
 * Server (EF Core interceptor) gửi `changed(entities)` mỗi khi dữ liệu được lưu — kể cả job nền.
 * Ở đây ta tải lại các query đang hiển thị thuộc loại dữ liệu đó. Sự kiện chỉ mang TÊN entity,
 * dữ liệu luôn lấy lại qua API có phân quyền.
 *
 * Thêm trang mới: nếu queryKey[0] của trang chưa có trong bảng dưới, thêm vào entity tương ứng.
 * Entity lạ (chưa có trong bảng) ⇒ tải lại mọi query đang hiển thị cho chắc.
 */
const USER_KEYS = [
  'users', 'user', 'user-detail', 'me', 'admin-internal-users', 'desk-members', 'member-search',
  'coach-directory', 'coach-member-profile', 'coach-my-members', 'coach-my-members-all', 'coach-class-members',
  'staff-notif-recipients', 'checkin-lookup', 'checkins-today', 'coach-attendances', 'coach-roster', 'session-roster',
];
const SESSION_KEYS = [
  'sessions', 'upcoming-sessions', 'my-schedule', 'coach-class-schedule', 'classes', 'coach-my-classes', 'bulk-preview', 'coach-attendances',
];
const BOOKING_KEYS = [
  'bookings', 'my-bookings', 'member-bookings', 'member-booking-history', 'session-roster', 'coach-roster',
  'coach-class-members', 'coach-my-members', 'coach-my-members-all', 'checkin-lookup',
];
const SUBSCRIPTION_KEYS = ['member-subs', 'subscriptions', 'my-subscription', 'my-subscriptions', 'my-package-summary', 'checkout-preview', 'checkin-lookup', 'desk-members'];
const PAYMENT_KEYS = ['payments', 'payment', 'payment-timeline', 'my-payments', 'my-payments-page', 'my-payments-all', 'invoice', 'my-package-summary'];
const WORKOUT_SCHEDULE_KEYS = ['my-workout-schedule', 'coach-member-schedule'];

export const ENTITY_QUERY_KEYS: Record<string, string[]> = {
  User: USER_KEYS,
  MemberProfile: USER_KEYS,
  CoachProfile: USER_KEYS,
  Role: USER_KEYS,
  MembershipPlan: ['plans', 'admin-membership-plans', ...SUBSCRIPTION_KEYS],
  Subscription: [...SUBSCRIPTION_KEYS, 'reports'],
  Payment: [...PAYMENT_KEYS, ...SUBSCRIPTION_KEYS, 'reports'],
  PaymentEvent: PAYMENT_KEYS,
  Invoice: [...PAYMENT_KEYS, 'reports'],
  Sport: ['sports', ...SESSION_KEYS],
  Room: ['rooms', ...SESSION_KEYS],
  Class: SESSION_KEYS,
  ClassSession: [...SESSION_KEYS, ...BOOKING_KEYS, ...WORKOUT_SCHEDULE_KEYS, 'reports'],
  ClassBooking: [...BOOKING_KEYS, ...SESSION_KEYS, ...WORKOUT_SCHEDULE_KEYS, 'member-subs', 'my-subscription', 'my-package-summary', 'reports'],
  MemberCheckin: ['checkins-today', 'checkin-lookup', 'member-subs', 'my-subscription', 'reports'],
  CoachAttendance: ['coach-attendances', 'audit-logs'],
  SessionResult: ['coach-results', 'coach-member-results', 'member-session-results'],
  WorkoutPlan: ['coach-plans', 'coach-member-plans', 'coach-class-plans', 'member-workout-plans', ...WORKOUT_SCHEDULE_KEYS],
  Notification: [
    'unread-notifs', 'member-notifs', 'staff-notifs-mine', 'staff-notifs-sent',
    'coach-notifs-mine', 'coach-notifs-sent', 'coach-notifs-unread',
  ],
  SupportRequest: ['support-requests'],
  AuditLog: ['audit-logs'],
};

/** Tải lại các query thuộc các entity vừa đổi (query đang hiển thị refetch ngay, còn lại đánh dấu cũ). */
export function invalidateForEntities(qc: QueryClient, entities: Iterable<string>) {
  const roots = new Set<string>();
  for (const entity of entities) {
    const keys = ENTITY_QUERY_KEYS[entity];
    if (!keys) { void qc.invalidateQueries(); return; }
    keys.forEach((k) => roots.add(k));
  }
  if (roots.size === 0) return;
  void qc.invalidateQueries({ predicate: (q) => typeof q.queryKey[0] === 'string' && roots.has(q.queryKey[0]) });
}

interface RealtimeNotification { title: string; message: string; type: string; relatedUrl?: string | null }

const DEBOUNCE_MS = 300;
const RETRY_DELAYS_MS = [0, 2_000, 5_000, 10_000, 30_000];

/** Gắn một lần ở gốc app: giữ kết nối SignalR theo người đăng nhập hiện tại. */
export function RealtimeBridge() {
  const qc = useQueryClient();
  const toast = useToast();
  const auth = useAuth();
  // Đổi người dùng (đăng nhập / đăng xuất) ⇒ kết nối lại để server biết danh tính mới.
  const identity = auth?.user.userId ?? null;

  useEffect(() => {
    let disposed = false;
    let retryTimer: ReturnType<typeof setTimeout> | undefined;
    let flushTimer: ReturnType<typeof setTimeout> | undefined;
    const pending = new Set<string>();

    const connection: HubConnection = new HubConnectionBuilder()
      .withUrl(realtimeUrl(), {
        accessTokenFactory: async () => (identity == null ? '' : (await freshAccessToken()) ?? ''),
      })
      .withAutomaticReconnect(RETRY_DELAYS_MS)
      .configureLogging(LogLevel.Warning)
      .build();

    connection.on('changed', (entities: string[]) => {
      entities.forEach((e) => pending.add(e));
      // Gom các sự kiện dồn dập (vd: 1 thao tác ghi nhiều bảng) thành một lần tải lại.
      clearTimeout(flushTimer);
      flushTimer = setTimeout(() => {
        const batch = [...pending];
        pending.clear();
        invalidateForEntities(qc, batch);
      }, DEBOUNCE_MS);
    });

    connection.on('notification', (n: RealtimeNotification) => {
      toast(`🔔 ${n.title}${n.message ? ` — ${n.message}` : ''}`);
    });

    // Mất kết nối một lúc có thể đã lỡ sự kiện ⇒ tải lại mọi thứ đang hiển thị.
    connection.onreconnected(() => { void qc.invalidateQueries(); });

    // Tự kết nối lại hết lượt (server tắt lâu) ⇒ tiếp tục thử định kỳ.
    connection.onclose(() => {
      if (disposed) return;
      retryTimer = setTimeout(() => void start(1), RETRY_DELAYS_MS[RETRY_DELAYS_MS.length - 1]);
    });

    // Lần kết nối đầu thất bại (API chưa chạy...) ⇒ thử lại dần; withAutomaticReconnect chỉ lo khi đã từng kết nối.
    const start = async (attempt: number) => {
      if (disposed) return;
      try {
        await connection.start();
        if (attempt > 0) void qc.invalidateQueries();
      } catch {
        if (disposed) return;
        const delay = RETRY_DELAYS_MS[Math.min(attempt + 1, RETRY_DELAYS_MS.length - 1)];
        retryTimer = setTimeout(() => void start(attempt + 1), delay);
      }
    };
    void start(0);

    return () => {
      disposed = true;
      clearTimeout(retryTimer);
      clearTimeout(flushTimer);
      if (connection.state !== HubConnectionState.Disconnected) void connection.stop();
    };
  }, [identity, qc, toast]);

  return null;
}
