import { CalendarDays, Clock, Dumbbell, StickyNote } from 'lucide-react';
import type { WorkoutDayCode, WorkoutPlanExercise, WorkoutScheduleDay } from '../api/types';
import { dmy, dow, dowLong, parseDateOnly } from '../lib/format';

export const DAY_CODES: WorkoutDayCode[] = ['MON', 'TUE', 'WED', 'THU', 'FRI', 'SAT', 'SUN'];

export const DAY_LABELS: Record<WorkoutDayCode, string> = {
  MON: 'Thứ 2', TUE: 'Thứ 3', WED: 'Thứ 4', THU: 'Thứ 5', FRI: 'Thứ 6', SAT: 'Thứ 7', SUN: 'Chủ nhật',
};

const DAY_ALIASES: Record<string, WorkoutDayCode> = {
  MON: 'MON', MONDAY: 'MON', T2: 'MON', THU2: 'MON', 'THỨ2': 'MON',
  TUE: 'TUE', TUESDAY: 'TUE', T3: 'TUE', THU3: 'TUE', 'THỨ3': 'TUE',
  WED: 'WED', WEDNESDAY: 'WED', T4: 'WED', THU4: 'WED', 'THỨ4': 'WED',
  THU: 'THU', THURSDAY: 'THU', T5: 'THU', THU5: 'THU', 'THỨ5': 'THU',
  FRI: 'FRI', FRIDAY: 'FRI', T6: 'FRI', THU6: 'FRI', 'THỨ6': 'FRI',
  SAT: 'SAT', SATURDAY: 'SAT', T7: 'SAT', THU7: 'SAT', 'THỨ7': 'SAT',
  SUN: 'SUN', SUNDAY: 'SUN', CN: 'SUN', CHUNHAT: 'SUN', 'CHỦNHẬT': 'SUN',
};

const dowToCode: Record<string, WorkoutDayCode> = {
  T2: 'MON', T3: 'TUE', T4: 'WED', T5: 'THU', T6: 'FRI', T7: 'SAT', CN: 'SUN',
};

/** Chuẩn hoá mã/người-đọc "Thứ 2" → MON..SUN. */
export function normalizeDay(raw?: string | null): WorkoutDayCode | null {
  if (!raw) return null;
  const key = raw.trim().toUpperCase().replace(/[ .\-_]/g, '');
  return DAY_ALIASES[key] ?? null;
}

export function dayLabel(raw?: string | null): string {
  const code = normalizeDay(raw);
  return code ? DAY_LABELS[code] : (raw?.trim() || 'Chưa xếp ngày');
}

/** Mã thứ (MON..SUN) từ ngày yyyy-MM-dd. */
export function dayCodeOfDate(date?: string | null): WorkoutDayCode | null {
  if (!date) return null;
  return dowToCode[dow(parseDateOnly(date))] ?? null;
}

/** "18:00:00" | "18:00" → "18:00". */
export function formatTime(t?: string | null): string {
  return t ? t.slice(0, 5) : '';
}

/** "Thứ 2 · 19/12/2026 · 18:00" */
export function sessionLabel(date?: string | null, time?: string | null): string {
  if (!date) return time ? formatTime(time) : '';
  const d = parseDateOnly(date);
  return [`${dowLong(d)} · ${dmy(date)}`, formatTime(time)].filter(Boolean).join(' · ');
}

/** Mô tả ngắn "3 hiệp × 12 lần · 15 phút" (phút = thời gian của cả bài). */
export function exerciseMeta(e: WorkoutPlanExercise): string {
  return [
    e.sets && e.reps ? `${e.sets} hiệp × ${e.reps} lần` : e.sets ? `${e.sets} hiệp` : e.reps ? `${e.reps} lần` : null,
    e.durationMinutes ? `${e.durationMinutes} phút` : null,
  ].filter(Boolean).join(' · ');
}

export interface ExerciseDayGroup {
  key: string;
  day: string | null;
  label: string;
  date?: string | null;
  time?: string | null;
  note?: string | null;
  exercises: WorkoutPlanExercise[];
}

/**
 * Nhóm bài tập theo buổi: ưu tiên ngày cụ thể (Date) + giờ + ghi chú,
 * dữ liệu cũ chỉ có thứ thì nhóm theo thứ.
 */
export function groupExercisesByDay(exercises: WorkoutPlanExercise[]): ExerciseDayGroup[] {
  const groups = new Map<string, ExerciseDayGroup>();

  for (const e of exercises) {
    const code = e.date ? dayCodeOfDate(e.date) : normalizeDay(e.dayOfWeek);
    const key = e.date
      ? `d:${e.date}:${e.startTime ?? ''}:${e.dayNote ?? ''}`
      : `w:${code ?? 'none'}:${e.startTime ?? ''}:${e.dayNote ?? ''}`;

    if (!groups.has(key)) {
      groups.set(key, {
        key,
        day: code,
        label: e.date ? sessionLabel(e.date, e.startTime) : (code ? DAY_LABELS[code] : 'Chưa xếp ngày'),
        date: e.date ?? null,
        time: e.startTime ?? null,
        note: e.dayNote ?? null,
        exercises: [],
      });
    }
    groups.get(key)!.exercises.push(e);
  }

  const rank = (g: ExerciseDayGroup) => {
    if (g.date) return parseDateOnly(g.date).getTime();
    return 1e13 + DAY_CODES.indexOf((g.day as WorkoutDayCode) ?? 'SUN');
  };

  return [...groups.values()].sort((a, b) => {
    const diff = rank(a) - rank(b);
    if (diff !== 0) return diff;
    return (a.time ?? '').localeCompare(b.time ?? '');
  });
}

