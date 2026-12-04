import { useMemo, useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Dumbbell, Plus, Search, Trash2, X } from 'lucide-react';
import { catalogApi, coachApi, usersApi } from '../../api/endpoints';
import { errorMessage } from '../../api/client';
import type { CreateWorkoutPlanRequest, WorkoutPlanExercise, WorkoutPlanResponse, WorkoutPlanStatus } from '../../api/types';
import { dmy } from '../../lib/format';
import { Dialog, Empty, ErrorBox, SkeletonRows, Spinner, StatusBadge, useDebounced, useToast } from '../../components/ui';

const planStatusMap: Record<string, [string, string]> = {
  DRAFT: ['Nháp', 'neutral'],
  ACTIVE: ['Đang áp dụng', 'success'],
  COMPLETED: ['Hoàn thành', 'info'],
  ARCHIVED: ['Lưu trữ', 'neutral'],
};

const emptyExercise = (): WorkoutPlanExercise => ({ exerciseName: '', sets: null, reps: null, durationMinutes: null, notes: '' });

export default function CoachWorkoutPlans() {
  const [open, setOpen] = useState(false);
  const q = useQuery({ queryKey: ['coach-plans'], queryFn: coachApi.workoutPlans.mine });

  return (
    <main className="page">
      <div className="page-head">
        <div>
          <h1 className="page-title">Kế hoạch tập luyện</h1>
          <p className="page-sub">Tạo và quản lý kế hoạch tập cho học viên hoặc cho lớp.</p>
        </div>
        <button type="button" className="btn btn-primary" onClick={() => setOpen(true)}>
          <Plus size={18} aria-hidden="true" /> Tạo kế hoạch
        </button>
      </div>

      {q.isLoading ? <SkeletonRows rows={4} />
        : q.isError ? <ErrorBox error={q.error} onRetry={() => q.refetch()} />
        : (q.data ?? []).length === 0 ? (
          <div className="card"><Empty title="Chưa có kế hoạch nào" icon={<Dumbbell size={36} aria-hidden="true" />}>
            <span>Bấm “Tạo kế hoạch” để bắt đầu xây dựng bài tập cho học viên.</span>
          </Empty></div>
        ) : (
          <div className="stack" style={{ ['--gap' as string]: '12px' }}>
            {(q.data ?? []).map((p) => <PlanCard key={p.planId} plan={p} />)}
          </div>
        )}

      {open && <CreatePlanDialog onClose={() => setOpen(false)} />}
    </main>
  );
}

