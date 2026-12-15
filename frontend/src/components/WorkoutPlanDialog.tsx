import { useEffect, useMemo, useRef, useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CalendarPlus, Copy, Plus, Search, Sparkles, StickyNote, Trash2 } from 'lucide-react';
import { aiApi, catalogApi, coachApi } from '../api/endpoints';
import { errorMessage } from '../api/client';
import type { AiClassRecommendationResponse, AiExercise, AiStudentPlan, AiWorkoutRecommendationResponse, CreateWorkoutPlanRequest, WorkoutPlanExercise } from '../api/types';
import { addDays, dmy, hm, parseDateOnly, toDateOnly } from '../lib/format';
import { Dialog, Spinner, useToast } from './ui';
import { DAY_LABELS, dayCodeOfDate } from './WorkoutSchedule';

/** Học viên tối thiểu để chọn sẵn người nhận kế hoạch (mở từ hồ sơ học viên). */
export interface PlanMemberOption { userId: number; fullName: string }

type TargetKind = 'CLASS' | 'MEMBERS';

interface ExerciseDraft {
  name: string;
  sets: string;
  reps: string;
  minutes: string;
}

interface SessionDraft {
  id: number;
  date: string;
  startTime: string;
  note: string;
  exercises: ExerciseDraft[];
  /** Lấy từ lịch lớp (true) hay HLV tự thêm (tập bù / buổi ngoài lịch). */
  fromSchedule: boolean;
}

const emptyExercise = (): ExerciseDraft => ({ name: '', sets: '', reps: '', minutes: '' });const hasExercise = (s: SessionDraft) => s.exercises.some((e) => e.name.trim());
const sessionKey = (s: Pick<SessionDraft, 'date' | 'startTime'>) => `${s.date}|${s.startTime}`;
const DEFAULT_TIME = '18:00';
const DEFAULT_WEEKS = 4;
const MAX_RANGE_DAYS = 90;

const AI_DAY_ORDER = ['MON', 'TUE', 'WED', 'THU', 'FRI', 'SAT', 'SUN'];
function groupAiByDay(exercises: AiExercise[]): Array<[string, AiExercise[]]> {
  const map = new Map<string, AiExercise[]>();
  for (const e of exercises) {
    const k = e.dayOfWeek || 'OTHER';
    if (!map.has(k)) map.set(k, []);
    map.get(k)!.push(e);
  }
  return [...map.entries()].sort((a, b) => AI_DAY_ORDER.indexOf(a[0]) - AI_DAY_ORDER.indexOf(b[0]));
}
function aiMeta(e: AiExercise): string {
  const parts: string[] = [];
  if (e.sets) parts.push(`${e.sets} hiệp`);
  if (e.reps) parts.push(`${e.reps} lần`);
  if (e.durationMinutes) parts.push(`${e.durationMinutes} phút`);
  return parts.join(' · ') || '—';
}

/** Nhóm bài của 1 học viên theo thứ (giữ index gốc để sửa/xoá). */
function groupStudentExercises(exercises: AiExercise[]): Array<{ day: string; items: Array<{ e: AiExercise; i: number }> }> {
  const buckets = new Map<string, Array<{ e: AiExercise; i: number }>>();
  exercises.forEach((e, i) => {
    const day = e.dayOfWeek && AI_DAY_ORDER.includes(e.dayOfWeek) ? e.dayOfWeek : 'MON';
    if (!buckets.has(day)) buckets.set(day, []);
    buckets.get(day)!.push({ e, i });
  });
  return [...buckets.entries()]
    .sort((a, b) => AI_DAY_ORDER.indexOf(a[0]) - AI_DAY_ORDER.indexOf(b[0]))
    .map(([day, items]) => ({ day, items }));
}

/**
 * Tạo kế hoạch tập:
 * 1. Chọn lớp HLV dạy.
 * 2. Áp dụng cho cả lớp, hoặc tick 1 / nhiều học viên của lớp (mỗi người 1 kế hoạch riêng).
 * 3. Buổi tập tự lấy từ lịch học của lớp trong khoảng ngày đã chọn; HLV nhập bài cho từng buổi,
 *    có thể bỏ buổi hoặc thêm buổi ngoài lịch (tập bù).
 */
