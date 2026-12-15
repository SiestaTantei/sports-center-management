/**
 * Bộ component dùng chung (design system "Trust" — xem design-system/nexus-sports/MASTER.md).
 * Mọi trang dùng các component này thay vì style lẻ: PageHeader, StatCard, StateBadge, EmptyState,
 * Avatar, SportTag, Stepper, Button, Stars, CopyText.
 */
import type { ButtonHTMLAttributes, ReactNode } from 'react';
import {
  AlertCircle, CalendarClock, Check, CheckCircle2, CircleDashed, Clock, Copy, Dumbbell, Flame, Flower2, Inbox,
  PersonStanding, RotateCcw, Star, Target, UserX, XCircle, type LucideIcon,
} from 'lucide-react';
import type { Booking, PaymentStatus } from '../api/types';
import { useCopy } from './ui';

/* ── PageHeader ────────────────────────────────────────────────────────── */
export function PageHeader({ title, description, actions, eyebrow }: {
  title: ReactNode; description?: ReactNode; actions?: ReactNode; eyebrow?: ReactNode;
}) {
  return (
    <header className="page-header">
      <div className="ph-text">
        {eyebrow && <p className="ph-eyebrow">{eyebrow}</p>}
        <h1 className="page-title">{title}</h1>
        {description && <p className="page-sub">{description}</p>}
      </div>
      {actions && <div className="ph-actions">{actions}</div>}
    </header>
  );
}

/* ── Section heading (H2) ──────────────────────────────────────────────── */
export function SectionHead({ id, title, description, action }: { id?: string; title: ReactNode; description?: ReactNode; action?: ReactNode }) {
  return (
    <div className="section-head">
      <div>
        <h2 id={id} className="section-title">{title}</h2>
        {description && <p>{description}</p>}
      </div>
      {action}
    </div>
  );
}

/* ── Button ────────────────────────────────────────────────────────────── */
type Variant = 'primary' | 'secondary' | 'ghost' | 'destructive';
const VARIANT: Record<Variant, string> = { primary: 'btn-primary', secondary: 'btn-secondary', ghost: 'btn-text', destructive: 'btn-danger' };
export function Button({ variant = 'secondary', size = 'md', loading, icon, children, className = '', disabled, ...rest }: {
  variant?: Variant; size?: 'sm' | 'md' | 'lg'; loading?: boolean; icon?: ReactNode;
} & ButtonHTMLAttributes<HTMLButtonElement>) {
  return (
    <button type="button" {...rest} disabled={disabled || loading} aria-busy={loading || undefined}
      className={`btn ${VARIANT[variant]}${size === 'md' ? '' : ` btn-${size}`} ${className}`.trim()}>
      {loading ? <span className="spinner" aria-hidden="true" /> : icon}
      {children}
    </button>
  );
}

/* ── StatCard ──────────────────────────────────────────────────────────── */
export function StatCard({ icon: Icon, label, value, unit, hint, tone = 'primary' }: {
  icon?: LucideIcon; label: string; value: ReactNode; unit?: string; hint?: ReactNode; tone?: 'primary' | 'success' | 'warn' | 'accent' | 'neutral';
}) {
  return (
    <div className="stat-card">
      <div className="sc-top">
        <span className="sc-label">{label}</span>
        {Icon && <span className={`sc-ic tone-${tone}`}><Icon size={16} aria-hidden="true" /></span>}
      </div>
      <div className="sc-value">{value}{unit && <small> {unit}</small>}</div>
      {hint && <div className="sc-hint">{hint}</div>}
    </div>
  );
}

/* ── StateBadge: bộ trạng thái chuẩn (tên + màu + icon cố định) ─────────── */
export type UiState = 'upcoming' | 'attended' | 'absent' | 'unmarked' | 'cancelled' | 'pending' | 'paid' | 'failed' | 'refunded';
export const STATE: Record<UiState, { label: string; tone: string; icon: LucideIcon }> = {
  upcoming: { label: 'Sắp diễn ra', tone: 'info', icon: CalendarClock },
  attended: { label: 'Đã tham gia', tone: 'success', icon: CheckCircle2 },
  absent: { label: 'Vắng mặt', tone: 'warn', icon: UserX },
  unmarked: { label: 'Chưa điểm danh', tone: 'neutral', icon: CircleDashed },
  cancelled: { label: 'Đã huỷ', tone: 'neutral', icon: XCircle },
  pending: { label: 'Chờ thanh toán', tone: 'warn', icon: Clock },
  paid: { label: 'Đã thanh toán', tone: 'success', icon: CheckCircle2 },
  failed: { label: 'Thất bại', tone: 'danger', icon: AlertCircle },
  refunded: { label: 'Đã hoàn tiền', tone: 'neutral', icon: RotateCcw },
};
export function StateBadge({ state, label }: { state: UiState; label?: string }) {
  const s = STATE[state];
  return <span className={`badge badge-${s.tone}`}><s.icon size={13} aria-hidden="true" />{label ?? s.label}</span>;
}
/** Trạng thái hiển thị của 1 lượt đặt. Buổi đã kết thúc mà vẫn BOOKED ⇒ "Chưa điểm danh" (không còn "Đã đặt" cho buổi đã qua). */
export function bookingState(b: Pick<Booking, 'status' | 'sessionEndTime'>, now = Date.now()): UiState {
  if (b.status === 'CANCELLED') return 'cancelled';
  if (b.status === 'ATTENDED') return 'attended';
  if (b.status === 'NO_SHOW') return 'absent';
  return new Date(b.sessionEndTime).getTime() < now ? 'unmarked' : 'upcoming';
}
export const paymentState = (s: PaymentStatus): UiState =>
  s === 'PAID' ? 'paid' : s === 'PENDING' ? 'pending' : s === 'REFUNDED' ? 'refunded' : 'failed';