function PlanCard({ plan }: { plan: WorkoutPlanResponse }) {
  const toast = useToast();
  const qc = useQueryClient();
  const [showAll, setShowAll] = useState(false);

  const setStatus = useMutation({
    mutationFn: (status: WorkoutPlanStatus) => coachApi.workoutPlans.update(plan.planId, { status }),
    onSuccess: () => { toast('Đã cập nhật trạng thái kế hoạch.'); qc.invalidateQueries({ queryKey: ['coach-plans'] }); },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const exercises = showAll ? plan.exercises : plan.exercises.slice(0, 3);
  const target = plan.memberId ? `Học viên #${plan.memberId}` : plan.classId ? `Lớp #${plan.classId}` : '—';

  return (
    <section className="card stack" style={{ ['--gap' as string]: '10px' }}>
      <div className="row-between" style={{ ['--gap' as string]: '10px', flexWrap: 'wrap' }}>
        <div style={{ minWidth: 0 }}>
          <div className="row" style={{ ['--gap' as string]: '8px', flexWrap: 'wrap' }}>
            <span className="strong" style={{ fontSize: 16 }}>{plan.title}</span>
            <StatusBadge map={planStatusMap} value={plan.status} />
          </div>
          <div className="small muted" style={{ marginTop: 2 }}>
            {target} · {plan.exercises.length} bài tập
            {plan.startDate && ` · ${dmy(plan.startDate)} → ${plan.endDate ? dmy(plan.endDate) : '…'}`}
          </div>
        </div>
        <div className="row" style={{ ['--gap' as string]: '6px', flexWrap: 'nowrap' }}>
          {plan.status !== 'ACTIVE' && (
            <button type="button" className="btn btn-sm btn-primary" disabled={setStatus.isPending} onClick={() => setStatus.mutate('ACTIVE')}>Kích hoạt</button>
          )}
          {plan.status !== 'ARCHIVED' && (
            <button type="button" className="btn btn-sm btn-ghost" disabled={setStatus.isPending} onClick={() => setStatus.mutate('ARCHIVED')}>Lưu trữ</button>
          )}
        </div>
      </div>

      {plan.description && <p className="small muted" style={{ margin: 0 }}>{plan.description}</p>}

      {plan.exercises.length > 0 && (
        <div className="stack" style={{ ['--gap' as string]: '6px' }}>
          {exercises.map((ex, i) => (
            <div key={i} className="row-between small" style={{ padding: '8px 10px', borderRadius: 8, background: '#f7f8f5' }}>
              <span><strong>{ex.exerciseName}</strong>{ex.dayOfWeek ? ` · ${ex.dayOfWeek}` : ''}</span>
              <span className="muted">
                {[ex.sets && `${ex.sets} hiệp`, ex.reps && `${ex.reps} lần`, ex.durationMinutes && `${ex.durationMinutes} phút`].filter(Boolean).join(' · ') || '—'}
              </span>
            </div>
          ))}
          {plan.exercises.length > 3 && (
            <button type="button" className="btn btn-sm btn-ghost" style={{ alignSelf: 'flex-start' }} onClick={() => setShowAll((v) => !v)}>
              {showAll ? 'Thu gọn' : `Xem tất cả ${plan.exercises.length} bài`}
            </button>
          )}
        </div>
      )}
    </section>
  );
}

function CreatePlanDialog({ onClose }: { onClose: () => void }) {
  const toast = useToast();
  const qc = useQueryClient();
  const [title, setTitle] = useState('');
  const [description, setDescription] = useState('');
  const [startDate, setStartDate] = useState('');
  const [endDate, setEndDate] = useState('');
  const [memberId, setMemberId] = useState<number | null>(null);
  const [memberName, setMemberName] = useState('');
  const [classId, setClassId] = useState<string>('');
  const [exercises, setExercises] = useState<WorkoutPlanExercise[]>([emptyExercise()]);

  const [search, setSearch] = useState('');
  const debounced = useDebounced(search, 300);
  const membersQ = useQuery({
    queryKey: ['member-search', debounced],
    queryFn: () => usersApi.searchMembers(debounced),
    enabled: debounced.trim().length >= 2 && memberId == null,
  });
  const classesQ = useQuery({ queryKey: ['coach-classes'], queryFn: () => catalogApi.classes({ status: 'ACTIVE', pageSize: 100 }) });

  const create = useMutation({
    mutationFn: (body: CreateWorkoutPlanRequest) => coachApi.workoutPlans.create(body),
    onSuccess: () => { toast('Đã tạo kế hoạch tập luyện.'); qc.invalidateQueries({ queryKey: ['coach-plans'] }); onClose(); },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const validExercises = useMemo(() => exercises.filter((e) => e.exerciseName.trim()), [exercises]);
  const canSubmit = title.trim().length > 0 && (memberId != null || classId !== '') && validExercises.length > 0;

  function updateExercise(i: number, patch: Partial<WorkoutPlanExercise>) {
    setExercises((xs) => xs.map((x, idx) => (idx === i ? { ...x, ...patch } : x)));
  }

  function submit(e: FormEvent) {
    e.preventDefault();
    if (!canSubmit) {
      toast('Cần nhập tiêu đề, chọn học viên/lớp và ít nhất 1 bài tập.', 'error');
      return;
    }
    create.mutate({
      memberId: memberId ?? null,
      classId: classId ? Number(classId) : null,
      title: title.trim(),
      description: description.trim() || null,
      startDate: startDate || null,
      endDate: endDate || null,
      exercises: validExercises.map((x) => ({
        dayOfWeek: x.dayOfWeek?.trim() || null,
        exerciseName: x.exerciseName.trim(),
        sets: x.sets ?? null, reps: x.reps ?? null, durationMinutes: x.durationMinutes ?? null, notes: x.notes?.trim() || null,
      })),
    });
  }

  return (
    <Dialog open onClose={onClose} title="Tạo kế hoạch tập luyện"
      actions={<>
        <button type="button" className="btn btn-ghost" onClick={onClose}>Huỷ</button>
        <button type="submit" form="plan-form" className="btn btn-primary" disabled={create.isPending}>
          {create.isPending ? <Spinner /> : <Plus size={16} aria-hidden="true" />} Tạo kế hoạch
        </button>
      </>}>
      <form id="plan-form" className="stack" onSubmit={submit} noValidate style={{ ['--gap' as string]: '12px' }}>
        <div className="field">
          <label className="label" htmlFor="wp-title">Tiêu đề *</label>
          <input id="wp-title" className="input" value={title} onChange={(e) => setTitle(e.target.value)} placeholder="Ví dụ: Giảm cân 4 tuần" />
        </div>

        <div className="grid-auto" style={{ ['--min' as string]: '200px' }}>
          <div className="field">
            <label className="label">Học viên</label>
            {memberId != null ? (
              <div className="row-between" style={{ padding: '10px 12px', border: '1px solid var(--primary)', borderRadius: 10, background: 'var(--primary-soft)' }}>
                <span className="strong">{memberName}</span>
                <button type="button" className="icon-btn" aria-label="Bỏ chọn" onClick={() => { setMemberId(null); setMemberName(''); }}>
                  <X size={16} />
                </button>
              </div>
            ) : (
              <div className="stack" style={{ ['--gap' as string]: '6px' }}>
                <div className="row" style={{ ['--gap' as string]: '6px', flexWrap: 'nowrap' }}>
                  <Search size={16} aria-hidden="true" style={{ flex: 'none' }} />
                  <input className="input" placeholder="Tìm học viên theo tên/SĐT" value={search} onChange={(e) => setSearch(e.target.value)} />
                </div>
                {membersQ.isLoading && <span className="small muted">Đang tìm…</span>}
                {membersQ.data && membersQ.data.items.length > 0 && (
                  <div className="stack" style={{ ['--gap' as string]: '4px' }}>
                    {membersQ.data.items.map((m) => (
                      <button key={m.userId} type="button" className="btn btn-sm btn-ghost" style={{ justifyContent: 'flex-start' }}
                        onClick={() => { setMemberId(m.userId); setMemberName(m.fullName); setClassId(''); }}>
                        {m.fullName} · {m.phone}
                      </button>
                    ))}
                  </div>
                )}
              </div>
            )}
          </div>
          <div className="field">
            <label className="label" htmlFor="wp-class">Hoặc chọn lớp</label>
            <select id="wp-class" className="select" value={classId} disabled={memberId != null}
              onChange={(e) => setClassId(e.target.value)}>
              <option value="">— Không chọn lớp —</option>
              {(classesQ.data?.items ?? []).map((c) => <option key={c.classId} value={c.classId}>{c.name}</option>)}
            </select>
          </div>
        </div>

        <div className="grid-auto" style={{ ['--min' as string]: '160px' }}>
          <div className="field">
            <label className="label" htmlFor="wp-start">Bắt đầu</label>
            <input id="wp-start" className="input" type="date" value={startDate} onChange={(e) => setStartDate(e.target.value)} />
          </div>
          <div className="field">
            <label className="label" htmlFor="wp-end">Kết thúc</label>
            <input id="wp-end" className="input" type="date" value={endDate} onChange={(e) => setEndDate(e.target.value)} />
          </div>
        </div>

        <div className="field">
          <label className="label" htmlFor="wp-desc">Mô tả</label>
          <textarea id="wp-desc" className="input" style={{ height: 'auto', minHeight: 60, paddingTop: 10, paddingBottom: 10 }}
            value={description} onChange={(e) => setDescription(e.target.value)} />
        </div>

        <div className="stack" style={{ ['--gap' as string]: '8px' }}>
          <span className="label">Bài tập *</span>
          {exercises.map((ex, i) => (
            <div key={i} className="card" style={{ padding: 10, display: 'grid', gap: 8, gridTemplateColumns: '1.4fr .7fr .7fr .9fr auto', alignItems: 'end' }}>
              <div className="field">
                <label className="label" style={{ fontSize: 12 }}>Tên bài</label>
                <input className="input" value={ex.exerciseName} onChange={(e) => updateExercise(i, { exerciseName: e.target.value })} placeholder="Squat" />
              </div>
              <div className="field">
                <label className="label" style={{ fontSize: 12 }}>Hiệp</label>
                <input className="input" type="number" min={0} value={ex.sets ?? ''} onChange={(e) => updateExercise(i, { sets: e.target.value ? Number(e.target.value) : null })} />
              </div>
              <div className="field">
                <label className="label" style={{ fontSize: 12 }}>Lần</label>
                <input className="input" type="number" min={0} value={ex.reps ?? ''} onChange={(e) => updateExercise(i, { reps: e.target.value ? Number(e.target.value) : null })} />
              </div>
              <div className="field">
                <label className="label" style={{ fontSize: 12 }}>Phút</label>
                <input className="input" type="number" min={0} value={ex.durationMinutes ?? ''} onChange={(e) => updateExercise(i, { durationMinutes: e.target.value ? Number(e.target.value) : null })} />
              </div>
              <button type="button" className="icon-btn" aria-label="Xoá bài tập" disabled={exercises.length === 1}
                onClick={() => setExercises((xs) => xs.filter((_, idx) => idx !== i))}>
                <Trash2 size={16} />
              </button>
            </div>
          ))}
          <button type="button" className="btn btn-sm btn-ghost" style={{ alignSelf: 'flex-start' }}
            onClick={() => setExercises((xs) => [...xs, emptyExercise()])}>
            <Plus size={15} aria-hidden="true" /> Thêm bài tập
          </button>
        </div>
      </form>
    </Dialog>
  );
}
