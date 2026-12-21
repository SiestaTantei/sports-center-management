import { useEffect, useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { AlertCircle, ArrowRight, CalendarDays, Clock, LayoutGrid, MapPin, QrCode, Snowflake, UserRound } from 'lucide-react';
import { bookingsApi, catalogApi, membershipApi, paymentsApi } from '../../api/endpoints';
import { ApiError } from '../../api/client';
import type { Booking, ClassSession, Subscription } from '../../api/types';
import { useAuth } from '../../auth/authStore';
import { MemberBookDialog, isBookable } from '../../components/BookingDialogs';
import { ErrorBox, Skeleton } from '../../components/ui';
import { EmptyState, SectionHead, SportTag, StateBadge, paymentState, sportKey } from '../../components/kit';
import { RoleHero } from '../../components/RoleHero';
import { currentEndsSoon, packageStack, type PackageStack } from '../../lib/packageStack';
import { addDays, daysBetween, dmy, dow, dowLong, firstName, hm, parseDateOnly, startOfDay, toDateOnly, vnd } from '../../lib/format';

/** "2 ngày 3 giờ" / "3 giờ 15 phút" / "15 phút" — cập nhật mỗi phút. */
function useStartsIn(target: string) {
  const calc = () => Math.max(0, Math.round((+new Date(target) - Date.now()) / 60000));
  const [mins, setMins] = useState(calc);
  useEffect(() => { const t = setInterval(() => setMins(calc()), 30_000); return () => clearInterval(t); });
  const d = Math.floor(mins / 1440), h = Math.floor((mins % 1440) / 60), m = mins % 60;
  return d ? `${d} ngày ${h} giờ` : h ? `${h} giờ ${m} phút` : `${m} phút`;
}

const dayLabel = (d: Date, now: Date) => {
  const n = daysBetween(now, d);
  return n === 0 ? 'Hôm nay' : n === 1 ? 'Ngày mai' : dowLong(d);
};

export default function MemberHome() {
  const auth = useAuth()!;
  const [now] = useState(() => new Date());
  const sub = useQuery({ queryKey: ['my-subscription'], queryFn: membershipApi.mySubscription, retry: false });
  const plans = useQuery({ queryKey: ['plans'], queryFn: membershipApi.plans, staleTime: 5 * 60_000 });
  const summary = useQuery({ queryKey: ['my-package-summary'], queryFn: membershipApi.myPackageSummary });
  const payments = useQuery({ queryKey: ['my-payments'], queryFn: () => paymentsApi.mine(1, 5) });
  const week = useQuery({
    queryKey: ['upcoming-sessions'],
    queryFn: () => catalogApi.sessions({ fromDate: now.toISOString(), toDate: addDays(startOfDay(now), 7).toISOString(), status: 'SCHEDULED', pageSize: 60 }),
  });
  const mine = useQuery({ queryKey: ['my-bookings'], queryFn: () => bookingsApi.mine() });
  const [booking, setBooking] = useState<ClassSession>();

  const bookings = mine.data?.items ?? [];
  const bookedIds = useMemo(() => new Set(bookings.filter((b) => b.status === 'BOOKED').map((b) => b.sessionId)), [bookings]);
  const upcomingBooked = bookings
    .filter((b) => b.status === 'BOOKED' && new Date(b.sessionStartTime) > now)
    .sort((a, b) => a.sessionStartTime.localeCompare(b.sessionStartTime));
  const next = upcomingBooked[0];

  const pending = payments.data?.items.find((p) => p.status === 'PENDING');
  // Backend trả 400 NO_ACTIVE_SUBSCRIPTION khi chưa có gói ⇒ lời mời mua gói, không phải lỗi.
  const noSub = sub.error instanceof ApiError && (sub.error.code === 'NO_ACTIVE_SUBSCRIPTION' || sub.error.status === 404);
  const s = sub.data;
  const frozen = s?.status === 'FROZEN';
  // Đã mua nhiều gói (gia hạn trước) ⇒ hiển thị số cộng dồn: ngày tới hạn cuối, tổng buổi mọi gói.
  const stack = packageStack(summary.data, now);
  const daysLeft = stack ? stack.daysLeft : s ? Math.max(0, daysBetween(now, parseDateOnly(s.endDate)) + 1) : 0;
  const expiring = !!s && !frozen && daysLeft <= 7;
  const classesLeft = stack ? stack.totalLeft : s?.remainingClasses ?? null;
  const totalClasses = s ? plans.data?.find((p) => p.planId === s.planId)?.maxClasses ?? null : null;
  // Chỉ đếm buổi có điểm danh trong kỳ của gói hiện tại (không cộng dồn các gói cũ).
  const attended = s ? bookings.filter((b) => b.status === 'ATTENDED'
    && toDateOnly(new Date(b.sessionStartTime)) >= s.startDate.slice(0, 10)
    && toDateOnly(new Date(b.sessionStartTime)) <= s.endDate.slice(0, 10)).length : 0;

  // Một nút chính (primary) duy nhất trên màn: thanh toán dở → mua gói → gia hạn khi sắp hết hạn.
  const primary: 'pay' | 'plan' | 'renew' | null = pending ? 'pay' : noSub ? 'plan' : expiring ? 'renew' : null;

  const suggestions = (week.data?.items ?? [])
    .filter((x) => isBookable(x) && !bookedIds.has(x.sessionId))
    .sort((a, b) => a.startTime.localeCompare(b.startTime))
    .slice(0, 3);

  return (
    <main className="page home">
      <RoleHero
        eyebrow={`${dowLong(now)}, ${dmy(now)}`}
        title={`Chào ${firstName(auth.user.fullName)}`}
        subtitle="Sẵn sàng cho buổi tập hôm nay? Đặt lớp, xem gói và thanh toán ngay."
        badges={[
          s ? `Gói ${stack?.label ?? s.planName}` : 'Chưa có gói',
          s ? `Còn ${daysLeft} ngày` : 'Chọn gói để bắt đầu',
          ...(s ? [classesLeft == null ? 'Không giới hạn buổi' : `${classesLeft} buổi còn lại`] : []),
          `${upcomingBooked.length} buổi đã đặt`,
        ]}
        actions={
          <>
            <Link to="/app/schedule" className="btn btn-primary"><CalendarDays size={17} aria-hidden="true" /> Đặt lớp</Link>
            <Link to="/app/plans" className="btn btn-outline"><LayoutGrid size={17} aria-hidden="true" /> Gói tập</Link>
            <Link to="/app/payments" className="btn btn-outline"><QrCode size={17} aria-hidden="true" /> Lịch sử mua hàng</Link>
            <Link to="/app/progress" className="btn btn-outline"><UserRound size={17} aria-hidden="true" /> Tiến độ</Link>
          </>
        }
      />

      {pending && (
        <div className="home-alert" role="status">
          <span className="ha-ic"><AlertCircle size={20} aria-hidden="true" /></span>
          <div className="ha-tx">
            <strong>Đơn {pending.planName} đang chờ thanh toán</strong>
            <span>{vnd(pending.amount)} · tạo lúc {hm(pending.createdAt)} {dmy(pending.createdAt)}</span>
          </div>
          <Link to="/app/plans" className="btn btn-primary"><QrCode size={18} aria-hidden="true" /> Tiếp tục thanh toán</Link>
        </div>
      )}

      {noSub ? (
        <section className="card home-start" aria-labelledby="home-start-t">
          <span className="hs-ic"><LayoutGrid size={22} aria-hidden="true" /></span>
          <div className="hs-tx">
            <h2 id="home-start-t" className="card-title">Chọn gói tập để bắt đầu</h2>
            <p className="muted small">Bạn chưa có gói đang hoạt động. Sau khi thanh toán (QR hoặc tại quầy), bạn có thể đặt lớp ngay.</p>
          </div>
          <Link to="/app/plans" className={`btn ${primary === 'plan' ? 'btn-primary' : 'btn-secondary'}`}>Xem các gói tập</Link>
        </section>
      ) : (
      <div className="home-top">
        {/* Buổi tập kế tiếp — hoặc gợi ý đặt nhanh */}
        <section className="card card-dark home-next" aria-labelledby="home-next-t">
          {mine.isLoading ? <div className="stack"><Skeleton h={18} w="40%" /><Skeleton h={28} w="70%" /><Skeleton h={60} /></div>
            : mine.isError ? <ErrorBox error={mine.error} onRetry={() => mine.refetch()} />
            : next ? <NextSession b={next} now={now} more={upcomingBooked.length - 1} />
            : <Suggestions list={suggestions} loading={week.isLoading} frozen={frozen} onBook={setBooking} />}
        </section>

        {/* Gói hiện tại — gom ngày còn lại, buổi còn lại, đã tham gia */}
        <section className="card home-plan" aria-labelledby="home-plan-t">
          {sub.isLoading ? <div className="stack"><Skeleton h={18} w="40%" /><Skeleton h={96} /><Skeleton h={44} /></div>
            : sub.isError ? <ErrorBox error={sub.error} onRetry={() => sub.refetch()} />
            : s && <PlanCard s={s} daysLeft={daysLeft} frozen={frozen} expiring={expiring} total={totalClasses}
                attended={mine.isLoading ? null : attended} primary={primary === 'renew'} now={now} stack={stack} />}
        </section>
      </div>
      )}

      <WeekStrip now={now} sessions={week.data?.items} loading={week.isLoading} bookedIds={bookedIds} />

      <section aria-labelledby="home-pay">
        <SectionHead id="home-pay" title="Lịch sử mua hàng gần đây"
          action={<Link to="/app/payments" className="link-more">Xem tất cả <ArrowRight size={16} aria-hidden="true" /></Link>} />
        <div className="card home-pays">
          {payments.isLoading ? <div className="stack" style={{ padding: 16 }}><Skeleton h={40} /><Skeleton h={40} /></div>
            : payments.isError ? <div style={{ padding: 16 }}><ErrorBox error={payments.error} onRetry={() => payments.refetch()} /></div>
            : !payments.data?.items.length ? <EmptyState compact title="Chưa có giao dịch" text="Hoá đơn sẽ xuất hiện ở đây sau khi bạn mua gói." />
            : payments.data.items.slice(0, 3).map((p) => (
              <div key={p.paymentId} className="hp-row">
                <div className="hp-main"><b>{p.planName}</b><span>{dmy(p.paidAt ?? p.createdAt)}</span></div>
                <StateBadge state={paymentState(p.status)} />
                <span className="hp-amt">{vnd(p.amount)}</span>
              </div>
            ))}
        </div>
      </section>

      <MemberBookDialog session={booking} onClose={() => setBooking(undefined)} />
    </main>
  );
}

function NextSession({ b, now, more }: { b: Booking; now: Date; more: number }) {
  const start = new Date(b.sessionStartTime);
  const startsIn = useStartsIn(b.sessionStartTime);
  return (
    <>
      <div className="hn-head">
        <h2 id="home-next-t" className="card-title">Buổi tập kế tiếp</h2>
        <span className="hn-in"><Clock size={14} aria-hidden="true" /> Bắt đầu sau {startsIn}</span>
      </div>
      <div className={`hn-body sp-${sportKey(b.sportName ?? b.className)}`}>
        <div className="hn-date"><span>{dow(start)}</span><b>{start.getDate()}</b></div>
        <div className="hn-main">
          <strong>{b.className}</strong>
          <span className="hn-meta"><CalendarDays size={15} aria-hidden="true" /> {dayLabel(start, now)}, {hm(b.sessionStartTime)} – {hm(b.sessionEndTime)}</span>
          <span className="hn-meta"><UserRound size={15} aria-hidden="true" /> HLV {b.coachName}</span>
          <span className="hn-meta"><MapPin size={15} aria-hidden="true" /> {b.roomName}</span>
        </div>
      </div>
      <div className="hn-foot">
        <span className="muted small">{more > 0 ? `Bạn còn ${more} buổi đã đặt khác.` : 'Đây là buổi duy nhất bạn đã đặt.'}</span>
        <Link to="/app/schedule" className="btn btn-on-dark btn-sm">Xem lịch lớp</Link>
      </div>
    </>
  );
}

function Suggestions({ list, loading, frozen, onBook }: {
  list: ClassSession[]; loading: boolean; frozen: boolean; onBook: (s: ClassSession) => void;
}) {
  const head = (
    <div className="hn-head">
      <h2 id="home-next-t" className="card-title">Bạn chưa đặt buổi nào</h2>
      <Link to="/app/schedule" className="link-more">Xem lịch lớp <ArrowRight size={16} aria-hidden="true" /></Link>
    </div>
  );
  if (frozen) {
    return (
      <>
        {head}
        <EmptyState compact icon={Snowflake} title="Gói đang tạm dừng" text="Bạn có thể đặt lớp lại khi gói được mở." />
      </>
    );
  }
  return (
    <>
      {head}
      <p className="muted small" style={{ margin: '-4px 0 0' }}>Gợi ý các lớp còn chỗ gần nhất:</p>
      {loading ? <div className="stack"><Skeleton h={56} /><Skeleton h={56} /><Skeleton h={56} /></div>
        : !list.length ? <EmptyState compact title="Tuần này chưa có lớp còn chỗ" text="Xem lịch tuần sau để đặt trước." />
        : (
          <ul className="hs-list">
            {list.map((x) => {
              const d = new Date(x.startTime);
              return (
                <li key={x.sessionId} className={`hs-item sp-${sportKey(x.sportName)}`}>
                  <div className="hs-when"><b>{hm(x.startTime)}</b><span>{dow(d)} {d.getDate()}/{d.getMonth() + 1}</span></div>
                  <div className="hs-main">
                    <strong>{x.className}</strong>
                    <span><SportTag name={x.sportName} /> {x.coachName} · còn {x.availableSlots} chỗ</span>
                  </div>
                  <button type="button" className="btn btn-on-dark btn-sm" onClick={() => onBook(x)}
                    aria-label={`Đặt nhanh ${x.className} ${hm(x.startTime)} ${dowLong(d)}`}>Đặt nhanh</button>
                </li>
              );
            })}
          </ul>
        )}
    </>
  );
}

function PlanCard({ s, daysLeft, frozen, expiring, total, attended, primary, now, stack }: {
  s: Subscription; daysLeft: number; frozen: boolean; expiring: boolean; total: number | null; attended: number | null; primary: boolean; now: Date;
  /** Có từ 2 gói còn dùng được ⇒ số cộng dồn (null = chỉ 1 gói, hiển thị như cũ). */
  stack: PackageStack | null;
}) {
  const start = parseDateOnly(s.startDate);
  const end = parseDateOnly(stack ? stack.validUntil : s.endDate);
  const span = Math.max(1, daysBetween(start, end) + 1);
  const frac = daysBetween(now, start) > 0 ? 1 : Math.min(1, daysLeft / span);
  const R = 34, C = 2 * Math.PI * R;
  const left = stack ? stack.totalLeft : s.remainingClasses ?? null;
  const unlimited = left == null;
  const totalAll = stack ? stack.totalBought : total;
  const warnCurrent = !!stack && currentEndsSoon(stack, now);
  return (
    <>
      <div className="hp-head">
        <div>
          <h2 id="home-plan-t" className="card-title">{stack ? stack.label : s.planName}</h2>
          <span className="muted small">{dmy(start)} – {dmy(end)}</span>
        </div>
        {frozen ? <span className="badge badge-info"><Snowflake size={13} aria-hidden="true" /> Tạm dừng</span>
          : expiring ? <span className="badge badge-warn"><AlertCircle size={13} aria-hidden="true" /> Sắp hết hạn</span>
          : <span className="badge badge-success">Đang hoạt động</span>}
      </div>

      <div className="hp-body">
        <div className={`hp-ring${frozen ? ' frozen' : expiring ? ' warn' : ''}`} role="img" aria-label={`Còn ${daysLeft} ngày trên ${span} ngày`}>
          <svg viewBox="0 0 80 80" aria-hidden="true">
            <circle cx="40" cy="40" r={R} className="bg" />
            <circle cx="40" cy="40" r={R} className="fg" strokeDasharray={C} strokeDashoffset={C * (1 - frac)} />
          </svg>
          <div><b>{daysLeft}</b><span>ngày</span></div>
        </div>
        <dl className="hp-facts">
          <div>
            <dt>{stack ? <>Tổng buổi còn lại <small>({stack.count} gói)</small></> : 'Buổi còn lại'}</dt>
            <dd>{unlimited ? 'Không giới hạn' : <>{left}{totalAll != null && <small> / {totalAll}</small>}</>}</dd>
            {!unlimited && totalAll != null && (
              <div className="bar" role="img" aria-label={`Còn ${left} trên ${totalAll} buổi`}><span style={{ width: `${Math.min(100, (left / Math.max(1, totalAll)) * 100)}%` }} /></div>
            )}
            {stack && (
              <ul className="hp-parts">
                <li className={warnCurrent ? 'warn' : undefined}>
                  Gói hiện tại: <b>{stack.current.remainingClasses ?? 'không giới hạn'}</b>{stack.current.remainingClasses != null && ' buổi'} — dùng trước {dmy(stack.current.endDate)}
                </li>
                {stack.next.map((n) => (
                  <li key={n.subscriptionId}>
                    Gói kế tiếp: <b>{n.remainingClasses ?? 'không giới hạn'}</b>{n.remainingClasses != null && ' buổi'} — từ {dmy(n.startDate)}
                  </li>
                ))}
              </ul>
            )}
          </div>
          <div><dt>Đã tham gia trong gói</dt><dd>{attended == null ? '—' : <>{attended} <small>buổi</small></>}</dd></div>
        </dl>
      </div>

      <div className="hp-foot">
        <span className="muted small">
          {frozen ? (s.frozenUntil ? `Tạm dừng đến ${dmy(s.frozenUntil)}; ngày dừng được cộng bù.` : 'Ngày tạm dừng được cộng bù vào hạn gói.')
            : stack
              ? <>Đã gia hạn trước — tập được đến <b>{dmy(stack.validUntil)}</b>. Hết buổi gói hiện tại thì gói kế tiếp tự kích hoạt khi bạn đặt lớp.</>
              : `Gia hạn sớm không mất ngày: gói mới bắt đầu sau ${dmy(end)}.`}
        </span>
        <Link to="/app/plans" className={`btn btn-sm ${primary ? 'btn-primary' : 'btn-secondary'}`}>{expiring ? 'Gia hạn ngay' : 'Gia hạn'}</Link>
      </div>
    </>
  );
}

function WeekStrip({ now, sessions, loading, bookedIds }: { now: Date; sessions?: ClassSession[]; loading: boolean; bookedIds: Set<number> }) {
  const days = useMemo(() => Array.from({ length: 7 }, (_, i) => addDays(startOfDay(now), i)), [now]);
  const byDay = useMemo(() => days.map((d) => (sessions ?? []).filter((x) => daysBetween(d, new Date(x.startTime)) === 0)), [days, sessions]);
  return (
    <section aria-labelledby="home-week">
      <SectionHead id="home-week" title="7 ngày tới" description="Chọn một ngày để xem lớp và đặt chỗ."
        action={bookedIds.size > 0 ? <span className="home-legend"><i aria-hidden="true" /> Có buổi bạn đã đặt</span> : undefined} />
      <div className="home-week">
        {days.map((d, i) => {
          const list = byDay[i];
          const booked = list.some((x) => bookedIds.has(x.sessionId));
          return (
            <Link key={+d} to={`/app/schedule?date=${toDateOnly(d)}`} className={`hw-day${i === 0 ? ' today' : ''}`}
              aria-label={`${dowLong(d)} ${dmy(d)}: ${list.length} lớp${booked ? ', có buổi bạn đã đặt' : ''}`}>
              <span className="dw">{i === 0 ? 'Hôm nay' : dow(d)}</span>
              <span className="dn">{d.getDate()}</span>
              <span className="dc">{loading ? '…' : list.length ? `${list.length} lớp` : 'Nghỉ'}{booked && <i className="dot" aria-hidden="true" />}</span>
            </Link>
          );
        })}
      </div>
    </section>
  );
}
