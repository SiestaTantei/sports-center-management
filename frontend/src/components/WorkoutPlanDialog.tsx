import { useEffect, useMemo, useRef, useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CalendarPlus, Copy, Plus, Search, StickyNote, Trash2 } from 'lucide-react';
import { catalogApi, coachApi } from '../api/endpoints';
import { errorMessage } from '../api/client';
import type { CreateWorkoutPlanRequest, WorkoutPlanExercise } from '../api/types';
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

const emptyExercise = (): ExerciseDraft => ({ name: '', sets: '', reps: '', minutes: '' });
const hasExercise = (s: SessionDraft) => s.exercises.some((e) => e.name.trim());
const sessionKey = (s: Pick<SessionDraft, 'date' | 'startTime'>) => `${s.date}|${s.startTime}`;
const DEFAULT_TIME = '18:00';
const DEFAULT_WEEKS = 4;
const MAX_RANGE_DAYS = 90;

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
