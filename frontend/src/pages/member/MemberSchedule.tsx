import { useMemo, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { BarChart3, CalendarCheck2, CalendarX2, ChevronLeft, ChevronRight, Clock, Dumbbell, Info, MapPin, User, X } from 'lucide-react';
import { bookingsApi, catalogApi, coachApi, membershipApi } from '../../api/endpoints';
import { ApiError } from '../../api/client';
import type { Booking, ClassSession, Subscription } from '../../api/types';
import { CancelBookingDialog, MemberBookDialog, isBookable } from '../../components/BookingDialogs';
import { WorkoutDayList } from '../../components/WorkoutSchedule';
import { Dialog, ErrorBox, Skeleton } from '../../components/ui';
import { EmptyState, PageHeader, SportIcon, SportTag, StateBadge, bookingState, sportKey, sportShort } from '../../components/kit';
import { addDays, dmy, dow, dowLong, hm, levelLabel, parseDateOnly, startOfWeek, toDateOnly } from '../../lib/format';

const minutes = (s: { startTime: string; endTime: string }) => Math.round((+new Date(s.endTime) - +new Date(s.startTime)) / 60000);

/** Nhãn trình độ của lớp, giống bên quản trị lớp học (Cơ bản / Trung cấp / Nâng cao / Mọi trình độ). */
function LevelBadge({ level }: { level?: string }) {
  if (!level) return null;
  return <span className="badge badge-neutral" title="Trình độ của lớp">{levelLabel[level] ?? level}</span>;
}

export default function MemberSchedule() {
  const [params, setParams] = useSearchParams();
  const coachId = Number(params.get('coach')) || undefined;

  const sub = useQuery({ queryKey: ['my-subscription'], queryFn: membershipApi.mySubscription, retry: false });
  const mine = useQuery({ queryKey: ['my-bookings'], queryFn: () => bookingsApi.mine() });
  const sports = useQuery({ queryKey: ['sports'], queryFn: catalogApi.sports, staleTime: 10 * 60_000 });

  // ?date=YYYY-MM-DD (từ dải 7 ngày ở Tổng quan) mở đúng tuần + ngày đó.
  const dateParam = params.get('date');
  const initialDay = dateParam && /^\d{4}-\d{2}-\d{2}$/.test(dateParam) ? parseDateOnly(dateParam) : new Date();
  const [weekStart, setWeekStart] = useState(() => startOfWeek(initialDay));
  const [sportId, setSportId] = useState<number | undefined>();
  const [day, setDay] = useState<string | null>(() => toDateOnly(initialDay));
  const [booking, setBooking] = useState<ClassSession>();
  const [cancelling, setCancelling] = useState<Booking>();
  const [detail, setDetail] = useState<ClassSession>();

  const sessions = useQuery({
    queryKey: ['sessions', toDateOnly(weekStart), sportId, coachId],
    queryFn: () => catalogApi.sessions({ fromDate: weekStart.toISOString(), toDate: addDays(weekStart, 7).toISOString(), sportId, coachId }),
  });

  const scheduleFrom = toDateOnly(new Date());
  const scheduleTo = toDateOnly(addDays(new Date(), 30));
  const planSchedule = useQuery({
    queryKey: ['my-workout-schedule', scheduleFrom, scheduleTo],
    queryFn: () => coachApi.myWorkoutSchedule(scheduleFrom, scheduleTo),
  });

  const noSub = sub.error instanceof ApiError && (sub.error.code === 'NO_ACTIVE_SUBSCRIPTION' || sub.error.status === 404);
  const now = Date.now();
  const today = toDateOnly(new Date());
  const isThisWeek = toDateOnly(weekStart) === toDateOnly(startOfWeek(new Date()));

  // sessionId → lượt đặt còn hiệu lực (bỏ qua lượt đã huỷ để còn đặt lại được)
  const bySession = useMemo(() => {
    const m = new Map<number, Booking>();
    (mine.data?.items ?? []).forEach((b) => { if (b.status !== 'CANCELLED' && !m.has(b.sessionId)) m.set(b.sessionId, b); });
    return m;
  }, [mine.data]);

  // Chỉ buổi SẮP TỚI đã đặt — lịch sử (buổi đã qua) nằm ở trang Tiến độ tập.
  const upcoming = useMemo(() => (mine.data?.items ?? [])
    .filter((b) => b.status === 'BOOKED' && new Date(b.sessionStartTime).getTime() > now)
    .sort((a, b) => a.sessionStartTime.localeCompare(b.sessionStartTime)), [mine.data, now]);

  const days = useMemo(() => Array.from({ length: 7 }, (_, i) => addDays(weekStart, i)), [weekStart]);
  const byDay = useMemo(() => {
    const m = new Map<string, ClassSession[]>();
    [...(sessions.data?.items ?? [])].sort((a, b) => a.startTime.localeCompare(b.startTime))
      .forEach((s) => { const k = toDateOnly(new Date(s.startTime)); m.set(k, [...(m.get(k) ?? []), s]); });
    return m;
  }, [sessions.data]);
  const dayInWeek = day && days.some((d) => toDateOnly(d) === day) ? day : null;
  const visible = dayInWeek ? [[dayInWeek, byDay.get(dayInWeek) ?? []] as const] : [...byDay.entries()];
  const coachName = coachId ? sessions.data?.items[0]?.coachName : undefined;

  const goWeek = (delta: number | 'now') => {
    const next = delta === 'now' ? startOfWeek(new Date()) : addDays(weekStart, delta * 7);
    setWeekStart(next);
    setDay(delta === 'now' ? today : null);
  };

  const ctx: RowCtx = { now, noSub, sub: sub.data, bySession, onBook: setBooking, onCancel: setCancelling, onOpen: setDetail };

  return (
    <main className="page">
      <PageHeader title="Lịch lớp" description="Chọn buổi học và đặt chỗ. Số chỗ trống cập nhật theo thời gian thực." />

      {noSub && (
        <div className="alert alert-warn" role="status">
          <Info size={18} aria-hidden="true" style={{ flex: 'none', marginTop: 1 }} />
          <span style={{ flex: 1 }}>Bạn cần một gói tập đang hoạt động để đặt chỗ.</span>
          <Link to="/app/plans" className="btn btn-sm btn-primary">Chọn gói tập</Link>
        </div>
      )}

      {upcoming.length > 0 && (
        <section aria-labelledby="sap-toi" className="upnext">
          <h2 id="sap-toi" className="upnext-title"><CalendarCheck2 size={16} aria-hidden="true" /> Buổi sắp tới của bạn <span>{upcoming.length}</span></h2>
          <div className="upnext-list">
            {upcoming.slice(0, 6).map((b) => (
              <div key={b.bookingId} className={`upnext-item sp-${sportKey(b.sportName ?? b.className)}`}>
                <div className="un-date"><span>{dow(b.sessionStartTime)}</span><b>{new Date(b.sessionStartTime).getDate()}</b></div>
                <div className="un-main">
                  <strong>{b.className}</strong>
                  <span className="mono">{hm(b.sessionStartTime)}–{hm(b.sessionEndTime)} · {b.roomName}</span>
                </div>
                <button type="button" className="btn btn-sm btn-text" onClick={() => setCancelling(b)} aria-label={`Huỷ chỗ ${b.className} ${dmy(b.sessionStartTime)}`}>Huỷ</button>
              </div>
            ))}
          </div>
        </section>
      )}

      <section className="card sched" aria-labelledby="lich-tuan">
        <h2 id="lich-tuan" className="sr-only">Lịch lớp theo tuần</h2>
        <div className="sched-toolbar">
          <div className="week-nav" role="group" aria-label="Chọn tuần">
            <button type="button" className="icon-btn" aria-label="Tuần trước" onClick={() => goWeek(-1)}><ChevronLeft size={18} /></button>
            <button type="button" className="wn-label" onClick={() => goWeek('now')} aria-label="Về tuần này" aria-current={isThisWeek ? 'date' : undefined}>
              <b>{isThisWeek ? 'Tuần này' : `Tuần ${dmy(weekStart).slice(0, 5)}`}</b>
              <span className="mono">{dmy(weekStart).slice(0, 5)} – {dmy(addDays(weekStart, 6)).slice(0, 5)}</span>
            </button>
            <button type="button" className="icon-btn" aria-label="Tuần sau" onClick={() => goWeek(1)}><ChevronRight size={18} /></button>
          </div>
          <div className="sport-chips" role="group" aria-label="Lọc bộ môn">
            <button type="button" className="chip" aria-pressed={!sportId} onClick={() => setSportId(undefined)}>Tất cả</button>
            {sports.data?.filter((s) => s.isActive).map((s) => (
              <button key={s.sportId} type="button" className={`chip chip-sport sp-${sportKey(s.code || s.name)}`} aria-pressed={sportId === s.sportId}
                onClick={() => setSportId(sportId === s.sportId ? undefined : s.sportId)}>
                <SportIcon name={s.code || s.name} /> {sportShort(s.name)}
              </button>
            ))}
          </div>
        </div>

        {coachId && (
          <div className="filter-pill">
            Đang xem lịch dạy của <strong>{coachName ?? `HLV #${coachId}`}</strong>
            <button type="button" className="ct-btn" aria-label="Bỏ lọc huấn luyện viên" onClick={() => { params.delete('coach'); setParams(params, { replace: true }); }}><X size={14} /></button>
          </div>
        )}

        <div className="day-strip" role="group" aria-label="Chọn ngày">
          <button type="button" className="ds-all" aria-pressed={!dayInWeek} onClick={() => setDay(null)}>Cả tuần</button>
          {days.map((d) => {
            const k = toDateOnly(d);
            const n = byDay.get(k)?.length ?? 0;
            const booked = (byDay.get(k) ?? []).some((s) => bySession.get(s.sessionId)?.status === 'BOOKED');
            return (
              <button key={k} type="button" className={`ds-day${k === today ? ' today' : ''}`} aria-pressed={dayInWeek === k}
                onClick={() => setDay(dayInWeek === k ? null : k)} aria-label={`${dowLong(d)} ${dmy(d)}: ${n} lớp${booked ? ', có buổi bạn đã đặt' : ''}`}>
                <span className="dw">{k === today ? 'Hôm nay' : dow(d)}</span>
                <b className="dn">{d.getDate()}</b>
                <span className="dc">{sessions.isLoading ? '…' : n ? `${n} lớp` : '—'}{booked && <i className="dot" aria-hidden="true" />}</span>
              </button>
            );
          })}
        </div>

        <details className="policy">
          <summary><Info size={14} aria-hidden="true" /> Mỗi buổi trừ 1 lượt của gói giới hạn buổi · huỷ trước giờ học được hoàn lượt. <span>Chi tiết</span></summary>
          <p>Nếu bạn có nhiều gói, hệ thống dùng gói còn hiệu lực vào ngày học và hết hạn sớm nhất. Huỷ sau giờ bắt đầu sẽ không được hoàn lượt.</p>
        </details>

        <div className="sched-list" aria-live="polite">
          {sessions.isLoading ? <div className="stack"><Skeleton h={72} /><Skeleton h={72} /><Skeleton h={72} /></div>
            : sessions.isError ? <ErrorBox error={sessions.error} onRetry={() => sessions.refetch()} />
            : visible.every(([, list]) => list.length === 0) ? (
              <EmptyState icon={CalendarX2} title={dayInWeek ? 'Không có lớp trong ngày này' : 'Không có lớp nào trong tuần này'}
                text="Thử chọn ngày khác, bộ môn khác hoặc xem tuần sau."
                action={dayInWeek
                  ? <button type="button" className="btn btn-sm btn-secondary" onClick={() => setDay(null)}>Xem cả tuần</button>
                  : <button type="button" className="btn btn-sm btn-secondary" onClick={() => goWeek(1)}>Xem tuần sau <ChevronRight size={16} aria-hidden="true" /></button>} />
            )
            : visible.map(([k, list]) => list.length > 0 && (
              <div key={k} className="sched-day">
                {!dayInWeek && <h3 className="sd-head">{k === today ? 'Hôm nay · ' : ''}{dowLong(parseDateOnly(k))}, {dmy(parseDateOnly(k))}</h3>}
                {list.map((s) => <SessionRow key={s.sessionId} s={s} ctx={ctx} />)}
              </div>
            ))}
        </div>
      </section>

      {!!planSchedule.data?.length && (
        <section className="card" aria-labelledby="plan-schedule">
          <details className="plan-fold">
            <summary>
              <span className="row" style={{ ['--gap' as string]: '8px' }}><Dumbbell size={16} aria-hidden="true" /> <strong id="plan-schedule">Lịch tập theo giáo án</strong> <span className="muted small">30 ngày tới · {planSchedule.data.length} ngày</span></span>
              <span className="small" style={{ color: 'var(--primary-hover)' }}>Xem</span>
            </summary>
            <div style={{ marginTop: 16 }}><WorkoutDayList days={planSchedule.data} emptyText="Chưa có bài tập nào trong 30 ngày tới." /></div>
          </details>
        </section>
      )}

      <SessionDetailDialog s={detail} ctx={ctx} onClose={() => setDetail(undefined)} />
      <MemberBookDialog session={booking} onClose={() => setBooking(undefined)} />
      <CancelBookingDialog booking={cancelling} onClose={() => setCancelling(undefined)} />
    </main>
  );
}

type RowCtx = {
  now: number; noSub: boolean; sub?: Subscription; bySession: Map<number, Booking>;
  onBook: (s: ClassSession) => void; onCancel: (b: Booking) => void; onOpen: (s: ClassSession) => void;
};

/** Trạng thái nút đặt chỗ: đã đặt (kèm huỷ) · hết chỗ · đã qua · ngoài hạn gói · cần gói · đặt được. */
function actionFor(s: ClassSession, ctx: RowCtx) {
  const b = ctx.bySession.get(s.sessionId);
  const started = new Date(s.startTime).getTime() <= ctx.now;
  if (b) return b.status === 'BOOKED' && !started ? { kind: 'booked' as const, b } : { kind: 'state' as const, b };
  if (s.status === 'CANCELLED') return { kind: 'cancelled' as const };
  if (started) return { kind: 'past' as const };
  if (s.availableSlots <= 0) return { kind: 'full' as const };
  if (ctx.noSub) return { kind: 'blocked' as const, reason: 'Cần có gói tập đang hoạt động để đặt chỗ' };
  if (ctx.sub && toDateOnly(new Date(s.startTime)) > ctx.sub.endDate.slice(0, 10)) {
    return { kind: 'outside' as const, reason: `Gói hiện tại hết hạn ${dmy(ctx.sub.endDate)}` };
  }
  return isBookable(s, ctx.now) ? { kind: 'open' as const } : { kind: 'full' as const };
}

function SessionAction({ s, ctx, big }: { s: ClassSession; ctx: RowCtx; big?: boolean }) {
  const a = actionFor(s, ctx);
  const size = big ? '' : ' btn-sm';
  switch (a.kind) {
    case 'booked': return (
      <div className="sr-act-group">
        <StateBadge state="upcoming" label="Đã đặt" />
        <button type="button" className={`btn btn-text${size}`} onClick={() => ctx.onCancel(a.b)}>Huỷ</button>
      </div>
    );
    case 'state': return <StateBadge state={bookingState(a.b, ctx.now)} />;
    case 'cancelled': return <StateBadge state="cancelled" label="Lớp đã huỷ" />;
    case 'past': return <span className="sr-muted">Đã qua</span>;
    case 'full': return <button type="button" className={`btn btn-secondary${size}`} disabled>Hết chỗ</button>;
    case 'blocked':
    case 'outside': return (
      <span className="sr-blocked" title={a.reason}>
        <button type="button" className={`btn btn-secondary${size}`} disabled aria-describedby={`why-${s.sessionId}`}>
          {a.kind === 'outside' ? 'Ngoài hạn gói' : 'Đặt chỗ'}
        </button>
        <span id={`why-${s.sessionId}`} className="sr-only">{a.reason}</span>
      </span>
    );
    default: return <button type="button" className={`btn ${big ? 'btn-primary' : 'btn-outline btn-sm'}`} onClick={() => ctx.onBook(s)}>Đặt chỗ</button>;
  }
}

function Capacity({ s }: { s: ClassSession }) {
  if (s.status === 'CANCELLED') return null;
  const left = Math.max(0, s.availableSlots);
  const pctFilled = s.maxCapacity ? Math.min(100, Math.round((s.enrolledCount / s.maxCapacity) * 100)) : 0;
  const low = left > 0 && s.maxCapacity > 0 && left / s.maxCapacity < 0.2;
  return (
    <div className={`sr-cap${low ? ' low' : ''}${left === 0 ? ' full' : ''}`}>
      <span>{left === 0 ? 'Hết chỗ' : `${left} chỗ trống`}</span>
      <div className="bar" role="img" aria-label={`Đã đặt ${s.enrolledCount} trên ${s.maxCapacity} chỗ`}><span style={{ width: `${pctFilled}%` }} /></div>
    </div>
  );
}

function SessionRow({ s, ctx }: { s: ClassSession; ctx: RowCtx }) {
  const cancelled = s.status === 'CANCELLED';
  return (
    <div className={`srow sp-${sportKey(s.sportName)}${cancelled ? ' is-cancelled' : ''}`}>
      <div className="sr-time"><b className="mono">{hm(s.startTime)}</b><span>{minutes(s)} phút</span></div>
      <div className="sr-main">
        <div className="sr-title">
          <button type="button" className="sr-name" onClick={() => ctx.onOpen(s)} aria-haspopup="dialog">{s.className}</button>
          <SportTag name={s.sportName} />
          <LevelBadge level={s.classLevel} />
        </div>
        <div className="sr-meta">
          <span><User size={13} aria-hidden="true" /> {s.coachName}</span>
          <span><MapPin size={13} aria-hidden="true" /> {s.roomName}</span>
        </div>
      </div>
      <Capacity s={s} />
      <div className="sr-act"><SessionAction s={s} ctx={ctx} /></div>
    </div>
  );
}

function SessionDetailDialog({ s, ctx, onClose }: { s?: ClassSession; ctx: RowCtx; onClose: () => void }) {
  const wrapped: RowCtx = { ...ctx, onBook: (x) => { onClose(); ctx.onBook(x); }, onCancel: (b) => { onClose(); ctx.onCancel(b); } };
  return (
    <Dialog open={!!s} onClose={onClose} title={s?.className ?? 'Chi tiết lớp'}
      actions={s && <><button type="button" className="btn btn-secondary" onClick={onClose}>Đóng</button><SessionAction s={s} ctx={wrapped} big /></>}>
      {s && (
        <div className="stack" style={{ ['--gap' as string]: '16px' }}>
          <div className="row" style={{ ['--gap' as string]: '8px' }}><SportTag name={s.sportName} short={false} /><LevelBadge level={s.classLevel} /></div>
          <dl className="detail-dl">
            <dt><Clock size={14} aria-hidden="true" /> Thời gian</dt><dd>{dowLong(new Date(s.startTime))}, {dmy(s.startTime)} · <span className="mono">{hm(s.startTime)}–{hm(s.endTime)}</span> ({minutes(s)} phút)</dd>
            {s.classLevel && <><dt><BarChart3 size={14} aria-hidden="true" /> Trình độ</dt><dd>{levelLabel[s.classLevel] ?? s.classLevel}</dd></>}
            <dt><User size={14} aria-hidden="true" /> Huấn luyện viên</dt><dd>{s.coachName}</dd>
            <dt><MapPin size={14} aria-hidden="true" /> Phòng</dt><dd>{s.roomName}</dd>
            <dt><CalendarCheck2 size={14} aria-hidden="true" /> Chỗ</dt><dd><Capacity s={s} /></dd>
          </dl>
          {s.notes && <p className="small" style={{ margin: 0, color: 'var(--ink-2)' }}>{s.notes}</p>}
          <p className="hint" style={{ margin: 0 }}>Đặt chỗ trừ 1 lượt với gói giới hạn buổi. Huỷ trước giờ học được hoàn lượt.</p>
        </div>
      )}
    </Dialog>
  );
}