/* ── EmptyState: icon + 1 dòng + 1 hành động gợi ý ─────────────────────── */
export function EmptyState({ icon: Icon = Inbox, title, text, action, compact }: {
  icon?: LucideIcon; title: string; text?: ReactNode; action?: ReactNode; compact?: boolean;
}) {
  return (
    <div className={`empty-state${compact ? ' compact' : ''}`}>
      <span className="es-ic"><Icon size={compact ? 18 : 22} aria-hidden="true" /></span>
      <div className="es-text">
        <strong>{title}</strong>
        {text && <span>{text}</span>}
      </div>
      {action && <div className="es-action">{action}</div>}
    </div>
  );
}

/* ── Avatar: ảnh thật, không có thì chữ viết tắt trên nền màu sinh theo tên ─ */
const AV = ['#dbeafe:#1e40af', '#ede9fe:#5b21b6', '#fce7f3:#9d174d', '#dcfce7:#166534', '#ffedd5:#9a3412', '#e0f2fe:#075985', '#fef3c7:#92400e', '#f1f5f9:#334155'];
export function initialsOf(name: string) {
  const p = name.trim().split(/\s+/);
  return ((p.length > 1 ? p[p.length - 2][0] : '') + (p[p.length - 1]?.[0] ?? '')).toUpperCase();
}
export function Avatar({ name, src, size = 36 }: { name: string; src?: string | null; size?: number }) {
  let h = 0; for (const ch of name) h = (h * 31 + ch.charCodeAt(0)) >>> 0;
  const [bg, fg] = AV[h % AV.length].split(':');
  const style = { width: size, height: size, fontSize: Math.round(size * 0.38) };
  return src
    ? <img className="av" src={src} alt="" style={style} />
    : <span className="av" aria-hidden="true" style={{ ...style, background: bg, color: fg }}>{initialsOf(name)}</span>;
}

/* ── Bộ môn: màu + icon riêng, dùng nhất quán ở lịch, card, filter, badge ── */
export type SportKey = 'yoga' | 'hiit' | 'boxing' | 'pilates' | 'other';
const SPORT_ICON: Record<SportKey, LucideIcon> = { yoga: Flower2, hiit: Flame, boxing: Target, pilates: PersonStanding, other: Dumbbell };
export function sportKey(nameOrCode?: string | null): SportKey {
  const s = (nameOrCode ?? '').toLowerCase();
  if (s.includes('yoga')) return 'yoga';
  if (s.includes('hiit') || s.includes('functional')) return 'hiit';
  if (s.includes('boxing') || s.includes('kick')) return 'boxing';
  if (s.includes('pilates')) return 'pilates';
  return 'other';
}
export const sportShort = (name?: string | null) => (name ?? '').split(/[&·]/)[0].trim() || 'Khác';
export const SportIcon = ({ name, size = 14 }: { name?: string | null; size?: number }) => {
  const I = SPORT_ICON[sportKey(name)];
  return <I size={size} aria-hidden="true" />;
};
export function SportTag({ name, short = true }: { name?: string | null; short?: boolean }) {
  return <span className={`sport-tag sp-${sportKey(name)}`}><SportIcon name={name} size={12} />{short ? sportShort(name) : name}</span>;
}

/* ── Stepper chuẩn: vòng số + đường nối + trạng thái hoàn thành ────────── */
export function Stepper({ steps, current, error }: { steps: string[]; current: number; error?: boolean }) {
  return (
    <ol className="stepper" aria-label="Các bước">
      {steps.map((label, i) => {
        const state = i < current ? 'done' : i === current ? (error ? 'error' : 'current') : 'todo';
        return (
          <li key={label} className={`st-${state}`} aria-current={i === current ? 'step' : undefined}>
            <span className="st-dot">{state === 'done' ? <Check size={14} aria-hidden="true" /> : i + 1}</span>
            <span className="st-label">{label}</span>
          </li>
        );
      })}
    </ol>
  );
}

/* ── Điểm đánh giá dạng sao ────────────────────────────────────────────── */
export function Stars({ value, max = 5 }: { value: number; max?: number }) {
  return (
    <span className="stars" role="img" aria-label={`Điểm ${value}/${max}`}>
      {Array.from({ length: max }, (_, i) => <Star key={i} size={14} aria-hidden="true" className={i < Math.round(value) ? 'on' : ''} />)}
      <b>{value}/{max}</b>
    </span>
  );
}

/* ── Mã có nút sao chép ────────────────────────────────────────────────── */
export function CopyText({ value, label = 'mã' }: { value: string; label?: string }) {
  const copy = useCopy();
  return (
    <span className="copy-text">
      <code>{value}</code>
      <button type="button" className="ct-btn" aria-label={`Sao chép ${label} ${value}`} title="Sao chép" onClick={() => copy(value, `Đã chép ${label}`)}>
        <Copy size={13} aria-hidden="true" />
      </button>
    </span>
  );
}
