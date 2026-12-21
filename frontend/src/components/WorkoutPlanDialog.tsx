import { useEffect, useMemo, useState, type ReactNode } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertTriangle, ArrowLeft, ArrowRight, CalendarDays, Check, Copy, Plus, Search, Sparkles, Target, Trash2, Users,
} from 'lucide-react';
import { aiApi, catalogApi, coachApi } from '../api/endpoints';
import { errorMessage } from '../api/client';
import type { AiExercise, UserResponse, WorkoutDayCode, WorkoutPlanExercise } from '../api/types';
import { addDays, dmy, goalLabel, hm, levelLabel, parseDateOnly, toDateOnly } from '../lib/format';
import { Dialog, Spinner, useToast } from './ui';
import { Stepper } from './kit';
import { DAY_LABELS, dayCodeOfDate } from './WorkoutSchedule';

/** Học viên tối thiểu để chọn sẵn người nhận kế hoạch (mở từ hồ sơ học viên). */
export interface PlanMemberOption { userId: number; fullName: string }

/* ─────────────────────────────────────────────────────────────────────────
 * Kiểu dữ liệu nháp
 * ───────────────────────────────────────────────────────────────────────── */

/** Cả lớp (1 kế hoạch chung) · Một học viên · Nhiều học viên (mỗi người 1 kế hoạch riêng). */
type Target = 'CLASS' | 'ONE' | 'MANY';

interface ExerciseDraft { name: string; sets: string; reps: string; minutes: string; note: string }

/** Một khung buổi cố định của lớp trong khoảng ngày (VD Thứ 2 18:00) và các ngày rơi vào khung đó. */
interface Slot { key: string; day: WorkoutDayCode; time: string; dates: string[] }

/** Giáo án nháp của một đối tượng: bài tập theo từng khung buổi + mô tả. */
interface PlanDraft { bySlot: Record<string, ExerciseDraft[]>; description: string; fromAi: boolean }

const CLASS_KEY = 'CLASS';
const LOOKAHEAD_DAYS = 90;
const DAY_ORDER: WorkoutDayCode[] = ['MON', 'TUE', 'WED', 'THU', 'FRI', 'SAT', 'SUN'];
const STEPS = ['Lớp & đối tượng', 'Soạn giáo án', 'Xem lại & lưu'];

const emptyExercise = (): ExerciseDraft => ({ name: '', sets: '', reps: '', minutes: '', note: '' });
const emptyDraft = (): PlanDraft => ({ bySlot: {}, description: '', fromAi: false });
const filled = (xs: ExerciseDraft[] | undefined) => (xs ?? []).filter((e) => e.name.trim());
const draftCount = (d: PlanDraft | undefined) => (d ? Object.values(d.bySlot).reduce((n, xs) => n + filled(xs).length, 0) : 0);
const num = (s: string) => (s.trim() ? Number(s) : null);

/* ─────────────────────────────────────────────────────────────────────────
 * Trọng tâm: suy ra từ mục tiêu trong hồ sơ (cùng quy ước với backend), luôn trong phạm vi bộ môn của lớp.
 * ───────────────────────────────────────────────────────────────────────── */

const FOCUS_LABEL: Record<string, string> = { MIXED: 'Tổng hợp', STRENGTH: 'Sức mạnh', CARDIO: 'Cardio · đốt mỡ', FLEXIBILITY: 'Dẻo dai · phục hồi' };
function focusFromGoal(goal?: string | null): string {
  switch (goal) {
    case 'WEIGHT_LOSS': case 'ENDURANCE': return 'CARDIO';
    case 'MUSCLE_GAIN': case 'STRENGTH': return 'STRENGTH';
    case 'FLEXIBILITY': case 'REHAB': return 'FLEXIBILITY';
    default: return 'MIXED';
  }
}
const goalText = (g?: string | null) => (g ? goalLabel[g] ?? g : 'Chưa khai báo');
const levelText = (l?: string | null) => (l ? levelLabel[l] ?? l : 'Chưa khai báo');

/** Mục tiêu phổ biến nhất trong lớp (dùng cho giáo án chung). */
function topGoal(members: UserResponse[]): { goal: string; count: number } | null {
  const counts = new Map<string, number>();
  for (const m of members) {
    const g = m.memberProfile?.fitnessGoal;
    if (g) counts.set(g, (counts.get(g) ?? 0) + 1);
  }
  const best = [...counts.entries()].sort((a, b) => b[1] - a[1])[0];
  return best ? { goal: best[0], count: best[1] } : null;
}

/* ─────────────────────────────────────────────────────────────────────────
 * Dialog chính
 * ───────────────────────────────────────────────────────────────────────── */

/**
 * Tạo kế hoạch tập luyện theo 3 bước:
 * 1. Chọn lớp (lịch, thời lượng lấy từ lớp — chỉ xem) và đối tượng: cả lớp / một / nhiều học viên.
 * 2. Soạn giáo án theo từng buổi trong tuần của lớp (tự nhập hoặc AI gợi ý); mục tiêu, trình độ, trọng tâm
 *    lấy từ hồ sơ học viên — chỉ xem.
 * 3. Xem lại rồi lưu. Bài của mỗi buổi trong tuần được trải lên mọi buổi học thật của lớp trong khoảng ngày.
 */