export interface WeeklyExerciseGroup extends ExerciseDayGroup {
  /** Số buổi có cùng thứ + giờ + bài tập (gộp thành 1 nhóm). */
  repeat: number;
  firstDate?: string | null;
  lastDate?: string | null;
}

/**
 * Gộp các buổi giống hệt nhau (cùng thứ, giờ, ghi chú và danh sách bài) thành 1 nhóm "lặp lại N buổi",
 * để kế hoạch trải theo tuần hiển thị gọn như giáo án mẫu. Buổi khác biệt (tập bù, đã chỉnh riêng)
 * vẫn hiện riêng theo ngày.
 */
export function groupExercisesWeekly(exercises: WorkoutPlanExercise[]): WeeklyExerciseGroup[] {
  const merged = new Map<string, WeeklyExerciseGroup>();
  for (const g of groupExercisesByDay(exercises)) {
    if (!g.date) { merged.set(g.key, { ...g, repeat: 1 }); continue; }
    const sig = [g.day, formatTime(g.time), g.note ?? '', JSON.stringify(g.exercises.map((e) =>
      [e.exerciseName, e.sets ?? null, e.reps ?? null, e.durationMinutes ?? null, e.notes ?? null]))].join('|');
    const m = merged.get(sig);
    if (m) { m.repeat++; m.lastDate = g.date; } else merged.set(sig, { ...g, key: sig, repeat: 1, firstDate: g.date, lastDate: g.date });
  }
  return [...merged.values()].map((g) => (g.repeat > 1 && g.day
    ? { ...g, label: `${DAY_LABELS[g.day as WorkoutDayCode]}${g.time ? ` · ${formatTime(g.time)}` : ''} · lặp ${g.repeat} buổi (${dmy(g.firstDate)} – ${dmy(g.lastDate)})` }
    : g));
}

/** Số bài trong một tuần mẫu (không đếm lặp lại theo ngày). */
export const weeklyExerciseCount = (exercises: WorkoutPlanExercise[]) =>
  groupExercisesWeekly(exercises).reduce((n, g) => n + g.exercises.length, 0);

/** Danh sách lịch tập theo ngày (dùng chung cho HLV xem học viên và học viên xem của mình). */
export function WorkoutDayList({ days, emptyText }: { days?: WorkoutScheduleDay[]; emptyText?: string }) {
  if (!days || days.length === 0) {
    return <p className="small muted" style={{ margin: 0 }}>{emptyText ?? 'Chưa có buổi tập nào trong khoảng thời gian này.'}</p>;
  }

  return (
    <div className="stack" style={{ ['--gap' as string]: '8px' }}>
      {days.map((d) => {
        const date = parseDateOnly(d.date);
        return (
          <div key={d.date} className="stack" style={{ ['--gap' as string]: '8px', padding: 12, border: '1px solid var(--line-soft)', borderRadius: 10 }}>
            <div className="row-between" style={{ ['--gap' as string]: '8px', flexWrap: 'wrap' }}>
              <span className="small strong">
                <CalendarDays size={13} aria-hidden="true" style={{ verticalAlign: -2 }} /> {dowLong(date)} · {dmy(d.date)}
              </span>
              <span className="small muted">{d.plans.length} buổi</span>
            </div>
            {d.plans.map((p, idx) => (
              <div key={`${p.planId}-${idx}-${d.date}`} className="stack" style={{ ['--gap' as string]: '4px' }}>
                <div className="row" style={{ ['--gap' as string]: '8px', flexWrap: 'wrap', alignItems: 'center' }}>
                  {p.startTime && (
                    <span className="badge badge-info" style={{ fontSize: 12 }}>
                      <Clock size={11} aria-hidden="true" style={{ verticalAlign: -1 }} /> {formatTime(p.startTime)}
                    </span>
                  )}
                  <span className="small strong" style={{ color: 'var(--primary)' }}>
                    <Dumbbell size={12} aria-hidden="true" style={{ verticalAlign: -2 }} /> {p.title}
                  </span>
                </div>
                {p.note && (
                  <span className="small" style={{ color: 'var(--warn, #9a6b00)' }}>
                    <StickyNote size={12} aria-hidden="true" style={{ verticalAlign: -2 }} /> {p.note}
                  </span>
                )}
                <div className="row" style={{ ['--gap' as string]: '4px', flexWrap: 'wrap' }}>
                  {p.exercises.map((e, i) => {
                    const meta = exerciseMeta(e);
                    return (
                      <span key={i} className="badge badge-neutral" style={{ fontSize: 12 }}>
                        {e.exerciseName}{meta ? ` · ${meta}` : ''}
                      </span>
                    );
                  })}
                </div>
                {p.exercises.some((e) => e.notes) && (
                  <span className="small muted">{p.exercises.map((e) => e.notes).filter(Boolean).join(' · ')}</span>
                )}
              </div>
            ))}
          </div>
        );
      })}
    </div>
  );
}
