import type {
  BookingStatus, PaymentMethod, PaymentStatus, SessionStatus, SubscriptionStatus, SupportCategory, SupportPriority, SupportStatus,
} from '../api/types';

const vndFmt = new Intl.NumberFormat('vi-VN');
export const vnd = (n: number | null | undefined) => `${vndFmt.format(Math.round(n ?? 0))}đ`;
export const num = (n: number) => vndFmt.format(n);

/** "2026-12-02" (DateOnly) → Date ở giờ địa phương, không lệch múi giờ. */
export const parseDateOnly = (s: string) => {
  const [y, m, d] = s.split('-').map(Number);
  return new Date(y, m - 1, d);
};
const pad = (n: number) => String(n).padStart(2, '0');
export const dmy = (d: Date | string | null | undefined) => {
  if (!d) return '—';
  const x = typeof d === 'string' ? (d.length === 10 ? parseDateOnly(d) : new Date(d)) : d;
  return `${pad(x.getDate())}/${pad(x.getMonth() + 1)}/${x.getFullYear()}`;
};
export const hm = (d: Date | string) => {
  const x = typeof d === 'string' ? new Date(d) : d;
  return `${pad(x.getHours())}:${pad(x.getMinutes())}`;
};
export const dmyhm = (d: string | null | undefined) => (d ? `${dmy(d)} ${hm(d)}` : '—');
const DOW = ['CN', 'T2', 'T3', 'T4', 'T5', 'T6', 'T7'];
const DOW_LONG = ['Chủ nhật', 'Thứ Hai', 'Thứ Ba', 'Thứ Tư', 'Thứ Năm', 'Thứ Sáu', 'Thứ Bảy'];
export const dow = (d: Date | string) => DOW[(typeof d === 'string' ? new Date(d) : d).getDay()];
export const dowLong = (d: Date) => DOW_LONG[d.getDay()];
export const toDateOnly = (d: Date) => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
export const addDays = (d: Date, n: number) => { const x = new Date(d); x.setDate(x.getDate() + n); return x; };
export const startOfDay = (d: Date) => new Date(d.getFullYear(), d.getMonth(), d.getDate());
export const startOfWeek = (d: Date) => { const x = startOfDay(d); const day = (x.getDay() + 6) % 7; return addDays(x, -day); };
export const daysBetween = (a: Date, b: Date) => Math.round((startOfDay(b).getTime() - startOfDay(a).getTime()) / 86_400_000);

export const initials = (name: string) => {
  const parts = name.trim().split(/\s+/);
  return ((parts.at(-2)?.[0] ?? '') + (parts.at(-1)?.[0] ?? '')).toUpperCase() || '?';
};
export const firstName = (name: string) => name.trim().split(/\s+/).slice(-2).join(' ');

type Tone = 'success' | 'warn' | 'danger' | 'info' | 'neutral' | 'lime';
export const paymentStatus: Record<PaymentStatus, [string, Tone]> = {
  PENDING: ['Chờ thanh toán', 'warn'],
  PAID: ['Đã thanh toán', 'success'],
  FAILED: ['Thất bại', 'danger'],
  REFUNDED: ['Đã hoàn tiền', 'neutral'],
};
export const subscriptionStatus: Record<SubscriptionStatus, [string, Tone]> = {
  PENDING_PAYMENT: ['Chờ thanh toán', 'warn'],
  ACTIVE: ['Đang hoạt động', 'lime'],
  FROZEN: ['Đang bảo lưu', 'info'],
  EXPIRED: ['Đã hết hạn', 'neutral'],
  CANCELLED: ['Đã huỷ', 'danger'],
};

export const bookingStatus: Record<BookingStatus, [string, Tone]> = {
  BOOKED: ['Đã đặt', 'info'],
  ATTENDED: ['Đã tham gia', 'success'],
  CANCELLED: ['Đã huỷ', 'neutral'],
  NO_SHOW: ['Vắng mặt', 'danger'],
};

export const supportStatus: Record<SupportStatus, [string, Tone]> = {
  PENDING: ['Chờ xử lý', 'warn'],
  IN_PROGRESS: ['Đang xử lý', 'info'],
  RESOLVED: ['Đã giải quyết', 'success'],
};

export const supportPriority: Record<SupportPriority, [string, Tone]> = {
  LOW: ['Thấp', 'neutral'],
  NORMAL: ['Bình thường', 'info'],
  HIGH: ['Cao', 'warn'],
  URGENT: ['Khẩn cấp', 'danger'],
};

export const supportCategoryLabel: Record<SupportCategory, string> = {
  MEMBERSHIP: 'Gói tập',
  BOOKING: 'Lịch & Đặt lớp',
  PAYMENT: 'Thanh toán / Hoá đơn',
  FACILITY: 'Cơ sở vật chất',
  COACH: 'Huấn luyện viên',
  OTHER: 'Khác',
};
export const sessionStatus: Record<SessionStatus, [string, Tone]> = {
  SCHEDULED: ['Đã lên lịch', 'info'],
  ONGOING: ['Đang diễn ra', 'success'],
  COMPLETED: ['Đã diễn ra', 'neutral'],
  CANCELLED: ['Đã huỷ', 'danger'],
};

/** Khung giờ điểm danh — khớp BookingService (mở 30' trước giờ học, khoá 24h sau khi kết thúc). */
export const ATTENDANCE_OPENS_BEFORE_MS = 30 * 60_000;
export const ATTENDANCE_CLOSES_AFTER_MS = 24 * 3_600_000;

/**
 * Khung điểm danh (khớp BookingService ở backend): có mặt từ 30 phút trước giờ học,
 * vắng chỉ sau khi buổi học bắt đầu, khoá sổ 24 giờ sau khi kết thúc.
 */
export function attendanceWindow(startTime: string, endTime: string, now = Date.now()) {
  const start = new Date(startTime).getTime();
  const end = new Date(endTime).getTime();
  const closed = now > end + ATTENDANCE_CLOSES_AFTER_MS;
  return {
    closed,
    canCheckIn: !closed && now >= start - ATTENDANCE_OPENS_BEFORE_MS,
    canNoShow: !closed && now >= start,
    opensAt: new Date(start - ATTENDANCE_OPENS_BEFORE_MS),
  };
}

export const methodLabel: Record<PaymentMethod, string> = {
  CASH: 'Tiền mặt',
  CARD_POS: 'Thẻ POS',
  BANK_TRANSFER: 'Chuyển khoản',
  ONLINE_GATEWAY: 'Online / QR',
};
export const levelLabel: Record<string, string> = {
  BEGINNER: 'Cơ bản', INTERMEDIATE: 'Trung cấp', ADVANCED: 'Nâng cao', ALL: 'Mọi trình độ',
};

export const userStatus: Record<string, [string, Tone]> = {
  ACTIVE: ['Hoạt động', 'success'],
  INACTIVE: ['Vô hiệu hoá', 'neutral'],
  LOCKED: ['Bị khoá', 'danger'],
};
export const genderLabel: Record<string, string> = { MALE: 'Nam', FEMALE: 'Nữ', OTHER: 'Khác' };
export const goalLabel: Record<string, string> = {
  WEIGHT_LOSS: 'Giảm cân', MUSCLE_GAIN: 'Tăng cơ', ENDURANCE: 'Sức bền',
  FLEXIBILITY: 'Dẻo dai', REHAB: 'Phục hồi', GENERAL_FITNESS: 'Thể lực chung',
};

export const parseBenefits = (json: string): string[] => {
  try { const v = JSON.parse(json); return Array.isArray(v) ? v.map(String) : []; } catch { return []; }
};
