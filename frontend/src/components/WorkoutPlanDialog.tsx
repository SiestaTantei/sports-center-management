import { useMemo, useRef, useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CalendarPlus, Plus, Search, StickyNote, Trash2, X } from 'lucide-react';
import { coachApi } from '../api/endpoints';
import { errorMessage } from '../api/client';
import type { CreateWorkoutPlanRequest, WorkoutPlanExercise } from '../api/types';
import { addDays, dmy, parseDateOnly, toDateOnly } from '../lib/format';
import { Dialog, Spinner, useDebounced, useToast } from './ui';
import { DAY_LABELS, dayCodeOfDate } from './WorkoutSchedule';

/** Học viên tối thiểu để chọn sẵn người nhận kế hoạch (mở từ hồ sơ học viên). */
export interface PlanMemberOption { userId: number; fullName: string }

type TargetKind = 'MEMBER' | 'CLASS';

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
}

const emptyExercise = (): ExerciseDraft => ({ name: '', sets: '', reps: '', minutes: '' });
const DEFAULT_TIME = '18:00';

/**
 * Tạo kế hoạch tập: chọn cá nhân (lọc theo lớp) hoặc cả lớp.
 * Mỗi buổi tập có NGÀY + GIỜ + GHI CHÚ riêng (xử lý nghỉ lễ / tập bù / đổi lịch).
 * Bài sẽ hiện trên lịch của học viên và HLV đúng ngày đó.
 */