export function CreateWorkoutPlanDialog({ onClose, initialMember }: {
  onClose: () => void;
  initialMember?: PlanMemberOption | null;
}) {
  const toast = useToast();
  const qc = useQueryClient();

  const [step, setStep] = useState(0);

  // Bước 1
  const [classId, setClassId] = useState('');
  const [target, setTarget] = useState<Target>(initialMember ? 'ONE' : 'CLASS');
  const [oneId, setOneId] = useState<number | ''>(initialMember?.userId ?? '');
  const [selected, setSelected] = useState<number[]>([]);
  const [search, setSearch] = useState('');
  const [fromDate, setFromDate] = useState('');
  const [toDate, setToDate] = useState('');

  // Bước 2
  const [drafts, setDrafts] = useState<Record<string, PlanDraft>>({});
  const [activeKey, setActiveKey] = useState<string>('');
  const [notes, setNotes] = useState('');

  // Bước 3
  const [title, setTitle] = useState('');
  const [savedKeys, setSavedKeys] = useState<string[]>([]);

  /* ── Dữ liệu lớp ─────────────────────────────────────────────────────── */

  const classesQ = useQuery({ queryKey: ['coach-my-classes'], queryFn: coachApi.myClasses });
  const classes = classesQ.data ?? [];
  const classIdNum = classId ? Number(classId) : null;
  const cls = classes.find((c) => c.classId === classIdNum) ?? null;

  const classMembersQ = useQuery({
    queryKey: ['coach-class-members', classIdNum],
    queryFn: () => coachApi.classMembers(classIdNum!),
    enabled: classIdNum != null,
  });
  const allClassMembers = useMemo(() => classMembersQ.data ?? [], [classMembersQ.data]);
  // Chỉ học viên còn buổi sắp tới mới nhận kế hoạch: người chỉ đặt các buổi đã qua sẽ không đi các buổi gắn giáo án.
  const classMembers = useMemo(() => allClassMembers.filter((m) => m.nextSessionAt), [allClassMembers]);
  const pastOnlyCount = allClassMembers.length - classMembers.length;

  const today = toDateOnly(new Date());
  const scheduleQ = useQuery({
    queryKey: ['coach-class-schedule', classIdNum, today],
    queryFn: () => catalogApi.mySchedule({
      classId: classIdNum!,
      fromDate: parseDateOnly(today).toISOString(),
      toDate: addDays(parseDateOnly(today), LOOKAHEAD_DAYS).toISOString(),
      pageSize: 100,
    }),
    enabled: classIdNum != null,
  });

  /** Buổi học thật sắp tới của lớp (không gồm buổi đã huỷ). */
  const upcoming = useMemo(() => (scheduleQ.data?.items ?? [])
    .filter((s) => s.status !== 'CANCELLED')
    .map((s) => ({ date: toDateOnly(new Date(s.startTime)), time: hm(s.startTime), minutes: Math.round((+new Date(s.endTime) - +new Date(s.startTime)) / 60000) }))
    .sort((a, b) => `${a.date} ${a.time}`.localeCompare(`${b.date} ${b.time}`)), [scheduleQ.data]);
  const firstDate = upcoming[0]?.date ?? '';
  const lastDate = upcoming[upcoming.length - 1]?.date ?? '';
  const durationMinutes = upcoming[0]?.minutes ?? 0;

  // Khoảng ngày mặc định = toàn bộ lịch sắp tới của lớp; HLV chỉ được thu hẹp.
  useEffect(() => { setFromDate(firstDate); setToDate(lastDate); }, [firstDate, lastDate]);

  const inRange = useMemo(() => upcoming.filter((s) => s.date >= fromDate && s.date <= toDate), [upcoming, fromDate, toDate]);
  const slots: Slot[] = useMemo(() => {
    const map = new Map<string, Slot>();
    for (const s of inRange) {
      const day = dayCodeOfDate(s.date);
      if (!day) continue;
      const key = `${day}|${s.time}`;
      if (!map.has(key)) map.set(key, { key, day, time: s.time, dates: [] });
      map.get(key)!.dates.push(s.date);
    }
    return [...map.values()].sort((a, b) => DAY_ORDER.indexOf(a.day) - DAY_ORDER.indexOf(b.day) || a.time.localeCompare(b.time));
  }, [inRange]);
  const scheduleText = slots.map((s) => `${DAY_LABELS[s.day]} ${s.time}`).join(', ');
  const rangeError = fromDate && toDate && toDate < fromDate ? 'Ngày kết thúc phải sau ngày bắt đầu.' : null;

  /** Số buổi học viên đã đặt nằm trong khoảng ngày áp dụng (ngày theo giờ máy = giờ VN). */
  const bookedInRange = (m: UserResponse) => (m.upcomingSessionStarts ?? [])
    .map((t) => toDateOnly(new Date(t)))
    .filter((d) => d >= fromDate && d <= toDate).length;
  // Chỉ học viên có đặt ít nhất 1 buổi trong khoảng ngày mới được chọn — kế hoạch chỉ gắn vào các buổi đó.
  const eligibleMembers = useMemo(
    () => classMembers.filter((m) => bookedInRange(m) > 0),
    [classMembers, fromDate, toDate], // eslint-disable-line react-hooks/exhaustive-deps
  );
  const outOfRangeCount = classMembers.length - eligibleMembers.length;
  const memberById = useMemo(() => new Map(eligibleMembers.map((m) => [m.userId, m] as const)), [eligibleMembers]);

  /* ── Đối tượng ───────────────────────────────────────────────────────── */

  const targetKeys: string[] = target === 'CLASS'
    ? [CLASS_KEY]
    : target === 'ONE'
      ? (oneId !== '' && memberById.has(oneId) ? [String(oneId)] : [])
      : selected.filter((id) => memberById.has(id)).map(String);

  const nameOf = (key: string) => (key === CLASS_KEY ? `Cả lớp ${cls?.className ?? ''}`.trim() : memberById.get(Number(key))?.fullName ?? key);

  const initialMemberMissing = initialMember != null && classMembersQ.data != null && !memberById.has(initialMember.userId);
  const initialMemberWhy = !initialMemberMissing ? null
    : classMembers.some((m) => m.userId === initialMember!.userId)
      ? `${initialMember!.fullName} chưa đặt buổi nào của lớp trong khoảng ${dmy(fromDate)} – ${dmy(toDate)}. Hãy nới khoảng ngày hoặc chọn lớp khác.`
      : allClassMembers.some((m) => m.userId === initialMember!.userId)
        ? `${initialMember!.fullName} chỉ học các buổi đã qua của lớp này, không còn buổi sắp tới. Hãy chọn lớp khác.`
        : `${initialMember!.fullName} không học lớp này. Hãy chọn lớp khác.`;
  const memberList = useMemo(() => {
    const kw = search.trim().toLowerCase();
    return kw ? eligibleMembers.filter((u) => u.fullName.toLowerCase().includes(kw) || u.phone.includes(kw)) : eligibleMembers;
  }, [eligibleMembers, search]);

  function pickClass(value: string) {
    setClassId(value);
    setSelected([]);
    setSearch('');
    setDrafts({});
    setSavedKeys([]);
    if (initialMember == null) setOneId('');
  }

  const step1Error = classIdNum == null
    ? 'Hãy chọn lớp.'
    : scheduleQ.isLoading
      ? 'Đang tải lịch lớp…'
      : upcoming.length === 0
        ? 'Lớp chưa có buổi học nào trong 90 ngày tới. Hãy nhờ quản lý xếp lịch trước khi tạo kế hoạch.'
        : rangeError ?? (slots.length === 0
          ? 'Không có buổi học nào trong khoảng ngày đã chọn.'
          : target === 'ONE' && targetKeys.length === 0
            ? 'Hãy chọn học viên.'
            : target === 'MANY' && targetKeys.length < 2
              ? 'Hãy chọn ít nhất 2 học viên (chọn 1 người thì dùng "Một học viên").'
              : null);

  function goToCompose() {
    if (step1Error) { toast(step1Error, 'error'); return; }
    // Tạo sẵn nháp rỗng cho từng đối tượng; giữ nháp cũ nếu quay lại.
    setDrafts((prev) => {
      const next: Record<string, PlanDraft> = {};
      for (const k of targetKeys) next[k] = prev[k] ?? emptyDraft();
      return next;
    });
    if (!targetKeys.includes(activeKey)) setActiveKey(targetKeys[0]);
    setStep(1);
  }

  /* ── Sửa nháp ────────────────────────────────────────────────────────── */

  const isSaved = (key: string) => savedKeys.includes(key);

  function patchDraft(key: string, fn: (d: PlanDraft) => PlanDraft) {
    if (isSaved(key)) return;
    setDrafts((xs) => ({ ...xs, [key]: fn(xs[key] ?? emptyDraft()) }));
  }
  function slotRows(key: string, slotKey: string): ExerciseDraft[] {
    const rows = drafts[key]?.bySlot[slotKey];
    return rows && rows.length > 0 ? rows : [emptyExercise()];
  }
  function setSlotRows(key: string, slotKey: string, rows: ExerciseDraft[]) {
    patchDraft(key, (d) => ({ ...d, bySlot: { ...d.bySlot, [slotKey]: rows } }));
  }
  /** Chép bài của một buổi sang các buổi khác trong tuần còn trống. */
  function copySlotToEmpty(key: string, slotKey: string) {
    const src = filled(drafts[key]?.bySlot[slotKey]);
    patchDraft(key, (d) => {
      const bySlot = { ...d.bySlot };
      for (const s of slots) if (s.key !== slotKey && filled(bySlot[s.key]).length === 0) bySlot[s.key] = src.map((e) => ({ ...e }));
      return { ...d, bySlot };
    });
  }
  /** Chép cả giáo án của học viên đang xem sang các học viên chưa có bài (chế độ nhiều học viên). */
  function copyDraftToEmptyMembers(key: string) {
    const src = drafts[key];
    if (!src) return;
    setDrafts((xs) => {
      const next = { ...xs };
      for (const k of targetKeys) {
        if (k === key || isSaved(k) || draftCount(next[k]) > 0) continue;
        next[k] = {
          bySlot: Object.fromEntries(Object.entries(src.bySlot).map(([s, rows]) => [s, rows.map((e) => ({ ...e }))])),
          description: next[k]?.description ?? '',
          fromAi: src.fromAi,
        };
      }
      return next;
    });
    toast('Đã chép sang các học viên chưa có bài.');
  }

  /* ── AI gợi ý ────────────────────────────────────────────────────────── */

  const toDraftRows = (list: AiExercise[]): ExerciseDraft[] => list.map((e) => ({
    name: e.exerciseName ?? '',
    sets: e.sets != null ? String(e.sets) : '',
    reps: e.reps != null ? String(e.reps) : '',
    minutes: e.durationMinutes != null ? String(e.durationMinutes) : '',
    note: e.note ?? '',
  }));

  const recommend = useMutation({
    mutationFn: (keys: string[]) => aiApi.recommendForClass({
      classId: classIdNum!,
      shared: target === 'CLASS',
      memberIds: target === 'CLASS' ? undefined : keys.map(Number),
      notes: notes.trim() || undefined,
    }),
    onSuccess: (r) => {
      const students = r.students ?? [];
      if (students.length === 0) { toast('AI chưa trả về giáo án. Hãy thử lại.', 'error'); return; }
      setDrafts((xs) => {
        const next = { ...xs };
        for (const st of students) {
          const key = target === 'CLASS' ? CLASS_KEY : String(st.memberId);
          if (!(key in next) || isSaved(key)) continue;
          const bySlot: Record<string, ExerciseDraft[]> = {};
          for (const s of slots) bySlot[s.key] = toDraftRows((st.exercises ?? []).filter((e) => e.dayOfWeek === s.day));
          next[key] = { bySlot, description: st.rationale ?? '', fromAi: true };
        }
        return next;
      });
      toast(target === 'MANY' ? `AI đã soạn giáo án cho ${students.length} học viên. Xem và chỉnh từng người.` : 'AI đã soạn giáo án. Xem lại và chỉnh nếu cần.');
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  function runAi() {
    const keys = targetKeys.filter((k) => !isSaved(k));
    if (keys.length === 0) { toast('Mọi kế hoạch đã được lưu.'); return; }
    if (keys.some((k) => draftCount(drafts[k]) > 0)
      && !window.confirm('AI sẽ thay thế các bài bạn đã nhập (trừ kế hoạch đã lưu). Tiếp tục?')) return;
    recommend.mutate(keys);
  }

  /* ── Lưu ─────────────────────────────────────────────────────────────── */

  /** Trải bài của từng khung buổi lên mọi ngày học thật của khung đó trong khoảng ngày. */
  function flatten(d: PlanDraft | undefined): WorkoutPlanExercise[] {
    if (!d) return [];
    const items = slots.flatMap((s) => s.dates.flatMap((date) => filled(d.bySlot[s.key]).map((e) => ({
      date,
      startTime: `${s.time}:00`,
      dayOfWeek: s.day,
      dayNote: null,
      exerciseName: e.name.trim(),
      sets: num(e.sets),
      reps: num(e.reps),
      durationMinutes: num(e.minutes),
      notes: e.note.trim() || null,
    }))));
    return items.sort((a, b) => `${a.date} ${a.startTime}`.localeCompare(`${b.date} ${b.startTime}`));
  }
  const planRange = (items: WorkoutPlanExercise[]) => (items.length
    ? { start: items[0].date!, end: items[items.length - 1].date! }
    : null);

  const baseTitle = title.trim();
  const titleFor = (key: string) => (target === 'MANY' ? `${baseTitle} — ${nameOf(key)}` : baseTitle);

  async function saveOne(key: string) {
    const items = flatten(drafts[key]);
    const r = planRange(items);
    if (!r) throw new Error(`${nameOf(key)}: chưa có bài tập nào.`);
    await coachApi.workoutPlans.create({
      classId: classIdNum,
      memberIds: key === CLASS_KEY ? null : [Number(key)],
      title: titleFor(key),
      description: drafts[key]?.description.trim() || null,
      startDate: r.start,
      endDate: r.end,
      status: 'ACTIVE',
      exercises: items,
    });
    setSavedKeys((xs) => [...xs, key]);
    if (key !== CLASS_KEY) {
      qc.invalidateQueries({ queryKey: ['coach-member-plans', Number(key)] });
      qc.invalidateQueries({ queryKey: ['coach-member-schedule', Number(key)] });
    }
  }

  const unsavedKeys = targetKeys.filter((k) => !isSaved(k));
  const save = useMutation({
    mutationFn: async () => {
      let n = 0;
      for (const k of unsavedKeys) { await saveOne(k); n++; }
      return n;
    },
    onSuccess: (n) => {
      qc.invalidateQueries({ queryKey: ['coach-plans'] });
      if (target === 'CLASS') qc.invalidateQueries({ queryKey: ['coach-member-schedule'] });
      toast(n > 1 ? `Đã tạo ${n} kế hoạch và đưa lên lịch tập.` : 'Đã tạo kế hoạch và đưa lên lịch tập.');
      onClose();
    },
    onError: (e) => {
      // Các kế hoạch đã lưu trước lỗi vẫn được đánh dấu ✓; HLV sửa rồi bấm lưu lại phần còn thiếu.
      qc.invalidateQueries({ queryKey: ['coach-plans'] });
      toast(errorMessage(e), 'error');
    },
  });

  const emptyTargets = targetKeys.filter((k) => draftCount(drafts[k]) === 0);
  const step2Error = emptyTargets.length > 0
    ? (target === 'MANY' ? `Còn ${emptyTargets.length} học viên chưa có bài: ${emptyTargets.map(nameOf).join(', ')}.` : 'Hãy nhập ít nhất 1 bài tập (hoặc dùng AI gợi ý).')
    : null;

  function goToReview() {
    if (step2Error) { toast(step2Error, 'error'); return; }
    if (!title.trim() && cls) setTitle(`${cls.className} · ${dmy(fromDate)} – ${dmy(toDate)}`);
    setStep(2);
  }

  function submit() {
    if (!baseTitle) { toast('Hãy nhập tiêu đề kế hoạch.', 'error'); return; }
    save.mutate();
  }

  /* ── Hiển thị ────────────────────────────────────────────────────────── */

  const busy = save.isPending || recommend.isPending;
  const actions = (
    <>
      {step === 0 ? (
        <button type="button" className="btn btn-ghost" onClick={onClose}>Huỷ</button>
      ) : (
        <button type="button" className="btn btn-ghost" disabled={busy} onClick={() => setStep(step - 1)}>
          <ArrowLeft size={16} aria-hidden="true" /> Quay lại
        </button>
      )}
      {step === 0 && (
        <button type="button" className="btn btn-primary" disabled={!!step1Error} onClick={goToCompose}>
          Tiếp: soạn giáo án <ArrowRight size={16} aria-hidden="true" />
        </button>
      )}
      {step === 1 && (
        <button type="button" className="btn btn-primary" disabled={busy} onClick={goToReview}>
          Tiếp: xem lại <ArrowRight size={16} aria-hidden="true" />
        </button>
      )}
      {step === 2 && (
        <button type="button" className="btn btn-primary" disabled={busy || unsavedKeys.length === 0} onClick={submit}>
          {save.isPending ? <Spinner /> : <Check size={16} aria-hidden="true" />}
          {unsavedKeys.length > 1 ? ` Lưu ${unsavedKeys.length} kế hoạch & đưa lên lịch` : ' Lưu & đưa lên lịch'}
        </button>
      )}
    </>
  );

  return (
    <Dialog open wide onClose={onClose} title="Tạo kế hoạch tập luyện" actions={actions}>
      <div className="stack" style={{ ['--gap' as string]: '16px' }}>
        <Stepper steps={STEPS} current={step} />

        {/* ═════════ BƯỚC 1 · LỚP & ĐỐI TƯỢNG ═════════ */}
        {step === 0 && (
          <div className="stack" style={{ ['--gap' as string]: '14px' }}>
            <div className="field">
              <label className="label" htmlFor="wp-class">Lớp *</label>
              <select id="wp-class" className="select" value={classId} onChange={(e) => pickClass(e.target.value)}>
                <option value="">— Chọn lớp bạn dạy —</option>
                {classes.map((c) => (
                  <option key={c.classId} value={c.classId}>
                    {c.className} ({c.upcomingMemberCount} học viên{c.upcomingSessionCount === 0 ? ' · chưa có lịch' : ''})
                  </option>
                ))}
              </select>
              {classesQ.isSuccess && classes.length === 0 && <span className="small muted">Bạn chưa được phân công lớp nào.</span>}
            </div>

            {cls && (
              <section className="card stack" style={{ ['--gap' as string]: '10px', padding: 14, background: 'var(--surface-2)' }} aria-label="Thông tin lớp">
                <div className="row-between" style={{ flexWrap: 'wrap', ['--gap' as string]: '8px' }}>
                  <span className="eyebrow"><CalendarDays size={13} aria-hidden="true" style={{ verticalAlign: -2 }} /> Thông tin lớp · lấy từ lịch lớp</span>
                  <span className="small muted">Chỉ xem</span>
                </div>
                <InfoGrid items={[
                  ['Bộ môn', cls.sportName],
                  ['Trình độ lớp', levelText(cls.level)],
                  ['Lịch cố định', scheduleQ.isLoading ? 'Đang tải…' : scheduleText || '—'],
                  ['Số buổi/tuần', slots.length ? `${new Set(slots.map((s) => s.day)).size} buổi` : '—'],
                  ['Thời lượng', durationMinutes ? `${durationMinutes} phút/buổi` : '—'],
                ]} />
                {upcoming.length > 0 && (
                  <div className="grid-auto" style={{ ['--min' as string]: '160px', gap: 10 }}>
                    <div className="field">
                      <label className="label" style={{ fontSize: 12 }} htmlFor="wp-from">Áp dụng từ ngày</label>
                      <input id="wp-from" className="input" type="date" value={fromDate} min={firstDate} max={lastDate} onChange={(e) => setFromDate(e.target.value)} />
                    </div>
                    <div className="field">
                      <label className="label" style={{ fontSize: 12 }} htmlFor="wp-to">Đến ngày</label>
                      <input id="wp-to" className="input" type="date" value={toDate} min={fromDate || firstDate} max={lastDate} onChange={(e) => setToDate(e.target.value)} />
                    </div>
                  </div>
                )}
                {upcoming.length > 0 && !rangeError && (
                  <span className="small muted">
                    Kế hoạch phủ <b>{inRange.length} buổi học</b> của lớp. Mặc định là toàn bộ lịch đã xếp ({dmy(firstDate)} – {dmy(lastDate)}); bạn chỉ có thể thu hẹp.
                  </span>
                )}
                {scheduleQ.isSuccess && upcoming.length === 0 && (
                  <div className="alert alert-warn" role="alert">
                    <AlertTriangle size={16} aria-hidden="true" />
                    <span>Lớp chưa có buổi học nào trong 90 ngày tới. Hãy nhờ quản lý xếp lịch trước khi tạo kế hoạch.</span>
                  </div>
                )}
                {rangeError && <span className="small" style={{ color: 'var(--danger)' }}>{rangeError}</span>}
              </section>
            )}

            {cls && upcoming.length > 0 && (
              <div className="field">
                <label className="label">Áp dụng cho *</label>
                <div className="grid-auto" style={{ ['--min' as string]: '180px', gap: 8 }} role="radiogroup" aria-label="Đối tượng áp dụng">
                  <TargetOption value="CLASS" current={target} onPick={setTarget} title="Cả lớp"
                    hint="1 giáo án chung. Mọi học viên thấy, kể cả người vào lớp sau." />
                  <TargetOption value="ONE" current={target} onPick={setTarget} title="Một học viên"
                    hint="Giáo án riêng theo hồ sơ của 1 người." />
                  <TargetOption value="MANY" current={target} onPick={setTarget} title="Nhiều học viên"
                    hint="Mỗi người 1 giáo án riêng, soạn và sửa riêng." />
                </div>

                {initialMemberWhy && (
                  <span className="small" style={{ color: 'var(--danger)' }}>{initialMemberWhy}</span>
                )}
                {classMembersQ.isSuccess && classMembers.length === 0 && target !== 'CLASS' && (
                  <span className="small muted">Lớp chưa có học viên nào đặt buổi sắp tới.</span>
                )}
                {classMembersQ.isSuccess && classMembers.length > 0 && eligibleMembers.length === 0 && target !== 'CLASS' && (
                  <span className="small muted">Không có học viên nào đặt buổi trong khoảng ngày đã chọn.</span>
                )}
                {classMembersQ.isSuccess && (pastOnlyCount > 0 || outOfRangeCount > 0) && target !== 'CLASS' && (
                  <span className="small muted">
                    {[
                      pastOnlyCount > 0 && `${pastOnlyCount} học viên chỉ học các buổi đã qua`,
                      outOfRangeCount > 0 && `${outOfRangeCount} học viên chưa đặt buổi nào trong khoảng ngày áp dụng`,
                    ].filter(Boolean).join(' · ')} — không được chọn.
                  </span>
                )}

                {target === 'ONE' && eligibleMembers.length > 0 && (
                  <div className="stack" style={{ ['--gap' as string]: '8px', marginTop: 8 }}>
                    <select className="select" aria-label="Học viên" value={oneId} onChange={(e) => setOneId(e.target.value ? Number(e.target.value) : '')}>
                      <option value="">— Chọn học viên —</option>
                      {eligibleMembers.map((m) => <option key={m.userId} value={m.userId}>{m.fullName} · đặt {bookedInRange(m)} buổi</option>)}
                    </select>
                    {oneId !== '' && memberById.has(oneId) && <ProfileCard member={memberById.get(oneId)!} sport={cls.sportName} />}
                  </div>
                )}

                {target === 'MANY' && eligibleMembers.length > 0 && (
                  <div className="stack" style={{ ['--gap' as string]: '8px', marginTop: 8 }}>
                    <div className="row" style={{ ['--gap' as string]: '8px', flexWrap: 'nowrap' }}>
                      <Search size={16} aria-hidden="true" style={{ flex: 'none' }} />
                      <input className="input" placeholder="Tìm theo tên/SĐT trong lớp" value={search} onChange={(e) => setSearch(e.target.value)} />
                    </div>
                    <div className="stack" style={{ ['--gap' as string]: '2px', maxHeight: 240, overflowY: 'auto', border: '1px solid var(--line)', borderRadius: 10, padding: 6 }}>
                      {memberList.length === 0 && <span className="small muted" style={{ padding: 8 }}>Không tìm thấy học viên phù hợp.</span>}
                      {memberList.map((m) => {
                        const checked = selected.includes(m.userId);
                        return (
                          <label key={m.userId} className="row-between" style={{ ['--gap' as string]: '8px', padding: '8px 10px', borderRadius: 8, cursor: 'pointer', background: checked ? 'var(--primary-soft)' : 'transparent' }}>
                            <span className="row" style={{ ['--gap' as string]: '8px' }}>
                              <input type="checkbox" checked={checked}
                                onChange={() => setSelected((xs) => (checked ? xs.filter((x) => x !== m.userId) : [...xs, m.userId]))} />
                              <span className="strong" style={{ fontSize: 14 }}>{m.fullName}</span>
                            </span>
                            <span className="small muted">{goalText(m.memberProfile?.fitnessGoal)} · {levelText(m.memberProfile?.experienceLevel)} · đặt {bookedInRange(m)} buổi</span>
                          </label>
                        );
                      })}
                    </div>
                    <span className="small muted">Đã chọn {targetKeys.length} học viên — mỗi người nhận 1 kế hoạch riêng.</span>
                  </div>
                )}

                {target === 'CLASS' && (
                  <span className="small muted">
                    {classMembers.length > 0
                      ? `Lớp hiện có ${classMembers.length} học viên có buổi sắp tới.`
                      : 'Lớp chưa có học viên đặt buổi sắp tới; kế hoạch vẫn hiện cho người vào lớp sau.'}
                  </span>
                )}
              </div>
            )}

            {step1Error && classIdNum != null && !scheduleQ.isLoading && upcoming.length > 0 && (
              <span className="small muted">{step1Error}</span>
            )}
          </div>
        )}

        {/* ═════════ BƯỚC 2 · SOẠN GIÁO ÁN ═════════ */}
        {step === 1 && cls && (
          <div className="stack" style={{ ['--gap' as string]: '14px' }}>
            <ContextBar
              className={cls.className}
              schedule={scheduleText}
              duration={durationMinutes}
              sessions={inRange.length}
              from={fromDate}
              to={toDate}
            />

            <section className="card stack" style={{ ['--gap' as string]: '10px', padding: 14 }} aria-label="AI gợi ý">
              <div className="field">
                <label className="label" htmlFor="wp-notes">Yêu cầu của HLV <span className="muted" style={{ fontWeight: 400 }}>(không bắt buộc)</span></label>
                <textarea id="wp-notes" className="input" style={{ height: 'auto', minHeight: 56, paddingTop: 10, paddingBottom: 10 }}
                  value={notes} onChange={(e) => setNotes(e.target.value)}
                  placeholder={target === 'MANY'
                    ? 'VD: Vy giảm 20% số lần; Hùng tránh động tác nặng vai…'
                    : 'VD: vai yếu, tránh động tác nặng vai; tăng cardio nhẹ nhàng…'} />
              </div>
              <div className="row-between" style={{ flexWrap: 'wrap', ['--gap' as string]: '8px' }}>
                <span className="small muted">
                  AI dùng lịch lớp, bộ môn, mục tiêu và trình độ trong hồ sơ cùng yêu cầu trên. Bạn cũng có thể tự nhập bài ở dưới.
                </span>
                <button type="button" className="btn btn-primary" disabled={busy} onClick={runAi}>
                  {recommend.isPending ? <Spinner label="AI đang soạn" /> : <Sparkles size={16} aria-hidden="true" />}
                  {target === 'MANY' ? ` AI soạn cho ${unsavedKeys.length} học viên` : ' AI gợi ý giáo án'}
                </button>
              </div>
            </section>

            {target === 'MANY' ? (
              <div style={{ display: 'grid', gridTemplateColumns: 'minmax(180px, 230px) minmax(0, 1fr)', gap: 14, alignItems: 'start' }}>
                <nav className="stack" style={{ ['--gap' as string]: '4px', position: 'sticky', top: 0 }} aria-label="Học viên">
                  <span className="eyebrow"><Users size={13} aria-hidden="true" style={{ verticalAlign: -2 }} /> Học viên ({targetKeys.length})</span>
                  {targetKeys.map((k) => {
                    const n = draftCount(drafts[k]);
                    const active = k === activeKey;
                    return (
                      <button key={k} type="button" onClick={() => setActiveKey(k)} aria-current={active ? 'true' : undefined}
                        style={{
                          textAlign: 'left', padding: '10px 12px', borderRadius: 10, cursor: 'pointer',
                          border: `1px solid ${active ? 'var(--primary)' : 'var(--line)'}`,
                          background: active ? 'var(--primary-soft)' : 'var(--surface)',
                        }}>
                        <div className="strong" style={{ fontSize: 14 }}>{nameOf(k)}</div>
                        <StatusBadge saved={isSaved(k)} count={n} />
                      </button>
                    );
                  })}
                </nav>
                {activeKey && (
                  <DraftEditor
                    key={activeKey}
                    member={memberById.get(Number(activeKey))}
                    sport={cls.sportName}
                    slots={slots}
                    duration={durationMinutes}
                    draft={drafts[activeKey]}
                    saved={isSaved(activeKey)}
                    rows={(s) => slotRows(activeKey, s)}
                    setRows={(s, rows) => setSlotRows(activeKey, s, rows)}
                    copySlot={(s) => copySlotToEmpty(activeKey, s)}
                    setDescription={(v) => patchDraft(activeKey, (d) => ({ ...d, description: v }))}
                    extraAction={draftCount(drafts[activeKey]) > 0 && targetKeys.some((k) => k !== activeKey && !isSaved(k) && draftCount(drafts[k]) === 0) ? (
                      <button type="button" className="btn btn-sm btn-ghost" onClick={() => copyDraftToEmptyMembers(activeKey)}>
                        <Copy size={14} aria-hidden="true" /> Chép sang học viên chưa có bài
                      </button>
                    ) : null}
                  />
                )}
              </div>
            ) : (
              <DraftEditor
                member={target === 'ONE' ? memberById.get(Number(targetKeys[0])) : undefined}
                classFocus={target === 'CLASS' ? topGoal(classMembers) : undefined}
                classSize={classMembers.length}
                sport={cls.sportName}
                slots={slots}
                duration={durationMinutes}
                draft={drafts[targetKeys[0]]}
                saved={isSaved(targetKeys[0])}
                rows={(s) => slotRows(targetKeys[0], s)}
                setRows={(s, rows) => setSlotRows(targetKeys[0], s, rows)}
                copySlot={(s) => copySlotToEmpty(targetKeys[0], s)}
                setDescription={(v) => patchDraft(targetKeys[0], (d) => ({ ...d, description: v }))}
              />
            )}
          </div>
        )}

        {/* ═════════ BƯỚC 3 · XEM LẠI & LƯU ═════════ */}
        {step === 2 && cls && (
          <div className="stack" style={{ ['--gap' as string]: '14px' }}>
            <div className="field">
              <label className="label" htmlFor="wp-title">Tiêu đề kế hoạch *</label>
              <input id="wp-title" className="input" value={title} onChange={(e) => setTitle(e.target.value)} placeholder="VD: Giảm cân 4 tuần" />
              {target === 'MANY' && <span className="small muted">Mỗi kế hoạch được thêm tên học viên phía sau, VD “{baseTitle || '…'} — {nameOf(targetKeys[0])}”.</span>}
            </div>

            <ContextBar className={cls.className} schedule={scheduleText} duration={durationMinutes} sessions={inRange.length} from={fromDate} to={toDate} />

            <div className="card" style={{ padding: 0, overflowX: 'auto' }}>
              <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: 14 }}>
                <thead>
                  <tr className="muted small" style={{ textAlign: 'left', borderBottom: '1px solid var(--line)' }}>
                    <th style={{ padding: '10px 14px' }}>Áp dụng cho</th>
                    <th style={{ padding: '10px 14px' }}>Bài / tuần</th>
                    <th style={{ padding: '10px 14px' }}>Buổi trên lịch</th>
                    <th style={{ padding: '10px 14px' }}>Thời gian</th>
                    <th style={{ padding: '10px 14px' }}>Trạng thái</th>
                  </tr>
                </thead>
                <tbody>
                  {targetKeys.map((k) => {
                    const items = flatten(drafts[k]);
                    const r = planRange(items);
                    const sessionsUsed = new Set(items.map((x) => `${x.date} ${x.startTime}`)).size;
                    return (
                      <tr key={k} style={{ borderBottom: '1px solid var(--line)' }}>
                        <td style={{ padding: '10px 14px' }} className="strong">{nameOf(k)}</td>
                        <td style={{ padding: '10px 14px' }}>{draftCount(drafts[k])} bài</td>
                        <td style={{ padding: '10px 14px' }}>{sessionsUsed} buổi</td>
                        <td style={{ padding: '10px 14px' }}>{r ? `${dmy(r.start)} – ${dmy(r.end)}` : '—'}</td>
                        <td style={{ padding: '10px 14px' }}>
                          {isSaved(k) ? <span className="badge badge-success">Đã lưu ✓</span> : <span className="badge badge-neutral">Chưa lưu</span>}
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>

            <span className="small muted">
              Kế hoạch được đặt trạng thái <b>Đang áp dụng</b> và hiện ngay trên lịch tập của học viên.
              {target === 'CLASS' && ' Kế hoạch chung hiện cho mọi học viên của lớp.'}
            </span>
          </div>
        )}
      </div>
    </Dialog>
  );
}

/* ─────────────────────────────────────────────────────────────────────────
 * Thành phần con
 * ───────────────────────────────────────────────────────────────────────── */

function InfoGrid({ items }: { items: Array<[string, string]> }) {
  return (
    <dl className="grid-auto" style={{ ['--min' as string]: '150px', gap: '8px 16px', margin: 0 }}>
      {items.map(([k, v]) => (
        <div key={k} style={{ minWidth: 0 }}>
          <dt className="small muted">{k}</dt>
          <dd className="strong" style={{ margin: 0, fontSize: 14 }}>{v}</dd>
        </div>
      ))}
    </dl>
  );
}

function TargetOption({ value, current, onPick, title, hint }: {
  value: Target; current: Target; onPick: (t: Target) => void; title: string; hint: string;
}) {
  const on = value === current;
  return (
    <button type="button" role="radio" aria-checked={on} onClick={() => onPick(value)}
      style={{
        textAlign: 'left', padding: '12px 14px', borderRadius: 12, cursor: 'pointer',
        border: `2px solid ${on ? 'var(--primary)' : 'var(--line)'}`,
        background: on ? 'var(--primary-soft)' : 'var(--surface)',
      }}>
      <div className="row" style={{ ['--gap' as string]: '8px' }}>
        <span aria-hidden="true" style={{
          width: 16, height: 16, borderRadius: '50%', flex: 'none',
          border: `2px solid ${on ? 'var(--primary)' : 'var(--field)'}`,
          boxShadow: on ? 'inset 0 0 0 3px var(--surface)' : undefined,
          background: on ? 'var(--primary)' : 'transparent',
        }} />
        <span className="strong" style={{ fontSize: 15 }}>{title}</span>
      </div>
      <div className="small muted" style={{ marginTop: 4 }}>{hint}</div>
    </button>
  );
}

function StatusBadge({ saved, count }: { saved: boolean; count: number }) {
  if (saved) return <span className="badge badge-success" style={{ marginTop: 4 }}>Đã lưu ✓</span>;
  if (count > 0) return <span className="badge badge-info" style={{ marginTop: 4 }}>{count} bài</span>;
  return <span className="badge badge-neutral" style={{ marginTop: 4 }}>Chưa có bài</span>;
}

function ContextBar({ className, schedule, duration, sessions, from, to }: {
  className: string; schedule: string; duration: number; sessions: number; from: string; to: string;
}) {
  return (
    <div className="alert alert-info" style={{ alignItems: 'center' }}>
      <CalendarDays size={16} aria-hidden="true" style={{ flex: 'none' }} />
      <span>
        <b>{className}</b> · {schedule}{duration ? ` · ${duration} phút/buổi` : ''} · áp dụng cho <b>{sessions} buổi</b> từ {dmy(from)} đến {dmy(to)}.
        Bài của mỗi buổi trong tuần được lặp lại cho mọi tuần.
      </span>
    </div>
  );
}

/** Hồ sơ học viên — chỉ xem. Muốn đổi mục tiêu/trình độ thì sửa trong hồ sơ. */
function ProfileCard({ member, sport }: { member: UserResponse; sport: string }) {
  const p = member.memberProfile;
  const focus = focusFromGoal(p?.fitnessGoal);
  return (
    <section className="card stack" style={{ ['--gap' as string]: '8px', padding: 14, background: 'var(--surface-2)' }} aria-label={`Hồ sơ ${member.fullName}`}>
      <div className="row-between" style={{ flexWrap: 'wrap', ['--gap' as string]: '8px' }}>
        <span className="eyebrow">Hồ sơ học viên · {member.fullName}</span>
        <span className="small muted">Chỉ xem · sửa trong hồ sơ học viên</span>
      </div>
      <InfoGrid items={[
        ['Mục tiêu', goalText(p?.fitnessGoal)],
        ['Trình độ', levelText(p?.experienceLevel)],
        ...(p?.heightCm || p?.weightKg ? [['Chiều cao · cân nặng', `${p?.heightCm ?? '—'} cm · ${p?.weightKg ?? '—'} kg`] as [string, string]] : []),
      ]} />
      <FocusLine focus={focus} reason={`theo mục tiêu ${goalText(p?.fitnessGoal)}`} sport={sport} />
      {p?.medicalNotes?.trim() && (
        <div className="alert alert-warn">
          <AlertTriangle size={16} aria-hidden="true" style={{ flex: 'none' }} />
          <span><b>Lưu ý sức khoẻ:</b> {p.medicalNotes}</span>
        </div>
      )}
      {!p && <span className="small muted">Học viên chưa khai báo hồ sơ — AI dùng mức Cơ bản, mục tiêu Thể lực chung.</span>}
    </section>
  );
}

function FocusLine({ focus, reason, sport }: { focus: string; reason: string; sport: string }) {
  return (
    <div className="row" style={{ ['--gap' as string]: '8px', flexWrap: 'wrap', alignItems: 'center' }}>
      <Target size={15} aria-hidden="true" />
      <span className="small">
        <b>Trọng tâm: {FOCUS_LABEL[focus]}</b> <span className="muted">— {reason}, trong phạm vi bộ môn {sport}. Muốn điều chỉnh, ghi vào “Yêu cầu của HLV”.</span>
      </span>
    </div>
  );
}

/** Soạn giáo án của một đối tượng: hồ sơ (chỉ xem) + bài tập theo từng buổi trong tuần của lớp. */
function DraftEditor({
  member, classFocus, classSize = 0, sport, slots, duration, draft, saved, rows, setRows, copySlot, setDescription, extraAction,
}: {
  member?: UserResponse;
  classFocus?: { goal: string; count: number } | null;
  classSize?: number;
  sport: string;
  slots: Slot[];
  duration: number;
  draft?: PlanDraft;
  saved: boolean;
  rows: (slotKey: string) => ExerciseDraft[];
  setRows: (slotKey: string, rows: ExerciseDraft[]) => void;
  copySlot: (slotKey: string) => void;
  setDescription: (v: string) => void;
  extraAction?: ReactNode;
}) {
  return (
    <div className="stack" style={{ ['--gap' as string]: '12px', minWidth: 0 }}>
      {member && <ProfileCard member={member} sport={sport} />}
      {classFocus !== undefined && (
        <section className="card" style={{ padding: 14, background: 'var(--surface-2)' }}>
          <FocusLine
            focus={focusFromGoal(classFocus?.goal)}
            reason={classFocus
              ? `theo mục tiêu phổ biến nhất của lớp (${goalText(classFocus.goal)}, ${classFocus.count}/${classSize} học viên)`
              : 'lớp chưa có học viên khai báo mục tiêu'}
            sport={sport} />
        </section>
      )}

      {saved && (
        <div className="alert alert-success"><Check size={16} aria-hidden="true" /><span>Kế hoạch này đã được lưu. Muốn sửa, hãy mở kế hoạch trong danh sách sau khi đóng hộp thoại.</span></div>
      )}

      <div className="row-between" style={{ flexWrap: 'wrap', ['--gap' as string]: '8px' }}>
        <span className="label" style={{ margin: 0 }}>Bài tập theo buổi trong tuần</span>
        <div className="row" style={{ ['--gap' as string]: '6px', alignItems: 'center' }}>
          {draft?.fromAi && <span className="badge badge-lime"><Sparkles size={12} aria-hidden="true" /> AI gợi ý · đã có thể chỉnh</span>}
          {extraAction}
        </div>
      </div>

      {slots.map((s) => {
        const list = rows(s.key);
        const minutes = list.reduce((n, e) => n + (Number(e.minutes) || 0), 0);
        const hasAny = list.some((e) => e.name.trim());
        return (
          <section key={s.key} className="card stack" style={{ ['--gap' as string]: '8px', padding: 12 }} aria-label={`${DAY_LABELS[s.day]} ${s.time}`}>
            <div className="row-between" style={{ flexWrap: 'wrap', ['--gap' as string]: '8px' }}>
              <div className="row" style={{ ['--gap' as string]: '8px', alignItems: 'center', flexWrap: 'wrap' }}>
                <span className="badge badge-info">{DAY_LABELS[s.day]} · {s.time}</span>
                <span className="small muted">lặp lại {s.dates.length} buổi ({dmy(s.dates[0])} – {dmy(s.dates[s.dates.length - 1])})</span>
              </div>
              <div className="row" style={{ ['--gap' as string]: '6px', alignItems: 'center' }}>
                {duration > 0 && minutes > 0 && (
                  <span className={`small ${minutes > duration ? '' : 'muted'}`} style={minutes > duration ? { color: 'var(--danger)' } : undefined}>
                    {minutes}/{duration} phút{minutes > duration ? ' · vượt thời lượng buổi' : ''}
                  </span>
                )}
                {!saved && hasAny && slots.length > 1 && (
                  <button type="button" className="btn btn-sm btn-ghost" onClick={() => copySlot(s.key)} title="Chép bài của buổi này sang các buổi trống">
                    <Copy size={14} aria-hidden="true" /> Chép sang buổi trống
                  </button>
                )}
              </div>
            </div>

            <div style={{ overflowX: 'auto' }}>
              <table style={{ width: '100%', minWidth: 640, borderCollapse: 'collapse', fontSize: 13.5 }}>
                <thead>
                  <tr className="muted small" style={{ textAlign: 'left' }}>
                    <th style={{ padding: '4px 4px' }}>Bài tập</th>
                    <th style={{ padding: '4px 4px', width: 76 }}>Hiệp</th>
                    <th style={{ padding: '4px 4px', width: 76 }}>Lần</th>
                    <th style={{ padding: '4px 4px', width: 76 }}>Phút</th>
                    <th style={{ padding: '4px 4px' }}>Ghi chú</th>
                    <th style={{ width: 36 }} />
                  </tr>
                </thead>
                <tbody>
                  {list.map((e, i) => {
                    const patch = (p: Partial<ExerciseDraft>) => setRows(s.key, list.map((x, j) => (j === i ? { ...x, ...p } : x)));
                    return (
                      <tr key={i}>
                        <td style={{ padding: '3px 4px' }}><input className="input" aria-label="Tên bài tập" disabled={saved} value={e.name} placeholder="VD: Squat" onChange={(ev) => patch({ name: ev.target.value })} /></td>
                        <td style={{ padding: '3px 4px' }}><input className="input" aria-label="Số hiệp" disabled={saved} type="number" min={0} value={e.sets} placeholder="–" onChange={(ev) => patch({ sets: ev.target.value })} /></td>
                        <td style={{ padding: '3px 4px' }}><input className="input" aria-label="Số lần" disabled={saved} type="number" min={0} value={e.reps} placeholder="–" onChange={(ev) => patch({ reps: ev.target.value })} /></td>
                        <td style={{ padding: '3px 4px' }}><input className="input" aria-label="Số phút" disabled={saved} type="number" min={0} value={e.minutes} placeholder="–" onChange={(ev) => patch({ minutes: ev.target.value })} /></td>
                        <td style={{ padding: '3px 4px' }}><input className="input" aria-label="Ghi chú" disabled={saved} value={e.note} onChange={(ev) => patch({ note: ev.target.value })} /></td>
                        <td style={{ padding: '3px 4px' }}>
                          <button type="button" className="icon-btn" aria-label="Xoá bài tập" disabled={saved || list.length === 1}
                            onClick={() => setRows(s.key, list.filter((_, j) => j !== i))}><Trash2 size={15} /></button>
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>
            {!saved && (
              <button type="button" className="btn btn-sm btn-ghost" style={{ alignSelf: 'flex-start' }} onClick={() => setRows(s.key, [...list, emptyExercise()])}>
                <Plus size={14} aria-hidden="true" /> Thêm bài
              </button>
            )}
          </section>
        );
      })}

      <div className="field">
        <label className="label" htmlFor={`wp-desc-${member?.userId ?? 'class'}`}>Mô tả / nhận xét <span className="muted" style={{ fontWeight: 400 }}>(học viên đọc được)</span></label>
        <textarea id={`wp-desc-${member?.userId ?? 'class'}`} className="input" disabled={saved}
          style={{ height: 'auto', minHeight: 56, paddingTop: 10, paddingBottom: 10 }}
          value={draft?.description ?? ''} onChange={(e) => setDescription(e.target.value)}
          placeholder="VD: Tập trung kỹ thuật thở, tăng dần cường độ sau 2 tuần." />
      </div>
    </div>
  );
}
