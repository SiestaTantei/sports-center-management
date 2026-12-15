import { useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { CalendarCheck2, Dumbbell, Flame, Percent, Star } from 'lucide-react';
import { bookingsApi, coachApi } from '../../api/endpoints';
import type { Booking, SessionResultResponse, WorkoutPlanResponse, WorkoutPlanStatus } from '../../api/types';
import { ErrorBox, Skeleton, SkeletonRows } from '../../components/ui';
import { exerciseMeta, groupExercisesWeekly } from '../../components/WorkoutSchedule';
import { Avatar, EmptyState, PageHeader, SectionHead, SportTag, Stars, StatCard, StateBadge, bookingState, sportKey, sportShort } from '../../components/kit';
import { addDays, dmy, dow, hm, startOfWeek } from '../../lib/format';

const WEEKS = 10;
const PAGE = 8;
const PLAN_STATUS: Record<WorkoutPlanStatus, [string, string]> = {
  DRAFT: ['Nháp', 'neutral'], ACTIVE: ['Đang áp dụng', 'info'], COMPLETED: ['Hoàn thành', 'success'], ARCHIVED: ['Lưu trữ', 'neutral'],
};
const monthKey = (iso: string) => iso.slice(0, 7);
const monthLabel = (k: string) => `Tháng ${Number(k.slice(5, 7))}/${k.slice(0, 4)}`;

export default function MemberProgress() {
  const plans = useQuery({ queryKey: ['member-workout-plans'], queryFn: coachApi.myWorkoutPlans });
  const results = useQuery({ queryKey: ['member-session-results'], queryFn: coachApi.myResults });
  const bookings = useQuery({ queryKey: ['member-booking-history'], queryFn: () => bookingsApi.mine({ pageSize: 100 }) });
  const [now] = useState(() => new Date());

  // Chỉ buổi ĐÃ DIỄN RA — buổi sắp tới nằm ở Lịch lớp / Tổng quan.
  const past = useMemo(() => (bookings.data?.items ?? [])
    .filter((b) => b.status !== 'CANCELLED' && new Date(b.sessionEndTime) < now)
    .sort((a, b) => b.sessionStartTime.localeCompare(a.sessionStartTime)), [bookings.data, now]);
  const attended = past.filter((b) => b.status === 'ATTENDED');
  const absent = past.filter((b) => b.status === 'NO_SHOW').length;
  const unmarked = past.filter((b) => b.status === 'BOOKED').length;

  const thisMonth = attended.filter((b) => monthKey(b.sessionStartTime) === monthKey(now.toISOString())).length;
  const rate = attended.length + absent ? Math.round((attended.length / (attended.length + absent)) * 100) : null;

  const weeks = useMemo(() => {
    const w0 = startOfWeek(now);
    return Array.from({ length: WEEKS }, (_, i) => {
      const from = addDays(w0, (i - WEEKS + 1) * 7);
      const to = addDays(from, 7);
      return { from, count: attended.filter((b) => { const t = new Date(b.sessionStartTime); return t >= from && t < to; }).length };
    });
  }, [attended, now]);
  // Chuỗi tuần liên tiếp có ít nhất 1 buổi (tuần này chưa tập thì tính từ tuần trước).
  const streak = useMemo(() => {
    let i = weeks.length - 1;
    if (weeks[i].count === 0) i--;
    let n = 0;
    for (; i >= 0 && weeks[i].count > 0; i--) n++;
    return n;
  }, [weeks]);

  const scores = (results.data ?? []).map((r) => r.performanceScore).filter((x): x is number => x != null);
  const avg = scores.length ? Math.round((scores.reduce((a, b) => a + b, 0) / scores.length) * 10) / 10 : null;

  const loading = bookings.isLoading;

  return (
    <main className="page">
      <PageHeader title="Tiến độ tập" description="Số buổi đã tham gia, nhận xét từ huấn luyện viên và giáo án của bạn." />

      {bookings.isError ? <ErrorBox error={bookings.error} onRetry={() => bookings.refetch()} /> : (
        <div className="stat-grid">
          {loading ? Array.from({ length: 4 }, (_, i) => <Skeleton key={i} h={108} />) : <>
            <StatCard icon={CalendarCheck2} label="Đã tham gia tháng này" value={thisMonth} unit="buổi" hint={`Tổng cộng ${attended.length} buổi`} />
            <StatCard icon={Percent} tone="success" label="Tỷ lệ tham gia" value={rate == null ? '—' : `${rate}%`}
              hint={unmarked ? `${unmarked} buổi chưa điểm danh, chưa tính` : absent ? `${absent} buổi vắng mặt` : 'Không vắng buổi nào'} />
            <StatCard icon={Flame} tone="accent" label="Chuỗi tuần liên tiếp" value={streak} unit="tuần" hint="Tuần có ít nhất 1 buổi" />
            <StatCard icon={Star} tone="warn" label="Điểm trung bình" value={avg == null ? '—' : avg} unit={avg == null ? undefined : '/ 5'}
              hint={scores.length ? `Từ ${scores.length} buổi được chấm` : 'Chưa có buổi được chấm'} />
          </>}
        </div>
      )}

      <div className="split">
        <section className="card main" aria-labelledby="chart-week">
          <SectionHead id="chart-week" title={<span className="card-title">Số buổi theo tuần</span>} description={`${WEEKS} tuần gần nhất`} />
          {loading ? <Skeleton h={180} /> : <WeekChart weeks={weeks} />}
        </section>
        <section className="card side" aria-labelledby="chart-sport">
          <SectionHead id="chart-sport" title={<span className="card-title">Theo môn</span>} description="Tất cả buổi đã tham gia" />
          {loading ? <SkeletonRows rows={4} /> : <SportBars items={attended} />}
        </section>
      </div>

      <section aria-labelledby="feedback">
        <SectionHead id="feedback" title="Nhận xét từ huấn luyện viên" />
        {results.isLoading ? <div className="fb-grid"><Skeleton h={140} /><Skeleton h={140} /></div>
          : results.isError ? <ErrorBox error={results.error} onRetry={() => results.refetch()} />
          : !results.data?.length ? <div className="card"><EmptyState compact icon={Star} title="Chưa có nhận xét" text="Sau mỗi buổi được chấm điểm, nhận xét của HLV sẽ hiện ở đây." /></div>
          : <Feedback results={results.data} bookings={bookings.data?.items ?? []} />}
      </section>

      <section aria-labelledby="history">
        <History past={past} loading={loading} />
      </section>

      <section aria-labelledby="plans-title">
        <SectionHead id="plans-title" title="Giáo án của tôi" />
        {plans.isLoading ? <SkeletonRows rows={2} />
          : plans.isError ? <ErrorBox error={plans.error} onRetry={() => plans.refetch()} />
          : !plans.data?.length
            ? <div className="card"><EmptyState compact icon={Dumbbell} title="Chưa có giáo án được giao"
                text="Huấn luyện viên sẽ giao giáo án riêng sau khi đánh giá thể trạng."
                action={<Link to="/app/coaches" className="btn btn-secondary btn-sm">Xem huấn luyện viên</Link>} /></div>
            : <div className="stack">{plans.data.map((p) => <PlanCard key={p.planId} p={p} />)}</div>}
      </section>
    </main>
  );
}

/* Cột theo tuần: 1 chuỗi, 1 màu, không legend; nhãn trục thưa, tooltip khi hover/focus, bảng ẩn cho trình đọc màn hình. */
function WeekChart({ weeks }: { weeks: { from: Date; count: number }[] }) {
  const max = Math.max(4, ...weeks.map((w) => w.count));
  const ticks = [0, Math.ceil(max / 2), max];
  const label = (d: Date) => `${d.getDate()}/${d.getMonth() + 1}`;
  if (weeks.every((w) => w.count === 0)) {
    return <EmptyState compact icon={CalendarCheck2} title="Chưa có buổi nào trong 10 tuần qua"
      action={<Link to="/app/schedule" className="btn btn-secondary btn-sm">Đặt lớp</Link>} />;
  }
  return (
    <figure className="wchart">
      <div className="wc-plot" aria-hidden="true">
        <div className="wc-grid">{[...ticks].reverse().map((t) => <span key={t}><i>{t}</i></span>)}</div>
        <div className="wc-bars">
          {weeks.map((w, i) => (
            <div key={+w.from} className={`wc-col${i === weeks.length - 1 ? ' now' : ''}`}>
              <span className="wc-bar" style={{ height: `${(w.count / max) * 100}%` }} />
              <span className="wc-tip">Tuần {label(w.from)}: <b>{w.count} buổi</b></span>
            </div>
          ))}
        </div>
      </div>
      <div className="wc-x" aria-hidden="true">
        {weeks.map((w, i) => <span key={+w.from}>{i === weeks.length - 1 ? 'Tuần này' : i % 3 === 0 ? label(w.from) : ''}</span>)}
      </div>
      <table className="sr-only">
        <caption>Số buổi đã tham gia theo tuần</caption>
        <thead><tr><th>Tuần bắt đầu</th><th>Số buổi</th></tr></thead>
        <tbody>{weeks.map((w) => <tr key={+w.from}><td>{dmy(w.from)}</td><td>{w.count}</td></tr>)}</tbody>
      </table>
    </figure>
  );
}

/* Thanh ngang theo môn: màu theo môn (cố định theo thực thể), nhãn tên + số trực tiếp. */
function SportBars({ items }: { items: Booking[] }) {
  const rows = useMemo(() => {
    const m = new Map<string, number>();
    items.forEach((b) => { const k = b.sportName || 'Khác'; m.set(k, (m.get(k) ?? 0) + 1); });
    return [...m.entries()].sort((a, b) => b[1] - a[1]);
  }, [items]);
  if (!rows.length) return <EmptyState compact title="Chưa có dữ liệu" text="Tham gia buổi đầu tiên để xem phân bố theo môn." />;
  const total = rows.reduce((a, [, n]) => a + n, 0);
  return (
    <ul className="sbars">
      {rows.map(([name, n]) => (
        <li key={name} className={`sp-${sportKey(name)}`}>
          <div className="sb-label"><span>{sportShort(name)}</span><b>{n} <small>buổi · {Math.round((n / total) * 100)}%</small></b></div>
          <div className="sb-track" role="img" aria-label={`${sportShort(name)}: ${n} buổi`}><span style={{ width: `${(n / rows[0][1]) * 100}%` }} /></div>
        </li>
      ))}
    </ul>
  );
}

function Feedback({ results, bookings }: { results: SessionResultResponse[]; bookings: Booking[] }) {
  const bySession = new Map(bookings.map((b) => [b.sessionId, b]));
  const list = [...results].sort((a, b) => (b.sessionStartTime ?? b.createdAt).localeCompare(a.sessionStartTime ?? a.createdAt)).slice(0, 6);
  return (
    <div className="fb-grid">
      {list.map((r) => {
        const b = bySession.get(r.sessionId);
        const when = r.sessionStartTime ?? b?.sessionStartTime;
        return (
          <article key={r.resultId} className="card fb-card">
            <header className="fb-head">
              <div className="fb-class">
                <strong>{b?.className ?? `Buổi #${r.sessionId}`}</strong>
                <span>{when ? `${dow(new Date(when))} ${dmy(when)}` : ''}{b?.sportName ? ' · ' : ''}{b?.sportName && <SportTag name={b.sportName} />}</span>
              </div>
            </header>
            {r.performanceScore != null && <Stars value={r.performanceScore} />}
            {r.coachFeedback ? <blockquote className="fb-quote">{r.coachFeedback}</blockquote> : <p className="muted small" style={{ margin: 0 }}>HLV chưa ghi nhận xét.</p>}
            {r.progressNote && <p className="fb-note"><b>Ghi chú tiến độ:</b> {r.progressNote}</p>}
            {b?.coachName && <footer className="fb-coach"><Avatar name={b.coachName} size={28} /> <span>HLV {b.coachName}</span></footer>}
          </article>
        );
      })}
    </div>
  );
}

function History({ past, loading }: { past: Booking[]; loading: boolean }) {
  const months = useMemo(() => [...new Set(past.map((b) => monthKey(b.sessionStartTime)))], [past]);
  const [month, setMonth] = useState('all');
  const [shown, setShown] = useState(PAGE);
  const list = month === 'all' ? past : past.filter((b) => monthKey(b.sessionStartTime) === month);
  return (
    <>
      <SectionHead id="history" title="Lịch sử tham gia"
        action={months.length > 1 ? (
          <label className="hist-filter"><span className="sr-only">Lọc theo tháng</span>
            <select className="input" value={month} onChange={(e) => { setMonth(e.target.value); setShown(PAGE); }}>
              <option value="all">Tất cả các tháng</option>
              {months.map((m) => <option key={m} value={m}>{monthLabel(m)}</option>)}
            </select>
          </label>
        ) : undefined} />
      <div className="card hist">
        {loading ? <div style={{ padding: 16 }}><SkeletonRows rows={4} /></div>
          : !list.length ? <EmptyState compact icon={CalendarCheck2} title="Chưa có buổi nào đã diễn ra"
              action={<Link to="/app/schedule" className="btn btn-secondary btn-sm">Đặt lớp</Link>} />
          : (
            <ol className="hist-list">
              {list.slice(0, shown).map((b) => {
                const d = new Date(b.sessionStartTime);
                return (
                  <li key={b.bookingId} className={`hist-item sp-${sportKey(b.sportName ?? b.className)}`}>
                    <div className="hi-date"><span>{dow(d)}</span><b>{d.getDate()}/{d.getMonth() + 1}</b></div>
                    <div className="hi-main"><strong>{b.className}</strong><span>{hm(b.sessionStartTime)} · HLV {b.coachName} · {b.roomName}</span></div>
                    <StateBadge state={bookingState(b)} />
                  </li>
                );
              })}
            </ol>
          )}
        {list.length > shown && (
          <div className="hist-more">
            <button type="button" className="btn btn-text" onClick={() => setShown((n) => n + PAGE)}>Xem thêm ({list.length - shown})</button>
          </div>
        )}
      </div>
    </>
  );
}

function PlanCard({ p }: { p: WorkoutPlanResponse }) {
  const [label, tone] = PLAN_STATUS[p.status] ?? [p.status, 'neutral'];
  return (
    <article className="card stack" style={{ ['--gap' as string]: '12px' }}>
      <div className="row-between">
        <div>
          <h3 className="card-title">{p.title}</h3>
          <span className="small muted">
            {p.memberId == null ? 'Giáo án chung của lớp · ' : 'Giáo án riêng · '}
            {p.startDate ? `${dmy(p.startDate)} – ${p.endDate ? dmy(p.endDate) : '…'}` : 'Chưa đặt ngày'}
          </span>
        </div>
        <span className={`badge badge-${tone}`}>{label}</span>
      </div>
      {p.description && <p className="muted" style={{ margin: 0 }}>{p.description}</p>}
      {groupExercisesWeekly(p.exercises).map((g) => (
        <div key={g.key} className="stack" style={{ ['--gap' as string]: '6px' }}>
          <span className="eyebrow">{g.label}</span>
          {g.note && <span className="small" style={{ color: 'var(--warn)' }}>Ghi chú: {g.note}</span>}
          <div className="grid-auto" style={{ ['--min' as string]: '200px', ['--gap' as string]: '8px' }}>
            {g.exercises.map((e, i) => (
              <div key={`${g.label}-${i}`} className="ex-item">
                <strong>{e.exerciseName}</strong>
                <span className="small muted">{exerciseMeta(e) || '—'}</span>
                {e.notes && <span className="small">{e.notes}</span>}
              </div>
            ))}
          </div>
        </div>
      ))}
    </article>
  );
}