export function CreateWorkoutPlanDialog({ onClose, initialMember }: {
  onClose: () => void;
  initialMember?: PlanMemberOption | null;
}) {
  const toast = useToast();
  const qc = useQueryClient();
  const idRef = useRef(1);

  const today = toDateOnly(new Date());

  const [classId, setClassId] = useState('');
  const [targetKind, setTargetKind] = useState<TargetKind>(initialMember ? 'MEMBERS' : 'CLASS');
  const [selected, setSelected] = useState<number[]>(initialMember ? [initialMember.userId] : []);
  const [search, setSearch] = useState('');

  const [title, setTitle] = useState('');
  const [description, setDescription] = useState('');

  const [fromDate, setFromDate] = useState(today);
  const [toDate, setToDate] = useState(toDateOnly(addDays(new Date(), DEFAULT_WEEKS * 7 - 1)));
  const [sessions, setSessions] = useState<SessionDraft[]>([]);

  // AI gợi ý (theo từng học viên): mục tiêu/trình độ/hướng + đánh giá & yêu cầu của HLV.
  const [aiMemberId, setAiMemberId] = useState<number | ''>('');
  const [aiGoal, setAiGoal] = useState('');
  const [aiLevel, setAiLevel] = useState('');
  const [aiFocus, setAiFocus] = useState('MIXED');
  const [aiDays, setAiDays] = useState(3);
  const [aiNotes, setAiNotes] = useState('');
  const [aiResult, setAiResult] = useState<AiWorkoutRecommendationResponse>();
  const [aiMode, setAiMode] = useState<'CLASS' | 'MEMBER'>('CLASS');
  const [aiClassResult, setAiClassResult] = useState<AiClassRecommendationResponse>();
  const [aiStudents, setAiStudents] = useState<AiStudentPlan[]>([]);
  const [selStudentId, setSelStudentId] = useState<number | null>(null);

  const classesQ = useQuery({ queryKey: ['coach-my-classes'], queryFn: coachApi.myClasses });
  const classes = classesQ.data ?? [];
  const classIdNum = classId ? Number(classId) : null;

  const classMembersQ = useQuery({
    queryKey: ['coach-class-members', classIdNum],
    queryFn: () => coachApi.classMembers(classIdNum!),
    enabled: classIdNum != null,
  });
  const classMembers = classMembersQ.data ?? [];

  const memberList = useMemo(() => {
    const kw = search.trim().toLowerCase();
    if (!kw) return classMembers;
    return classMembers.filter((u) =>
      u.fullName.toLowerCase().includes(kw) || u.phone.includes(kw) || (u.email ?? '').toLowerCase().includes(kw));
  }, [classMembers, search]);

  // Chỉ tính học viên đã tick mà thuộc lớp đang chọn (đổi lớp qua lại không mất lựa chọn).
  const selectedInClass = useMemo(() => {
    const ids = new Set(classMembers.map((m) => m.userId));
    return selected.filter((id) => ids.has(id));
  }, [selected, classMembers]);

  const initialMemberMissing = initialMember != null && classMembersQ.data != null
    && !classMembersQ.data.some((m) => m.userId === initialMember.userId);

  const rangeDays = fromDate && toDate
    ? Math.round((parseDateOnly(toDate).getTime() - parseDateOnly(fromDate).getTime()) / 86_400_000)
    : -1;
  const rangeError = !fromDate || !toDate
    ? 'Hãy chọn ngày bắt đầu và ngày kết thúc.'
    : rangeDays < 0
    ? 'Ngày kết thúc phải sau ngày bắt đầu.'
    : rangeDays > MAX_RANGE_DAYS ? `Khoảng ngày tối đa ${MAX_RANGE_DAYS} ngày.` : null;

  const scheduleQ = useQuery({
    queryKey: ['coach-class-schedule', classIdNum, fromDate, toDate],
    queryFn: () => catalogApi.mySchedule({
      classId: classIdNum!,
      fromDate: parseDateOnly(fromDate).toISOString(),
      toDate: addDays(parseDateOnly(toDate), 1).toISOString(),
      pageSize: 100,
    }),
    enabled: classIdNum != null && !rangeError,
  });

  const scheduleTruncated = scheduleQ.data != null
    && scheduleQ.data.pagination.totalCount > scheduleQ.data.items.length;

  // Buổi của lịch lớp mà HLV đã bỏ: không thêm lại khi lịch được tải lại (refetch khi quay lại tab).
  const dismissedRef = useRef(new Set<string>());

  // Đổ buổi học của lớp vào danh sách buổi tập; giữ bài đã nhập nếu buổi trùng ngày + giờ,
  // giữ các buổi HLV tự thêm.
  useEffect(() => {
    if (!scheduleQ.data) return;
    const classSessions = scheduleQ.data.items
      .filter((s) => s.status !== 'CANCELLED')
      .sort((a, b) => a.startTime.localeCompare(b.startTime));
    setSessions((prev) => {
      const byKey = new Map(prev.map((s) => [sessionKey(s), s] as const));
      const seen = new Set<string>();
      const fromSchedule: SessionDraft[] = [];
      for (const cs of classSessions) {
        const date = toDateOnly(new Date(cs.startTime));
        const startTime = hm(cs.startTime);
        const key = sessionKey({ date, startTime });
        if (seen.has(key) || dismissedRef.current.has(key)) continue;
        seen.add(key);
        const old = byKey.get(key);
        fromSchedule.push(old
          ? { ...old, fromSchedule: true }
          : { id: idRef.current++, date, startTime, note: '', exercises: [emptyExercise()], fromSchedule: true });
      }
      const scheduleKeys = new Set(fromSchedule.map(sessionKey));
      const manual = prev.filter((s) => !s.fromSchedule && !scheduleKeys.has(sessionKey(s)));
      return [...fromSchedule, ...manual].sort((a, b) => sessionKey(a).localeCompare(sessionKey(b)));
    });
  }, [scheduleQ.data]);

  function pickClass(value: string) {
    setClassId(value);
    setSearch('');
    // Lịch lớp cũ không còn đúng; giữ lại buổi HLV tự thêm.
    dismissedRef.current = new Set();
    setSessions((xs) => xs.filter((s) => !s.fromSchedule));
  }

  const create = useMutation({
    mutationFn: (body: CreateWorkoutPlanRequest) => coachApi.workoutPlans.create(body),
    onSuccess: (plans) => {
      toast(plans.length > 1
        ? `Đã tạo ${plans.length} kế hoạch (mỗi học viên 1 bản) và đưa lên lịch tập.`
        : 'Đã tạo kế hoạch và đưa lên lịch tập.');
      qc.invalidateQueries({ queryKey: ['coach-plans'] });
      for (const plan of plans) {
        if (plan.memberId != null) {
          qc.invalidateQueries({ queryKey: ['coach-member-plans', plan.memberId] });
          qc.invalidateQueries({ queryKey: ['coach-member-schedule', plan.memberId] });
        }
        if (plan.classId != null) qc.invalidateQueries({ queryKey: ['coach-class-plans', plan.classId] });
        // Kế hoạch cả lớp hiện trên lịch của mọi học viên trong lớp.
        if (plan.memberId == null) qc.invalidateQueries({ queryKey: ['coach-member-schedule'] });
      }
      onClose();
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const recommend = useMutation({
    mutationFn: () => aiApi.recommendForMember({
      memberId: Number(aiMemberId),
      daysPerWeek: aiDays,
      focus: aiFocus,
      goal: aiGoal || undefined,
      level: aiLevel || undefined,
      notes: aiNotes.trim() || undefined,
    }),
    onSuccess: (r) => { setAiResult(r); toast('AI đã gợi ý kế hoạch. Xem lại rồi bấm “Áp dụng vào buổi tập”.'); },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const recommendClass = useMutation({
    mutationFn: () => aiApi.recommendForClass({
      classId: classIdNum!,
      daysPerWeek: aiDays,
      focus: aiFocus,
      notes: aiNotes.trim() || undefined,
    }),
    onSuccess: (r) => {
      // Hỗ trợ cả cấu trúc mới (students) lẫn cũ (members) để chắc chắn có dữ liệu hiển thị.
      const rawStudents: AiStudentPlan[] = Array.isArray(r?.students) && r.students.length > 0
        ? r.students
        : Array.isArray((r as any)?.members)
          ? (r as any).members.map((m: any) => ({
              memberId: m.memberId,
              fullName: m.fullName,
              registeredSessions: m.registeredSessions ?? 0,
              existingPlans: m.existingPlans ?? 0,
              conflictCount: m.conflictCount ?? 0,
              rationale: '',
              exercises: m.exercises ?? [],
            }))
          : [];
      const students = rawStudents.map((s) => ({ ...s, exercises: (s.exercises ?? []).map((e) => ({ ...e })) }));
      setAiClassResult(r);
      setAiStudents(students);
      setSelStudentId(students[0]?.memberId ?? null);
      toast(students.length > 0
        ? `AI đã tạo kế hoạch riêng cho ${students.length} học viên. Chọn từng người để xem/chỉnh rồi lưu.`
        : 'AI chưa trả về kế hoạch. Kiểm tra đã có học viên trong lớp và API đã khởi động lại với key mới.');
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  function patchStudentExercise(memberId: number, index: number, patch: Partial<AiExercise>) {
    setAiStudents((xs) => xs.map((s) => (s.memberId === memberId
      ? { ...s, exercises: s.exercises.map((e, i) => (i === index ? { ...e, ...patch } : e)) }
      : s)));
  }
  function addStudentExercise(memberId: number, day = 'MON') {
    setAiStudents((xs) => xs.map((s) => (s.memberId === memberId
      ? { ...s, exercises: [...s.exercises, { dayOfWeek: day, exerciseName: '', sets: null, reps: null, durationMinutes: null, note: null }] }
      : s)));
  }
  function removeStudentExercise(memberId: number, index: number) {
    setAiStudents((xs) => xs.map((s) => (s.memberId === memberId
      ? { ...s, exercises: s.exercises.filter((_, i) => i !== index) }
      : s)));
  }

  /** Chuyển bài AI của 1 học viên thành danh sách bài có ngày (map thứ → buổi của lớp). */
  function flatFromStudent(exercises: AiExercise[]): WorkoutPlanExercise[] {
    const sessionDates = sessions
      .filter((s) => s.date)
      .map((s) => ({ date: s.date, startTime: s.startTime, day: dayCodeOfDate(s.date) }));
    return exercises
      .filter((e) => e.exerciseName.trim())
      .map((e) => {
        const match = sessionDates.find((sd) => sd.day === e.dayOfWeek);
        const date = match?.date ?? fromDate;
        const st = match?.startTime || e.startTime || DEFAULT_TIME;
        return {
          date,
          startTime: st.length === 5 ? `${st}:00` : st,
          dayNote: null,
          dayOfWeek: e.dayOfWeek || dayCodeOfDate(date),
          exerciseName: e.exerciseName.trim(),
          sets: e.sets ?? null,
          reps: e.reps ?? null,
          durationMinutes: e.durationMinutes ?? null,
          notes: e.note ?? null,
        } as WorkoutPlanExercise;
      });
  }

  const saveOneStudent = useMutation({
    mutationFn: (memberId: number) => {
      const st = aiStudents.find((s) => s.memberId === memberId);
      if (!st) throw new Error('Không tìm thấy học viên.');
      return coachApi.workoutPlans.create({
        classId: classIdNum,
        memberIds: [memberId],
        title: `${title.trim() || 'Kế hoạch AI'} — ${st.fullName}`,
        description: st.rationale?.trim() || null,
        startDate: range?.start ?? null,
        endDate: range?.end ?? null,
        status: 'ACTIVE',
        exercises: flatFromStudent(st.exercises),
      });
    },
    onSuccess: () => {
      toast('Đã lưu kế hoạch cho học viên.');
      qc.invalidateQueries({ queryKey: ['coach-plans'] });
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const saveAllStudents = useMutation({
    mutationFn: async () => {
      let n = 0;
      for (const st of aiStudents) {
        if (flatFromStudent(st.exercises).length === 0) continue;
        await coachApi.workoutPlans.create({
          classId: classIdNum,
          memberIds: [st.memberId],
          title: `${title.trim() || 'Kế hoạch AI'} — ${st.fullName}`,
          description: st.rationale?.trim() || null,
          startDate: range?.start ?? null,
          endDate: range?.end ?? null,
          status: 'ACTIVE',
          exercises: flatFromStudent(st.exercises),
        });
        n++;
      }
      return n;
    },
    onSuccess: (n) => {
      toast(n > 0 ? `Đã lưu ${n} kế hoạch cho các học viên.` : 'Không có buổi nào để lưu.');
      qc.invalidateQueries({ queryKey: ['coach-plans'] });
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  /** Đổ bài tập AI gợi ý vào các buổi: khớp theo thứ; buổi không khớp thứ thì chia đều theo thứ tự. */
  function applyExercisesToSessions(exercises: AiExercise[], who: string, summary: string, rationale: string) {
    const byDay = new Map<string, AiExercise[]>();
    for (const e of exercises) {
      const k = e.dayOfWeek || 'OTHER';
      if (!byDay.has(k)) byDay.set(k, []);
      byDay.get(k)!.push(e);
    }
    const dayPlans = [...byDay.values()];
    if (dayPlans.length === 0) { toast('Gợi ý AI rỗng, thử lại.', 'error'); return; }
    let idx = 0;
    setSessions((xs) => xs.map((s) => {
      const code = dayCodeOfDate(s.date);
      const plan = byDay.get(code ?? '') ?? dayPlans[idx++ % dayPlans.length];
      return {
        ...s,
        exercises: plan.map((e) => ({
          name: e.exerciseName,
          sets: e.sets != null ? String(e.sets) : '',
          reps: e.reps != null ? String(e.reps) : '',
          minutes: e.durationMinutes != null ? String(e.durationMinutes) : '',
        })),
      };
    }));
    if (!title.trim()) setTitle(`Kế hoạch AI — ${who}`);
    if (!description.trim()) setDescription(`${summary} ${rationale}`.trim());
    toast('Đã áp dụng gợi ý AI vào các buổi. HLV chỉnh lại rồi bấm Tạo.');
  }
  function applyAiPlan() {
    if (aiResult) applyExercisesToSessions(aiResult.exercises, aiResult.memberName, aiResult.summary, aiResult.rationale);
  }

  const validSessions = useMemo(() => sessions.filter((s) => s.date && hasExercise(s)), [sessions]);
  const emptySessionCount = sessions.length - validSessions.length;

  const flatExercises: WorkoutPlanExercise[] = useMemo(() => validSessions.flatMap((s) =>
    s.exercises
      .filter((e) => e.name.trim())
      .map((e) => ({
        date: s.date,
        // TimeOnly của .NET cần "HH:mm:ss"; input type=time trả "HH:mm".
        startTime: s.startTime ? (s.startTime.length === 5 ? `${s.startTime}:00` : s.startTime) : null,
        dayNote: s.note.trim() || null,
        dayOfWeek: dayCodeOfDate(s.date),
        exerciseName: e.name.trim(),
        sets: e.sets ? Number(e.sets) : null,
        reps: e.reps ? Number(e.reps) : null,
        durationMinutes: e.minutes ? Number(e.minutes) : null,
        notes: null,
      }))), [validSessions]);

  const range = useMemo(() => {
    const dates = validSessions.map((s) => s.date).sort();
    return dates.length ? { start: dates[0], end: dates[dates.length - 1] } : null;
  }, [validSessions]);

  const targetValid = classIdNum != null && (targetKind === 'CLASS' || selectedInClass.length > 0);
  const canSubmit = title.trim().length > 0 && targetValid && flatExercises.length > 0;

  function toggleMember(id: number) {
    setSelected((xs) => (xs.includes(id) ? xs.filter((x) => x !== id) : [...xs, id]));
  }

  const allVisibleSelected = memberList.length > 0 && memberList.every((m) => selected.includes(m.userId));
  function toggleAllVisible() {
    const ids = memberList.map((m) => m.userId);
    setSelected((xs) => (allVisibleSelected
      ? xs.filter((id) => !ids.includes(id))
      : [...new Set([...xs, ...ids])]));
  }

  function patchSession(id: number, patch: Partial<SessionDraft>) {
    setSessions((xs) => xs.map((s) => (s.id === id ? { ...s, ...patch } : s)));
  }

  function patchExercise(sessionId: number, index: number, patch: Partial<ExerciseDraft>) {
    setSessions((xs) => xs.map((s) => s.id === sessionId
      ? { ...s, exercises: s.exercises.map((e, i) => (i === index ? { ...e, ...patch } : e)) }
      : s));
  }

  function addExercise(sessionId: number) {
    setSessions((xs) => xs.map((s) => (s.id === sessionId ? { ...s, exercises: [...s.exercises, emptyExercise()] } : s)));
  }

  function removeExercise(sessionId: number, index: number) {
    setSessions((xs) => xs.map((s) => s.id === sessionId
      ? { ...s, exercises: s.exercises.filter((_, i) => i !== index) }
      : s));
  }

  /** Chép bài của một buổi sang các buổi chưa nhập bài (không ghi đè buổi đã có). */
  function copyToEmpty(sessionId: number) {
    setSessions((xs) => {
      const src = xs.find((s) => s.id === sessionId);
      if (!src) return xs;
      const exercises = src.exercises.filter((e) => e.name.trim());
      return xs.map((s) => (s.id !== sessionId && !hasExercise(s)
        ? { ...s, exercises: exercises.map((e) => ({ ...e })) }
        : s));
    });
  }

  function addManualSession() {
    setSessions((xs) => {
      const last = xs[xs.length - 1];
      const base = last?.date ? addDays(parseDateOnly(last.date), 1) : parseDateOnly(fromDate || today);
      return [...xs, {
        id: idRef.current++, date: toDateOnly(base), startTime: last?.startTime || DEFAULT_TIME,
        note: 'Tập bù', exercises: [emptyExercise()], fromSchedule: false,
      }];
    });
  }

  function removeSession(id: number) {
    const target = sessions.find((s) => s.id === id);
    if (target?.fromSchedule) dismissedRef.current.add(sessionKey(target));
    setSessions((xs) => xs.filter((s) => s.id !== id));
  }

  function submit(e: FormEvent) {
    e.preventDefault();
    if (!canSubmit) {
      toast(classIdNum == null
        ? 'Hãy chọn lớp.'
        : targetKind === 'MEMBERS' && selectedInClass.length === 0
          ? 'Hãy chọn ít nhất 1 học viên, hoặc áp dụng cho cả lớp.'
          : 'Cần nhập tiêu đề và bài tập cho ít nhất 1 buổi.', 'error');
      return;
    }
    create.mutate({
      classId: classIdNum,
      memberIds: targetKind === 'MEMBERS' ? selectedInClass : null,
      title: title.trim(),
      description: description.trim() || null,
      startDate: range?.start ?? null,
      endDate: range?.end ?? null,
      status: 'ACTIVE',
      exercises: flatExercises,
    });
  }

  const submitLabel = targetKind === 'MEMBERS' && selectedInClass.length > 1
    ? `Tạo ${selectedInClass.length} kế hoạch & đưa lên lịch`
    : 'Tạo & đưa lên lịch';

  return (
    <Dialog open wide onClose={onClose} title="Tạo kế hoạch tập luyện"
      actions={<>
        <button type="button" className="btn btn-ghost" onClick={onClose}>Huỷ</button>
        <button type="submit" form="plan-form" className="btn btn-primary" disabled={create.isPending}>
          {create.isPending ? <Spinner /> : <Plus size={16} aria-hidden="true" />} {submitLabel}
        </button>
      </>}>
      <form id="plan-form" className="stack" onSubmit={submit} noValidate style={{ ['--gap' as string]: '12px' }}>
        <div className="field">
          <label className="label" htmlFor="wp-title">Tiêu đề *</label>
          <input id="wp-title" className="input" value={title} onChange={(e) => setTitle(e.target.value)} placeholder="Ví dụ: Giảm cân 4 tuần" />
        </div>

        {/* 1. Lớp */}
        <div className="field">
          <label className="label" htmlFor="wp-class">Lớp *</label>
          <select id="wp-class" className="select" value={classId} onChange={(e) => pickClass(e.target.value)}>
            <option value="">— Chọn lớp bạn dạy —</option>
            {classes.map((c) => <option key={c.classId} value={c.classId}>{c.className} ({c.memberCount} học viên)</option>)}
          </select>
          {classesQ.isSuccess && classes.length === 0 && <span className="small muted">Bạn chưa được phân công lớp nào.</span>}
        </div>

        {/* 2. Đối tượng */}
        {classIdNum != null && (
          <div className="field">
            <label className="label">Áp dụng cho *</label>
            <div className="segmented" role="group" aria-label="Đối tượng áp dụng">
              <button type="button" aria-pressed={targetKind === 'CLASS'} onClick={() => setTargetKind('CLASS')}>Cả lớp</button>
              <button type="button" aria-pressed={targetKind === 'MEMBERS'} onClick={() => setTargetKind('MEMBERS')}>Chọn học viên</button>
            </div>

            {targetKind === 'CLASS' ? (
              <span className="small muted">Mọi học viên của lớp đều thấy kế hoạch, kể cả người vào lớp sau.</span>
            ) : (
              <div className="stack" style={{ ['--gap' as string]: '8px', marginTop: 8 }}>
                {initialMemberMissing && (
                  <span className="small" style={{ color: 'var(--danger)' }}>
                    {initialMember!.fullName} không học lớp này. Hãy chọn lớp khác.
                  </span>
                )}
                <div className="row" style={{ ['--gap' as string]: '8px', flexWrap: 'nowrap' }}>
                  <Search size={16} aria-hidden="true" style={{ flex: 'none' }} />
                  <input className="input" placeholder="Tìm theo tên/SĐT trong lớp" value={search} onChange={(e) => setSearch(e.target.value)} />
                </div>

                {classMembersQ.isLoading && <span className="small muted">Đang tải học viên…</span>}
                {classMembersQ.isSuccess && classMembers.length === 0 && (
                  <span className="small muted">Lớp chưa có học viên nào đặt buổi.</span>
                )}

                {classMembers.length > 0 && (
                  <div className="stack" style={{ ['--gap' as string]: '2px', maxHeight: 220, overflowY: 'auto', border: '1px solid var(--line-soft)', borderRadius: 10, padding: 8 }}>
                    {memberList.length === 0 ? (
                      <span className="small muted">Không tìm thấy học viên phù hợp.</span>
                    ) : (
                      <label className="row" style={{ ['--gap' as string]: '8px', padding: '8px 8px', cursor: 'pointer', borderBottom: '1px solid var(--line-soft)' }}>
                        <input type="checkbox" checked={allVisibleSelected} onChange={toggleAllVisible} />
                        <span className="strong" style={{ fontSize: 14 }}>Chọn tất cả ({memberList.length})</span>
                      </label>
                    )}
                    {memberList.map((m) => {
                      const checked = selected.includes(m.userId);
                      return (
                        <label key={m.userId} className="row" style={{ ['--gap' as string]: '8px', padding: '8px 8px', borderRadius: 8, cursor: 'pointer', background: checked ? 'var(--primary-soft)' : 'transparent' }}>
                          <input type="checkbox" checked={checked} onChange={() => toggleMember(m.userId)} />
                          <span className="strong" style={{ fontSize: 14 }}>{m.fullName}</span>
                          <span className="small muted">{m.phone}</span>
                        </label>
                      );
                    })}
                  </div>
                )}
                {selectedInClass.length > 0 && (
                  <span className="small muted">
                    Đã chọn {selectedInClass.length} học viên{selectedInClass.length > 1 ? ' — mỗi người nhận 1 kế hoạch riêng, sửa riêng được.' : '.'}
                  </span>
                )}
              </div>
            )}
          </div>
        )}

        {/* AI gợi ý theo từng học viên */}
        {classIdNum != null && (
          <div className="card stack" style={{ ['--gap' as string]: '10px' }}>
            <div className="row-between" style={{ flexWrap: 'wrap', ['--gap' as string]: '8px' }}>
              <span className="label" style={{ margin: 0 }}><Sparkles size={14} aria-hidden="true" style={{ verticalAlign: -2 }} /> AI gợi ý kế hoạch</span>
              <div className="segmented" role="group" aria-label="Phạm vi gợi ý AI">
                <button type="button" aria-pressed={aiMode === 'CLASS'} onClick={() => setAiMode('CLASS')}>Cả lớp</button>
                <button type="button" aria-pressed={aiMode === 'MEMBER'} onClick={() => setAiMode('MEMBER')}>Một học viên</button>
              </div>
            </div>
            <div className="grid-auto" style={{ ['--min' as string]: '150px' }}>
              {aiMode === 'MEMBER' && (
              <div className="field">
                <label className="label" style={{ fontSize: 12 }}>Học viên</label>
                <select className="select" value={aiMemberId} onChange={(e) => setAiMemberId(e.target.value ? Number(e.target.value) : '')}>
                  <option value="">— Chọn học viên —</option>
                  {classMembers.map((m) => <option key={m.userId} value={m.userId}>{m.fullName}</option>)}
                </select>
              </div>
              )}
              {aiMode === 'MEMBER' && (
              <div className="field">
                <label className="label" style={{ fontSize: 12 }}>Mục tiêu</label>
                <select className="select" value={aiGoal} onChange={(e) => setAiGoal(e.target.value)}>
                  <option value="">Theo hồ sơ</option>
                  <option value="WEIGHT_LOSS">Giảm cân</option>
                  <option value="MUSCLE_GAIN">Tăng cơ</option>
                  <option value="STRENGTH">Sức mạnh</option>
                  <option value="ENDURANCE">Sức bền</option>
                  <option value="FLEXIBILITY">Dẻo dai</option>
                </select>
              </div>
              )}
              {aiMode === 'MEMBER' && (
              <div className="field">
                <label className="label" style={{ fontSize: 12 }}>Trình độ</label>
                <select className="select" value={aiLevel} onChange={(e) => setAiLevel(e.target.value)}>
                  <option value="">Theo hồ sơ</option>
                  <option value="BEGINNER">Mới bắt đầu</option>
                  <option value="INTERMEDIATE">Trung cấp</option>
                  <option value="ADVANCED">Nâng cao</option>
                </select>
              </div>
              )}
              <div className="field">
                <label className="label" style={{ fontSize: 12 }}>Trọng tâm</label>
                <select className="select" value={aiFocus} onChange={(e) => setAiFocus(e.target.value)}>
                  <option value="MIXED">Tổng hợp</option>
                  <option value="STRENGTH">Sức mạnh</option>
                  <option value="CARDIO">Cardio</option>
                  <option value="FLEXIBILITY">Dẻo dai</option>
                  <option value="BALANCE">Thăng bằng</option>
                </select>
              </div>
              <div className="field">
                <label className="label" style={{ fontSize: 12 }}>Số buổi/tuần</label>
                <select className="select" value={aiDays} onChange={(e) => setAiDays(Number(e.target.value))}>
                  {[1, 2, 3, 4, 5, 6, 7].map((n) => <option key={n} value={n}>{n} buổi</option>)}
                </select>
              </div>
            </div>
            <div className="field">
              <label className="label" style={{ fontSize: 12 }}>Đánh giá &amp; yêu cầu của HLV</label>
              <textarea className="input" style={{ height: 'auto', minHeight: 52, paddingTop: 10, paddingBottom: 10 }}
                value={aiNotes} onChange={(e) => setAiNotes(e.target.value)}
                placeholder="VD: vai yếu tránh động tác nặng vai; muốn tăng cardio nhẹ nhàng; ưu tiên giảm mỡ bụng…" />
            </div>
            <div className="row-between" style={{ flexWrap: 'wrap', ['--gap' as string]: '8px' }}>
              <span className="small muted">{aiMode === 'MEMBER' ? (aiMemberId ? 'AI sẽ tạo kế hoạch mẫu cho học viên đã chọn.' : 'Chọn học viên để gợi ý.') : 'AI sẽ tạo giáo án chung cho cả lớp.'}</span>
              <button type="button" className="btn btn-primary" disabled={(aiMode === 'MEMBER' ? !aiMemberId : !classIdNum) || (aiMode === 'MEMBER' ? recommend.isPending : recommendClass.isPending)} onClick={() => (aiMode === 'MEMBER' ? recommend.mutate() : recommendClass.mutate())}>
                {(aiMode === 'MEMBER' ? recommend.isPending : recommendClass.isPending) ? <Spinner label="AI đang tạo" /> : <Sparkles size={16} aria-hidden="true" />} AI gợi ý
              </button>
            </div>

            {aiMode === 'CLASS' && aiClassResult && (
              <div className="stack" style={{ ['--gap' as string]: '10px', borderTop: '1px solid var(--line-soft)', paddingTop: 10 }}>
                <div className="row-between" style={{ flexWrap: 'wrap', ['--gap' as string]: '8px' }}>
                  <span className="strong">{aiClassResult.className} · {aiClassResult.daysPerWeek} buổi/tuần · {aiClassResult.level}</span>
                  <div className="row" style={{ gap: 8, flexWrap: 'wrap' }}>
                    <select className="select" style={{ minWidth: 190 }} value={selStudentId ?? ''}
                      onChange={(e) => setSelStudentId(Number(e.target.value) || null)}>
                      {aiStudents.map((s) => <option key={s.memberId} value={s.memberId}>{s.fullName} ({s.exercises.length} bài)</option>)}
                    </select>
                    <button type="button" className="btn btn-secondary" disabled={saveAllStudents.isPending}
                      onClick={() => saveAllStudents.mutate()}>
                      {saveAllStudents.isPending ? <Spinner /> : null} Lưu tất cả
                    </button>
                  </div>
                </div>

                {aiStudents.map((s) => s.memberId === selStudentId && (
                  <div key={s.memberId} className="stack" style={{ ['--gap' as string]: '8px' }}>
                    <div className="row" style={{ gap: 6, flexWrap: 'wrap', alignItems: 'center' }}>
                      <span className="badge badge-neutral">{s.registeredSessions} buổi đã đăng ký</span>
                      {s.existingPlans > 0 && <span className="badge badge-neutral">{s.existingPlans} KH riêng</span>}
                      {s.conflictCount > 0 && <span className="badge badge-danger">{s.conflictCount} trùng giờ</span>}
                      <button type="button" className="btn btn-sm btn-primary" style={{ marginLeft: 'auto' }}
                        disabled={saveOneStudent.isPending} onClick={() => saveOneStudent.mutate(s.memberId)}>
                        {saveOneStudent.isPending ? <Spinner /> : null} Lưu học viên này
                      </button>
                    </div>
                    {s.rationale && <span className="small muted">AI: {s.rationale}</span>}

                    <div className="stack" style={{ ['--gap' as string]: '8px' }}>
                      {groupStudentExercises(s.exercises).map(({ day, items }) => (
                        <div key={day} className="stack" style={{ ['--gap' as string]: '4px' }}>
                          <div className="row-between" style={{ alignItems: 'center' }}>
                            <span className="eyebrow" style={{ margin: 0 }}>{DAY_LABELS[day as keyof typeof DAY_LABELS] ?? day}</span>
                            <button type="button" className="btn btn-sm btn-ghost" onClick={() => addStudentExercise(s.memberId, day)}>
                              <Plus size={14} aria-hidden="true" /> Thêm bài
                            </button>
                          </div>
                          <div style={{ overflowX: 'auto', minWidth: '100%' }}>
                            <table style={{ minWidth: 720, borderCollapse: 'collapse', fontSize: 12.5 }}>
                              <thead>
                                <tr className="muted" style={{ textAlign: 'left' }}>
                                  <th style={{ padding: '4px 4px', minWidth: 140 }}>Bài tập</th>
                                  <th style={{ padding: '4px 6px', width: 80 }}>Hiệp</th>
                                  <th style={{ padding: '4px 6px', width: 80 }}>Lần</th>
                                  <th style={{ padding: '4px 6px', width: 80 }}>Phút</th>
                                  <th style={{ padding: '4px 4px', minWidth: 120 }}>Ghi chú</th>
                                  <th style={{ padding: '4px 4px', width: 34 }} />
                                </tr>
                              </thead>
                              <tbody>
                                {items.map(({ e, i }) => (
                                  <tr key={i}>
                                    <td style={{ padding: '3px 4px', minWidth: 140 }}>
                                      <input className="input" style={{ minWidth: 120 }} value={e.exerciseName} onChange={(ev) => patchStudentExercise(s.memberId, i, { exerciseName: ev.target.value })} />
                                    </td>
                                    <td style={{ padding: '3px 6px' }}>
                                      <input className="input" style={{ minWidth: 72 }} type="number" min={0} placeholder="–" value={e.sets ?? ''} onChange={(ev) => patchStudentExercise(s.memberId, i, { sets: ev.target.value ? Number(ev.target.value) : null })} />
                                    </td>
                                    <td style={{ padding: '3px 6px' }}>
                                      <input className="input" style={{ minWidth: 72 }} type="number" min={0} placeholder="–" value={e.reps ?? ''} onChange={(ev) => patchStudentExercise(s.memberId, i, { reps: ev.target.value ? Number(ev.target.value) : null })} />
                                    </td>
                                    <td style={{ padding: '3px 6px' }}>
                                      <input className="input" style={{ minWidth: 72 }} type="number" min={0} placeholder="–" value={e.durationMinutes ?? ''} onChange={(ev) => patchStudentExercise(s.memberId, i, { durationMinutes: ev.target.value ? Number(ev.target.value) : null })} />
                                    </td>
                                    <td style={{ padding: '3px 4px' }}>
                                      <input className="input" value={e.note ?? ''} onChange={(ev) => patchStudentExercise(s.memberId, i, { note: ev.target.value })} />
                                    </td>
                                    <td style={{ padding: '3px 4px' }}>
                                      <button type="button" className="icon-btn" aria-label="Xoá bài" onClick={() => removeStudentExercise(s.memberId, i)}><Trash2 size={15} /></button>
                                    </td>
                                  </tr>
                                ))}
                              </tbody>
                            </table>
                          </div>
                        </div>
                      ))}
                    </div>
                  </div>
                ))}

                {aiStudents.length === 0 && <span className="small muted">AI chưa tạo được kế hoạch. Thử lại với prompt nêu rõ tên học viên và yêu cầu riêng.</span>}
              </div>
            )}
            {aiMode === 'MEMBER' && aiResult && (
              <div className="stack" style={{ ['--gap' as string]: '8px', borderTop: '1px solid var(--line-soft)', paddingTop: 10 }}>
                <div className="row-between" style={{ flexWrap: 'wrap', ['--gap' as string]: '8px' }}>
                  <span className="strong">{aiResult.memberName} · {aiResult.recommendedDaysPerWeek} buổi/tuần · {aiResult.level}</span>
                  <button type="button" className="btn btn-secondary" onClick={applyAiPlan}>Áp dụng vào buổi tập</button>
                </div>
                <span className="small muted">{aiResult.summary}</span>

                {aiResult.enrolledClasses && aiResult.enrolledClasses.length > 0 && (
                  <div className="stack" style={{ ['--gap' as string]: '4px' }}>
                    <span className="small muted">Lớp học viên đã đăng ký (bấm để chọn lớp nếu bạn phụ trách):</span>
                    <div className="row" style={{ ['--gap' as string]: '6px', flexWrap: 'wrap' }}>
                      {aiResult.enrolledClasses.map((ec) => {
                        const coached = classes.some((c) => c.classId === ec.classId);
                        return (
                          <button key={ec.classId} type="button" className="chip" disabled={!coached}
                            title={coached ? 'Chọn lớp này' : 'Bạn không phụ trách lớp này'}
                            onClick={() => { if (coached) { pickClass(String(ec.classId)); toast(`Đã chọn lớp ${ec.className}`); } }}>
                            {ec.code} · {ec.className}{ec.level ? ` (${ec.level})` : ''}
                          </button>
                        );
                      })}
                    </div>
                  </div>
                )}

                <div className="stack" style={{ ['--gap' as string]: '6px' }}>
                  {groupAiByDay(aiResult.exercises).map(([day, list]) => (
                    <div key={day} className="stack" style={{ ['--gap' as string]: '2px' }}>
                      <span className="eyebrow" style={{ margin: 0 }}>{DAY_LABELS[day as keyof typeof DAY_LABELS] ?? day}</span>
                      {list.map((e, i) => (
                        <div key={i} className="row-between small" style={{ padding: '6px 10px', borderRadius: 8, background: 'var(--surface-2)' }}>
                          <span className="strong">{e.exerciseName}</span>
                          <span className="muted">{aiMeta(e)}</span>
                        </div>
                      ))}
                    </div>
                  ))}
                </div>
              </div>
            )}
          </div>
        )}

        <div className="field">
          <label className="label" htmlFor="wp-desc">Mô tả</label>
          <textarea id="wp-desc" className="input" style={{ height: 'auto', minHeight: 60, paddingTop: 12, paddingBottom: 12 }}
            value={description} onChange={(e) => setDescription(e.target.value)} />
        </div>

        {/* 3. Buổi tập theo lịch lớp */}
        {classIdNum != null && (
          <div className="stack" style={{ ['--gap' as string]: '8px' }}>
            <div className="row-between" style={{ flexWrap: 'wrap', ['--gap' as string]: '8px' }}>
              <span className="label" style={{ margin: 0 }}>Buổi tập theo lịch lớp *</span>
              <span className="small muted">Ngày giờ lấy từ lịch học của lớp; nhập bài cho từng buổi</span>
            </div>

            <div className="grid-auto" style={{ ['--min' as string]: '150px' }}>
              <div className="field">
                <label className="label" style={{ fontSize: 12 }} htmlFor="wp-from">Từ ngày</label>
                <input id="wp-from" className="input" type="date" value={fromDate} onChange={(e) => setFromDate(e.target.value)} />
              </div>
              <div className="field">
                <label className="label" style={{ fontSize: 12 }} htmlFor="wp-to">Đến ngày</label>
                <input id="wp-to" className="input" type="date" value={toDate} min={fromDate} onChange={(e) => setToDate(e.target.value)} />
              </div>
            </div>
            {rangeError && <span className="small" style={{ color: 'var(--danger)' }}>{rangeError}</span>}
            {scheduleQ.isFetching && <span className="small muted">Đang lấy lịch học của lớp…</span>}
            {scheduleTruncated && (
              <span className="small" style={{ color: 'var(--danger)' }}>
                Lớp có quá nhiều buổi trong khoảng này, chỉ lấy {scheduleQ.data!.items.length} buổi đầu. Hãy thu hẹp khoảng ngày.
              </span>
            )}
            {scheduleQ.isError && <span className="small" style={{ color: 'var(--danger)' }}>{errorMessage(scheduleQ.error)}</span>}
            {scheduleQ.isSuccess && !scheduleQ.isFetching && !sessions.some((s) => s.fromSchedule) && (
              <span className="small muted">Lớp không có buổi học nào trong khoảng này. Đổi khoảng ngày hoặc thêm buổi ngoài lịch.</span>
            )}

            {sessions.length > 0 && (
              <span className="small muted">
                {sessions.length} buổi · {validSessions.length} buổi đã có bài
                {range && <> · kế hoạch {dmy(range.start)} → {dmy(range.end)}</>}
                {emptySessionCount > 0 && <> · buổi chưa nhập bài sẽ không được lưu</>}
              </span>
            )}

            {sessions.map((s, si) => {
              const code = dayCodeOfDate(s.date);
              return (
                <div key={s.id} className="card stack" style={{ ['--gap' as string]: '8px', padding: 12 }}>
                  <div className="row-between" style={{ ['--gap' as string]: '8px', flexWrap: 'wrap' }}>
                    <div className="row" style={{ ['--gap' as string]: '8px', flexWrap: 'wrap' }}>
                      <span className="badge badge-info">
                        Buổi {si + 1}{code ? ` · ${DAY_LABELS[code]}` : ''}{s.fromSchedule ? ` · ${dmy(s.date)} ${s.startTime}` : ''}
                      </span>
                      {!s.fromSchedule && <span className="badge badge-warn">Ngoài lịch lớp</span>}
                    </div>
                    <div className="row" style={{ ['--gap' as string]: '4px' }}>
                      {hasExercise(s) && sessions.length > 1 && (
                        <button type="button" className="btn btn-sm btn-ghost" onClick={() => copyToEmpty(s.id)}
                          title="Chép bài của buổi này sang các buổi chưa nhập bài">
                          <Copy size={14} aria-hidden="true" /> Chép sang buổi trống
                        </button>
                      )}
                      <button type="button" className="icon-btn" aria-label="Bỏ buổi này khỏi kế hoạch" onClick={() => removeSession(s.id)}>
                        <Trash2 size={16} />
                      </button>
                    </div>
                  </div>

                  {!s.fromSchedule && (
                    <div className="grid-auto" style={{ ['--min' as string]: '150px' }}>
                      <div className="field">
                        <label className="label" style={{ fontSize: 12 }}>Ngày *</label>
                        <input className="input" type="date" value={s.date} onChange={(e) => patchSession(s.id, { date: e.target.value })} />
                      </div>
                      <div className="field">
                        <label className="label" style={{ fontSize: 12 }}>Giờ bắt đầu</label>
                        <input className="input" type="time" value={s.startTime} onChange={(e) => patchSession(s.id, { startTime: e.target.value })} />
                      </div>
                    </div>
                  )}

                  <div className="field">
                    <label className="label" style={{ fontSize: 12 }}><StickyNote size={13} aria-hidden="true" style={{ verticalAlign: -2 }} /> Ghi chú cho buổi này</label>
                    <input className="input" value={s.note} onChange={(e) => patchSession(s.id, { note: e.target.value })}
                      placeholder="VD: tập trung kỹ thuật, kiểm tra thể lực…" />
                  </div>

                  <div className="stack" style={{ ['--gap' as string]: '8px' }}>
                    {s.exercises.map((ex, ei) => (
                      <div key={ei} className="card" style={{ padding: 12, display: 'grid', gap: 8, gridTemplateColumns: '1.4fr .8fr .9fr 1fr auto', alignItems: 'end' }}>
                        <div className="field">
                          <label className="label" style={{ fontSize: 12 }}>Tên bài</label>
                          <input className="input" value={ex.name} onChange={(ev) => patchExercise(s.id, ei, { name: ev.target.value })} placeholder="Squat" />
                        </div>
                        <div className="field">
                          <label className="label" style={{ fontSize: 12 }}>Số hiệp</label>
                          <input className="input" type="number" min={0} value={ex.sets} onChange={(ev) => patchExercise(s.id, ei, { sets: ev.target.value })} />
                        </div>
                        <div className="field">
                          <label className="label" style={{ fontSize: 12 }}>Lần mỗi hiệp</label>
                          <input className="input" type="number" min={0} value={ex.reps} onChange={(ev) => patchExercise(s.id, ei, { reps: ev.target.value })} />
                        </div>
                        <div className="field">
                          <label className="label" style={{ fontSize: 12 }}>Thời gian (phút)</label>
                          <input className="input" type="number" min={0} value={ex.minutes} onChange={(ev) => patchExercise(s.id, ei, { minutes: ev.target.value })} />
                        </div>
                        <button type="button" className="icon-btn" aria-label="Xoá bài tập" disabled={s.exercises.length === 1}
                          onClick={() => removeExercise(s.id, ei)}>
                          <Trash2 size={16} />
                        </button>
                      </div>
                    ))}

                    <button type="button" className="btn btn-sm btn-ghost" style={{ alignSelf: 'flex-start' }} onClick={() => addExercise(s.id)}>
                      <CalendarPlus size={15} aria-hidden="true" /> Thêm bài tập
                    </button>
                  </div>
                </div>
              );
            })}

            <button type="button" className="btn btn-sm btn-ghost" style={{ alignSelf: 'flex-start' }} onClick={addManualSession}>
              <CalendarPlus size={15} aria-hidden="true" /> Thêm buổi ngoài lịch (tập bù)
            </button>
          </div>
        )}
      </form>
    </Dialog>
  );
}
