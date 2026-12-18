import { useMemo, useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { ChevronLeft, ChevronRight, ClipboardCheck, MapPin, Users } from 'lucide-react';
import { catalogApi } from '../../api/endpoints';
import type { ClassSession } from '../../api/types';
import { addDays, dmy, dow, hm, sessionStatus, startOfWeek, toDateOnly } from '../../lib/format';
import { Empty, ErrorBox, SkeletonRows, StatusBadge } from '../../components/ui';
import { AttendanceRoster } from '../../components/AttendanceRoster';
import { RoleHero } from '../../components/RoleHero';

export default function CoachSchedule() {
  const [weekStart, setWeekStart] = useState(() => startOfWeek(new Date()));
  const [roster, setRoster] = useState<ClassSession>();
  const q = useQuery({
    queryKey: ['my-schedule', toDateOnly(weekStart)],
    queryFn: () => catalogApi.mySchedule({ fromDate: weekStart.toISOString(), toDate: addDays(weekStart, 7).toISOString() }),
  });
  const days = useMemo(() => Array.from({ length: 7 }, (_, i) => addDays(weekStart, i)), [weekStart]);
  const byDay = useMemo(() => {
    const m = new Map<string, ClassSession[]>();
    (q.data?.items ?? []).forEach((s) => {
      const k = toDateOnly(new Date(s.startTime));
      m.set(k, [...(m.get(k) ?? []), s].sort((a, b) => a.startTime.localeCompare(b.startTime)));
    });
    return m;
  }, [q.data]);

  const now = Date.now();
  // Buổi đang diễn ra hoặc sắp tới gần nhất — chỗ HLV điểm danh nhanh
  const next = (q.data?.items ?? [])
    .filter((s) => s.status !== 'CANCELLED' && s.status !== 'COMPLETED' && new Date(s.endTime).getTime() > now)
    .sort((a, b) => a.startTime.localeCompare(b.startTime))[0];
  const today = toDateOnly(new Date());
  const active = (q.data?.items ?? []).filter((s) => s.status !== 'CANCELLED');
  const items = q.data?.items ?? [];
  const todayCount = items.filter((s) => toDateOnly(new Date(s.startTime)) === today && s.status !== 'CANCELLED').length;
  const totalStudents = items.reduce((a, s) => a + s.enrolledCount, 0);

  return (
    <main className="page">
      <RoleHero
        eyebrow={dmy(new Date())}
        title="Lịch dạy của bạn"
        subtitle={`Tuần ${dmy(weekStart)} – ${dmy(addDays(weekStart, 6))}. Bấm vào buổi để xem học viên & điểm danh.`}
        badges={[`${active.length} buổi trong tuần`, `${todayCount} buổi hôm nay`, `${totalStudents} lượt học viên`]}
        actions={
          <>
            <button type="button" className="btn btn-outline" onClick={() => setWeekStart((w) => addDays(w, -7))}><ChevronLeft size={16} aria-hidden="true" /> Tuần trước</button>
            <button type="button" className="btn btn-outline" onClick={() => setWeekStart(startOfWeek(new Date()))}>Tuần này</button>
            <button type="button" className="btn btn-outline" onClick={() => setWeekStart((w) => addDays(w, 7))}>Tuần sau <ChevronRight size={16} aria-hidden="true" /></button>
          </>
        }
      />

      <div className="grid-auto" style={{ ['--min' as string]: '170px', gap: 12 }}>
        <div className="card kpi"><div className="stack" style={{ ['--gap' as string]: '4px' }}><span className="small strong muted">Buổi trong tuần</span><span className="kpi-value">{active.length}</span><span className="small muted">Tuần đang xem</span></div></div>
        <div className="card kpi"><div className="stack" style={{ ['--gap' as string]: '4px' }}><span className="small strong muted">Buổi hôm nay</span><span className="kpi-value">{todayCount}</span><span className="small muted">{dmy(new Date())}</span></div></div>
        <div className="card kpi"><div className="stack" style={{ ['--gap' as string]: '4px' }}><span className="small strong muted">Lượt học viên</span><span className="kpi-value">{totalStudents}</span><span className="small muted">Đăng ký trong tuần</span></div></div>
        <div className="card kpi"><div className="stack" style={{ ['--gap' as string]: '4px' }}><span className="small strong muted">Buổi kế tiếp</span><span className="kpi-value" style={{ fontSize: 20 }}>{next ? hm(next.startTime) : '—'}</span><span className="small muted">{next ? `${dow(next.startTime)} · ${next.className}` : 'Không có buổi sắp tới'}</span></div></div>
      </div>

      {next && (
        <section className="card card-dark row-between" aria-label="Buổi kế tiếp">
          <div>
            <p className="eyebrow">{new Date(next.startTime).getTime() <= now ? 'Đang diễn ra' : 'Buổi kế tiếp'}</p>
            <h2 style={{ fontSize: 24, fontWeight: 700, marginTop: 4 }}>{next.className}</h2>
            <p className="muted" style={{ margin: '4px 0 0' }}>
              {dow(next.startTime)} {dmy(next.startTime)} · {hm(next.startTime)} – {hm(next.endTime)} · {next.roomName}
            </p>
            {next.notes && <p style={{ margin: '8px 0 0', color: 'var(--lime)' }}>Ghi chú: {next.notes}</p>}
          </div>
          <div className="right">
            <div style={{ fontSize: 32, fontWeight: 700 }}>{next.enrolledCount}<span className="muted" style={{ fontSize: 18 }}>/{next.maxCapacity}</span></div>
            <div className="small muted">học viên đã đặt</div>
            <button type="button" className="btn btn-lime btn-sm" style={{ marginTop: 12 }} onClick={() => setRoster(next)}>
              <ClipboardCheck size={16} aria-hidden="true" /> Điểm danh
            </button>
          </div>
        </section>
      )}

      {q.isLoading ? <SkeletonRows rows={4} /> : q.isError ? <ErrorBox error={q.error} onRetry={() => q.refetch()} /> : (
        <div className="grid-auto" style={{ ['--min' as string]: '150px', gap: 12 }}>
          {days.map((d) => {
            const k = toDateOnly(d);
            const list = byDay.get(k) ?? [];
            return (
              <section key={k} className="card stack" aria-label={`${dow(d)} ${dmy(d)}`}
                style={{ padding: 12, minHeight: 200, ['--gap' as string]: '12px', border: k === today ? '2px solid var(--primary)' : undefined }}>
                <div style={{ paddingBottom: 8, borderBottom: '1px solid var(--line-soft)' }}>
                  <div className="small strong muted">{dow(d)}{k === today && ' · Hôm nay'}</div>
                  <div style={{ fontSize: 20, fontWeight: 700 }}>{dmy(d).slice(0, 5)}</div>
                </div>
                {list.length === 0 ? <span className="small muted">Không có buổi</span> : list.map((s) => {
                  const done = s.status === 'COMPLETED' || s.status === 'CANCELLED';
                  return (
                    <button key={s.sessionId} type="button" className="stack" onClick={() => setRoster(s)}
                      aria-label={`${s.className} ${hm(s.startTime)} – xem học viên và điểm danh`} style={{
                      ['--gap' as string]: '4px', padding: 12, borderRadius: 10, border: 0, textAlign: 'left', font: 'inherit', cursor: 'pointer', width: '100%',
                      background: done ? '#f1f2ef' : 'var(--primary-soft)', color: done ? 'var(--muted)' : 'var(--ink)',
                      outline: next?.sessionId === s.sessionId ? '2px solid var(--forest)' : undefined, outlineOffset: -2,
                    }}>
                      <span className="small strong mono">{hm(s.startTime)} – {hm(s.endTime)}</span>
                      <span className="strong" style={{ fontSize: 14, lineHeight: 1.3, textDecoration: s.status === 'CANCELLED' ? 'line-through' : undefined }}>{s.className}</span>
                      <span className="small"><MapPin size={12} aria-hidden="true" style={{ verticalAlign: -1 }} /> {s.roomName}</span>
                      <span className="small"><Users size={12} aria-hidden="true" style={{ verticalAlign: -1 }} /> {s.enrolledCount}/{s.maxCapacity}</span>
                      {s.status !== 'SCHEDULED' && <StatusBadge map={sessionStatus} value={s.status} />}
                    </button>
                  );
                })}
              </section>
            );
          })}
        </div>
      )}
      {!q.isLoading && !q.isError && active.length === 0 && <Empty title="Tuần này bạn không có buổi dạy nào" />}
      {!q.isLoading && active.length > 0 && <p className="hint" style={{ margin: 0 }}>Bấm vào một buổi để xem danh sách học viên và điểm danh.</p>}

      <AttendanceRoster session={roster} onClose={() => setRoster(undefined)} />
    </main>
  );
}