export function CreateWorkoutPlanDialog({ onClose, initialMember }: {
  onClose: () => void;
  initialMember?: PlanMemberOption | null;
}) {
  const toast = useToast();
  const qc = useQueryClient();
  const idRef = useRef(2);

  const today = toDateOnly(new Date());

  const [targetKind, setTargetKind] = useState<TargetKind>('MEMBER');
  const [memberId, setMemberId] = useState<number | null>(initialMember?.userId ?? null);
  const [memberName, setMemberName] = useState(initialMember?.fullName ?? '');
  const [classId, setClassId] = useState('');

  const [filterClassId, setFilterClassId] = useState('');
  const [search, setSearch] = useState('');
  const debounced = useDebounced(search, 300);

  const [title, setTitle] = useState('');
  const [description, setDescription] = useState('');

  const [sessions, setSessions] = useState<SessionDraft[]>(() => [
    { id: 1, date: today, startTime: DEFAULT_TIME, note: '', exercises: [emptyExercise()] },
  ]);

  const classesQ = useQuery({ queryKey: ['coach-my-classes'], queryFn: coachApi.myClasses });
  const classes = classesQ.data ?? [];

  const classMembersQ = useQuery({
    queryKey: ['coach-class-members', filterClassId],
    queryFn: () => coachApi.classMembers(Number(filterClassId)),
    enabled: targetKind === 'MEMBER' && filterClassId !== '',
  });
  const membersQ = useQuery({
    queryKey: ['coach-my-members', debounced.trim()],
    queryFn: () => coachApi.myMembers(debounced.trim() || undefined),
    enabled: targetKind === 'MEMBER' && filterClassId === '',
  });

  const rawMembers = filterClassId !== '' ? (classMembersQ.data ?? []) : (membersQ.data ?? []);
  const memberList = useMemo(() => {
    const kw = search.trim().toLowerCase();
    if (!kw) return rawMembers;
    return rawMembers.filter((u) =>
      u.fullName.toLowerCase().includes(kw) || u.phone.includes(kw) || (u.email ?? '').toLowerCase().includes(kw));
  }, [rawMembers, search]);

  const create = useMutation({
    mutationFn: (body: CreateWorkoutPlanRequest) => coachApi.workoutPlans.create(body),
    onSuccess: (plan) => {
      toast('Đã tạo kế hoạch và đưa lên lịch tập.');
      qc.invalidateQueries({ queryKey: ['coach-plans'] });
      if (plan.memberId != null) {
        qc.invalidateQueries({ queryKey: ['coach-member-plans', plan.memberId] });
        qc.invalidateQueries({ queryKey: ['coach-member-schedule', plan.memberId] });
      }
      if (plan.classId != null) qc.invalidateQueries({ queryKey: ['coach-class-plans', plan.classId] });
      onClose();
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const flatExercises: WorkoutPlanExercise[] = useMemo(() => sessions.flatMap((s) =>
    s.exercises
      .filter((e) => e.name.trim())
      .map((e) => ({
        date: s.date || null,
        // TimeOnly của .NET cần "HH:mm:ss"; input type=time trả "HH:mm".
        startTime: s.startTime ? (s.startTime.length === 5 ? `${s.startTime}:00` : s.startTime) : null,
        dayNote: s.note.trim() || null,
        dayOfWeek: dayCodeOfDate(s.date),
        exerciseName: e.name.trim(),
        sets: e.sets ? Number(e.sets) : null,
        reps: e.reps ? Number(e.reps) : null,
        durationMinutes: e.minutes ? Number(e.minutes) : null,
        notes: null,
      }))), [sessions]);

  const validSessions = useMemo(
    () => sessions.filter((s) => s.date && s.exercises.some((e) => e.name.trim())),
    [sessions]);

  const range = useMemo(() => {
    const dates = sessions.map((s) => s.date).filter(Boolean).sort();
    return dates.length ? { start: dates[0], end: dates[dates.length - 1] } : null;
  }, [sessions]);

  const targetValid = targetKind === 'MEMBER' ? memberId != null : classId !== '';
  const canSubmit = title.trim().length > 0 && targetValid && flatExercises.length > 0 && validSessions.length > 0;

  function pickTarget(kind: TargetKind) {
    setTargetKind(kind);
    if (kind === 'MEMBER') setClassId('');
    else { setMemberId(null); setMemberName(''); }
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

  function addSession() {
    setSessions((xs) => {
      const last = xs[xs.length - 1];
      const base = last?.date ? parseDateOnly(last.date) : new Date();
      const nextDate = toDateOnly(addDays(base, 2));
      return [...xs, { id: idRef.current++, date: nextDate, startTime: last?.startTime || DEFAULT_TIME, note: '', exercises: [emptyExercise()] }];
    });
  }

  function removeSession(id: number) {
    setSessions((xs) => (xs.length > 1 ? xs.filter((s) => s.id !== id) : xs));
  }

  function submit(e: FormEvent) {
    e.preventDefault();
    if (!canSubmit) {
      toast('Cần nhập tiêu đề, chọn người nhận, và ít nhất 1 buổi có ngày + bài tập.', 'error');
      return;
    }
    create.mutate({
      memberId: targetKind === 'MEMBER' ? memberId : null,
      classId: targetKind === 'CLASS' && classId ? Number(classId) : null,
      title: title.trim(),
      description: description.trim() || null,
      startDate: range?.start ?? null,
      endDate: range?.end ?? null,
      status: 'ACTIVE',
      exercises: flatExercises,
    });
  }

  return (
    <Dialog open wide onClose={onClose} title="Tạo kế hoạch tập luyện"
      actions={<>
        <button type="button" className="btn btn-ghost" onClick={onClose}>Huỷ</button>
        <button type="submit" form="plan-form" className="btn btn-primary" disabled={create.isPending}>
          {create.isPending ? <Spinner /> : <Plus size={16} aria-hidden="true" />} Tạo &amp; đưa lên lịch
        </button>
      </>}>
      <form id="plan-form" className="stack" onSubmit={submit} noValidate style={{ ['--gap' as string]: '12px' }}>
        <div className="field">
          <label className="label" htmlFor="wp-title">Tiêu đề *</label>
          <input id="wp-title" className="input" value={title} onChange={(e) => setTitle(e.target.value)} placeholder="Ví dụ: Giảm cân 4 tuần" />
        </div>

        {/* Đối tượng */}
        <div className="field">
          <label className="label">Áp dụng cho *</label>
          <div className="segmented" role="group" aria-label="Đối tượng áp dụng">
            <button type="button" aria-pressed={targetKind === 'MEMBER'} onClick={() => pickTarget('MEMBER')}>Cá nhân</button>
            <button type="button" aria-pressed={targetKind === 'CLASS'} onClick={() => pickTarget('CLASS')}>Cả lớp</button>
          </div>
        </div>

        {targetKind === 'MEMBER' ? (
          <div className="field">
            <label className="label">Học viên (trong lớp bạn dạy)</label>
            {memberId != null ? (
              <div className="row-between" style={{ padding: '12px 12px', border: '1px solid var(--primary)', borderRadius: 10, background: 'var(--primary-soft)' }}>
                <span className="strong">{memberName}</span>
                <button type="button" className="icon-btn" aria-label="Bỏ chọn" onClick={() => { setMemberId(null); setMemberName(''); }}>
                  <X size={16} />
                </button>
              </div>
            ) : (
              <div className="stack" style={{ ['--gap' as string]: '8px' }}>
                <div className="row" style={{ ['--gap' as string]: '8px', flexWrap: 'wrap' }}>
                  <select className="select" style={{ maxWidth: 220 }} value={filterClassId} onChange={(e) => setFilterClassId(e.target.value)}>
                    <option value="">Lọc: tất cả lớp tôi dạy</option>
                    {classes.map((c) => <option key={c.classId} value={c.classId}>{c.className} ({c.memberCount})</option>)}
                  </select>
                  <div className="row" style={{ ['--gap' as string]: '8px', flexWrap: 'nowrap', flex: '1 1 180px' }}>
                    <Search size={16} aria-hidden="true" style={{ flex: 'none' }} />
                    <input className="input" placeholder="Tìm theo tên/SĐT" value={search} onChange={(e) => setSearch(e.target.value)} />
                  </div>
                </div>
                {(classMembersQ.isLoading || membersQ.isLoading) && <span className="small muted">Đang tìm…</span>}
                {!classMembersQ.isLoading && !membersQ.isLoading && memberList.length === 0 && (
                  <span className="small muted">Không có học viên phù hợp{filterClassId ? ' trong lớp đã chọn' : ' trong lớp bạn phụ trách'}.</span>
                )}
                {memberList.length > 0 && (
                  <div className="stack" style={{ ['--gap' as string]: '4px', maxHeight: 200, overflowY: 'auto' }}>
                    {memberList.map((m) => (
                      <button key={m.userId} type="button" className="btn btn-sm btn-ghost" style={{ justifyContent: 'flex-start' }}
                        onClick={() => { setMemberId(m.userId); setMemberName(m.fullName); }}>
                        {m.fullName} · {m.phone}
                      </button>
                    ))}
                  </div>
                )}
              </div>
            )}
          </div>
        ) : (
          <div className="field">
            <label className="label" htmlFor="wp-class">Lớp áp dụng *</label>
            <select id="wp-class" className="select" value={classId} onChange={(e) => setClassId(e.target.value)}>
              <option value="">— Chọn lớp bạn dạy —</option>
              {classes.map((c) => <option key={c.classId} value={c.classId}>{c.className} ({c.memberCount})</option>)}
            </select>
            {classes.length === 0 && <span className="small muted">Bạn chưa được phân công lớp nào.</span>}
          </div>
        )}

        <div className="field">
          <label className="label" htmlFor="wp-desc">Mô tả</label>
          <textarea id="wp-desc" className="input" style={{ height: 'auto', minHeight: 60, paddingTop: 12, paddingBottom: 12 }}
            value={description} onChange={(e) => setDescription(e.target.value)} />
        </div>

        {/* Buổi tập theo ngày */}
        <div className="stack" style={{ ['--gap' as string]: '8px' }}>
          <div className="row-between" style={{ flexWrap: 'wrap', ['--gap' as string]: '8px' }}>
            <span className="label" style={{ margin: 0 }}>Buổi tập theo ngày *</span>
            <span className="small muted">Mỗi buổi có ngày, giờ và ghi chú riêng (nghỉ lễ / tập bù / đổi lịch)</span>
          </div>
          {range && <span className="small muted">Khoảng kế hoạch: {dmy(range.start)} → {dmy(range.end)} · {sessions.length} buổi</span>}

          {sessions.map((s, si) => {
            const code = dayCodeOfDate(s.date);
            return (
              <div key={s.id} className="card stack" style={{ ['--gap' as string]: '8px', padding: 12 }}>
                <div className="row-between" style={{ ['--gap' as string]: '8px', flexWrap: 'wrap' }}>
                  <span className="badge badge-info">
                    {code ? `Buổi ${si + 1} · ${DAY_LABELS[code]}` : `Buổi ${si + 1} · chưa chọn ngày`}
                  </span>
                  <button type="button" className="icon-btn" aria-label="Xoá buổi tập" disabled={sessions.length === 1} onClick={() => removeSession(s.id)}>
                    <Trash2 size={16} />
                  </button>
                </div>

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

                <div className="field">
                  <label className="label" style={{ fontSize: 12 }}><StickyNote size={13} aria-hidden="true" style={{ verticalAlign: -2 }} /> Ghi chú cho ngày này</label>
                  <input className="input" value={s.note} onChange={(e) => patchSession(s.id, { note: e.target.value })}
                    placeholder="VD: nghỉ lễ, tập bù cho thứ 2, đổi phòng…" />
                </div>

                <div className="stack" style={{ ['--gap' as string]: '8px' }}>
                  {s.exercises.map((ex, ei) => (
                    <div key={ei} className="card" style={{ padding: 12, display: 'grid', gap: 8, gridTemplateColumns: '1.5fr .7fr .7fr .9fr auto', alignItems: 'end' }}>
                      <div className="field">
                        <label className="label" style={{ fontSize: 12 }}>Tên bài</label>
                        <input className="input" value={ex.name} onChange={(ev) => patchExercise(s.id, ei, { name: ev.target.value })} placeholder="Squat" />
                      </div>
                      <div className="field">
                        <label className="label" style={{ fontSize: 12 }}>Hiệp</label>
                        <input className="input" type="number" min={0} value={ex.sets} onChange={(ev) => patchExercise(s.id, ei, { sets: ev.target.value })} />
                      </div>
                      <div className="field">
                        <label className="label" style={{ fontSize: 12 }}>Lần</label>
                        <input className="input" type="number" min={0} value={ex.reps} onChange={(ev) => patchExercise(s.id, ei, { reps: ev.target.value })} />
                      </div>
                      <div className="field">
                        <label className="label" style={{ fontSize: 12 }}>Phút</label>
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

          <button type="button" className="btn btn-sm btn-ghost" style={{ alignSelf: 'flex-start' }} onClick={addSession}>
            <CalendarPlus size={15} aria-hidden="true" /> Thêm buổi tập (ngày khác)
          </button>
        </div>
      </form>
    </Dialog>
  );
}
