import { useMemo, useState, type ReactNode } from 'react';
import { useQuery } from '@tanstack/react-query';
import { CalendarX2, ChevronLeft, ChevronRight, Clock, MapPin, User } from 'lucide-react';
import { catalogApi } from '../api/endpoints';
import type { ClassSession } from '../api/types';
import { addDays, dmy, dowLong, hm, sessionStatus, startOfDay, startOfWeek, toDateOnly } from '../lib/format';
import { Empty, ErrorBox, SkeletonRows, StatusBadge } from './ui';

/**
 * Lịch lớp theo tuần, nhóm theo ngày, lọc bộ môn — dùng cho hội viên và lễ tân.
 * <c>renderAction</c>: nút hành động cuối mỗi dòng (đặt chỗ, đặt hộ, điểm danh…) do trang cha quyết định.
 */
export function SessionBoard({ renderAction, notice }: {
  renderAction?: (s: ClassSession) => ReactNode;
  notice?: ReactNode;
}) {
  const [weekStart, setWeekStart] = useState(() => startOfWeek(new Date()));
  const [sportId, setSportId] = useState<number | undefined>();
  const weekEnd = addDays(weekStart, 6);

  const sports = useQuery({ queryKey: ['sports'], queryFn: catalogApi.sports, staleTime: 10 * 60_000 });
  const q = useQuery({
    queryKey: ['sessions', toDateOnly(weekStart), sportId],
    queryFn: () => catalogApi.sessions({
      fromDate: weekStart.toISOString(), toDate: addDays(weekStart, 7).toISOString(), sportId,
    }),
  });

  const groups = useMemo(() => {
    const items = [...(q.data?.items ?? [])].sort((a, b) => a.startTime.localeCompare(b.startTime));
    const map = new Map<string, ClassSession[]>();
    items.forEach((s) => {
      const k = toDateOnly(new Date(s.startTime));
      map.set(k, [...(map.get(k) ?? []), s]);
    });
    return [...map.entries()];
  }, [q.data]);

  const today = toDateOnly(new Date());
  const isThisWeek = toDateOnly(weekStart) === toDateOnly(startOfWeek(new Date()));

  return (
    <div className="stack">
      <div className="row-between">
        <div className="row" style={{ ['--gap' as string]: '8px' }}>
          <button type="button" className="icon-btn" aria-label="Tuần trước" onClick={() => setWeekStart((w) => addDays(w, -7))}><ChevronLeft size={18} /></button>
          <button type="button" className="btn btn-sm btn-ghost" disabled={isThisWeek} onClick={() => setWeekStart(startOfWeek(new Date()))}>Tuần này</button>
          <button type="button" className="icon-btn" aria-label="Tuần sau" onClick={() => setWeekStart((w) => addDays(w, 7))}><ChevronRight size={18} /></button>
          <span className="strong" aria-live="polite">{dmy(weekStart)} – {dmy(weekEnd)}</span>
        </div>
        <div className="row" role="group" aria-label="Lọc bộ môn" style={{ ['--gap' as string]: '8px' }}>
          <button type="button" className="chip" aria-pressed={!sportId} onClick={() => setSportId(undefined)}>Tất cả</button>
          {sports.data?.filter((s) => s.isActive).map((s) => (
            <button key={s.sportId} type="button" className="chip" aria-pressed={sportId === s.sportId} onClick={() => setSportId(s.sportId)}>
              {s.name.split(/[&·]/)[0].trim()}
            </button>
          ))}
        </div>
      </div>

      {notice}

      {q.isLoading ? <SkeletonRows rows={5} />
        : q.isError ? <ErrorBox error={q.error} onRetry={() => q.refetch()} />
        : groups.length === 0 ? (
          <div className="card"><Empty title="Không có buổi học nào trong tuần này" icon={<CalendarX2 size={36} aria-hidden="true" />}>
            <span>Thử xem tuần sau hoặc chọn bộ môn khác.</span>
          </Empty></div>
        ) : groups.map(([day, list]) => {
          const d = startOfDay(new Date(list[0].startTime));
          return (
            <section key={day} className="card" style={{ padding: '18px 20px' }} aria-label={`${dowLong(d)} ${dmy(d)}`}>
              <h2 className="row" style={{ fontSize: 16, fontWeight: 800, ['--gap' as string]: '8px', marginBottom: 4 }}>
                {dowLong(d)}, {dmy(d)} {day === today && <span className="badge badge-lime">Hôm nay</span>}
              </h2>
              {list.map((s) => <SessionRow key={s.sessionId} s={s} action={renderAction?.(s)} />)}
            </section>
          );
        })}
    </div>
  );
}

function SessionRow({ s, action }: { s: ClassSession; action?: ReactNode }) {
  const cancelled = s.status === 'CANCELLED';
  const pct = s.maxCapacity ? Math.round((s.enrolledCount / s.maxCapacity) * 100) : 0;
  const almostFull = !cancelled && pct >= 80;
  return (
    <div className="row" style={{ padding: '14px 0', borderTop: '1px solid var(--line-soft)', ['--gap' as string]: '10px 20px', opacity: cancelled ? 0.7 : 1 }}>
      <div style={{ width: 120, flex: 'none' }} className="strong mono">
        <Clock size={14} aria-hidden="true" style={{ verticalAlign: -2, marginRight: 4 }} />{hm(s.startTime)} – {hm(s.endTime)}
      </div>
      <div style={{ flex: '1 1 240px', minWidth: 0 }}>
        <div className="strong" style={{ fontSize: 16, textDecoration: cancelled ? 'line-through' : undefined }}>{s.className}</div>
        <div className="small muted row" style={{ ['--gap' as string]: '4px 12px' }}>
          <span><User size={13} aria-hidden="true" style={{ verticalAlign: -2 }} /> {s.coachName}</span>
          <span><MapPin size={13} aria-hidden="true" style={{ verticalAlign: -2 }} /> {s.roomName}</span>
        </div>
        {s.notes && <div className="small muted" style={{ marginTop: 2 }}>{s.notes}</div>}
      </div>
      <div style={{ width: 170, flex: 'none' }} className="stack" aria-label={`Đã đặt ${s.enrolledCount} trên ${s.maxCapacity} chỗ`}>
        {cancelled ? <StatusBadge map={sessionStatus} value={s.status} /> : (
          <>
            <span className="small" style={{ color: almostFull ? 'var(--warn)' : 'var(--muted)', fontWeight: almostFull ? 700 : 400 }}>
              {s.availableSlots > 0 ? `Còn ${s.availableSlots} chỗ` : 'Hết chỗ'} · {s.enrolledCount}/{s.maxCapacity}
            </span>
            <div className="bar" style={{ ['--gap' as string]: 0 }}><span style={{ width: `${pct}%`, background: almostFull ? 'var(--warn)' : undefined }} /></div>
          </>
        )}
      </div>
      {action && <div className="row" style={{ flex: 'none', marginLeft: 'auto', ['--gap' as string]: '8px' }}>{action}</div>}
    </div>
  );
}
