import { useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Dumbbell, Plus, Trash2 } from 'lucide-react';
import { coachApi } from '../../api/endpoints';
import { errorMessage } from '../../api/client';
import type { WorkoutPlanResponse, WorkoutPlanStatus } from '../../api/types';
import { dmy } from '../../lib/format';
import { Dialog, Empty, ErrorBox, SkeletonRows, Spinner, StatusBadge, useToast } from '../../components/ui';
import { CreateWorkoutPlanDialog } from '../../components/WorkoutPlanDialog';
import { exerciseMeta, groupExercisesWeekly, weeklyExerciseCount } from '../../components/WorkoutSchedule';

const planStatusMap: Record<string, [string, string]> = {
  DRAFT: ['Nháp', 'neutral'],
  ACTIVE: ['Đang áp dụng', 'success'],
  COMPLETED: ['Hoàn thành', 'info'],
  ARCHIVED: ['Lưu trữ', 'neutral'],
};

export default function CoachWorkoutPlans() {
  const [open, setOpen] = useState(false);
  const q = useQuery({ queryKey: ['coach-plans'], queryFn: coachApi.workoutPlans.mine });
  const membersQ = useQuery({ queryKey: ['coach-my-members', ''], queryFn: () => coachApi.myMembers() });
  const classesQ = useQuery({ queryKey: ['coach-my-classes'], queryFn: coachApi.myClasses });

  const memberNames = useMemo(
    () => new Map((membersQ.data ?? []).map((m) => [m.userId, m.fullName] as const)), [membersQ.data]);
  const classNames = useMemo(
    () => new Map((classesQ.data ?? []).map((c) => [c.classId, c.className] as const)), [classesQ.data]);

  return (
    <main className="page">
      <div className="page-head">
        <div>
          <h1 className="page-title">Kế hoạch tập luyện</h1>
          <p className="page-sub">Tạo kế hoạch cho học viên hoặc cả lớp, nhập bài tập riêng cho từng ngày — bài sẽ xuất hiện trên lịch của học viên và HLV.</p>
        </div>
        <button type="button" className="btn btn-primary" onClick={() => setOpen(true)}>
          <Plus size={18} aria-hidden="true" /> Tạo kế hoạch
        </button>
      </div>

      {q.isLoading ? <SkeletonRows rows={4} />
        : q.isError ? <ErrorBox error={q.error} onRetry={() => q.refetch()} />
        : (q.data ?? []).length === 0 ? (
          <div className="card"><Empty title="Chưa có kế hoạch nào" icon={<Dumbbell size={36} aria-hidden="true" />}>
            <span>Bấm “Tạo kế hoạch” để soạn bài tập theo từng ngày cho một học viên hoặc cả lớp bạn dạy.</span>
          </Empty></div>
        ) : (
          <div className="stack" style={{ ['--gap' as string]: '12px' }}>
            {(q.data ?? []).map((p) => <PlanCard key={p.planId} plan={p} memberNames={memberNames} classNames={classNames} />)}
          </div>
        )}

      {open && <CreateWorkoutPlanDialog onClose={() => setOpen(false)} />}
    </main>
  );
}

function PlanCard({ plan, memberNames, classNames }: {
  plan: WorkoutPlanResponse;
  memberNames: Map<number, string>;
  classNames: Map<number, string>;
}) {
  const toast = useToast();
  const qc = useQueryClient();

  const setStatus = useMutation({
    mutationFn: (status: WorkoutPlanStatus) => coachApi.workoutPlans.update(plan.planId, { status }),
    onSuccess: () => { toast('Đã cập nhật trạng thái kế hoạch.'); qc.invalidateQueries({ queryKey: ['coach-plans'] }); },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const [confirmDelete, setConfirmDelete] = useState(false);
  const remove = useMutation({
    mutationFn: () => coachApi.workoutPlans.remove(plan.planId),
    onSuccess: () => {
      toast('Đã xoá kế hoạch.');
      qc.invalidateQueries({ queryKey: ['coach-plans'] });
      if (plan.memberId != null) qc.invalidateQueries({ queryKey: ['coach-member-plans', plan.memberId] });
      setConfirmDelete(false);
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const target = plan.memberId != null
    ? (memberNames.get(plan.memberId) ?? `Học viên #${plan.memberId}`)
    : plan.classId != null
      ? `Lớp ${classNames.get(plan.classId) ?? `#${plan.classId}`}`
      : '—';
  const groups = groupExercisesWeekly(plan.exercises);

  return (
    <section className="card stack" style={{ ['--gap' as string]: '12px' }}>
      <div className="row-between" style={{ ['--gap' as string]: '12px', flexWrap: 'wrap' }}>
        <div style={{ minWidth: 0 }}>
          <div className="row" style={{ ['--gap' as string]: '8px', flexWrap: 'wrap' }}>
            <span className="strong" style={{ fontSize: 16 }}>{plan.title}</span>
            <StatusBadge map={planStatusMap} value={plan.status} />
          </div>
          <div className="small muted" style={{ marginTop: 2 }}>
            {target} · {weeklyExerciseCount(plan.exercises)} bài/tuần
            {plan.startDate && ` · ${dmy(plan.startDate)} → ${plan.endDate ? dmy(plan.endDate) : '…'}`}
          </div>
        </div>
        <div className="row" style={{ ['--gap' as string]: '8px', flexWrap: 'nowrap' }}>
          {plan.status !== 'ACTIVE' && (
            <button type="button" className="btn btn-sm btn-primary" disabled={setStatus.isPending} onClick={() => setStatus.mutate('ACTIVE')}>Kích hoạt</button>
          )}
          {plan.status !== 'ARCHIVED' && (
            <button type="button" className="btn btn-sm btn-ghost" disabled={setStatus.isPending} onClick={() => setStatus.mutate('ARCHIVED')}>Lưu trữ</button>
          )}
          {plan.status === 'ARCHIVED' && (
            <button type="button" className="btn btn-sm btn-ghost" style={{ color: 'var(--danger)' }}
              disabled={remove.isPending} onClick={() => setConfirmDelete(true)}>
              <Trash2 size={15} aria-hidden="true" /> Xoá
            </button>
          )}
        </div>
      </div>

      {plan.description && <p className="small muted" style={{ margin: 0 }}>{plan.description}</p>}

      {groups.length > 0 && (
        <div className="stack" style={{ ['--gap' as string]: '8px' }}>
          {groups.map((g) => (
            <div key={g.key} className="stack" style={{ ['--gap' as string]: '4px' }}>
              <span className="eyebrow" style={{ margin: 0 }}>{g.label}</span>
              {g.note && <span className="small" style={{ color: 'var(--warn, #9a6b00)' }}>Ghi chú: {g.note}</span>}
              {g.exercises.map((ex, i) => (
                <div key={i} className="row-between small" style={{ padding: '8px 12px', borderRadius: 8, background: '#f7f8f5' }}>
                  <span className="strong">{ex.exerciseName}</span>
                  <span className="muted">{exerciseMeta(ex) || '—'}</span>
                </div>
              ))}
            </div>
          ))}
        </div>
      )}

      <Dialog open={confirmDelete} onClose={() => setConfirmDelete(false)} title={`Xoá kế hoạch "${plan.title}"?`}
        actions={<>
          <button type="button" className="btn btn-ghost" onClick={() => setConfirmDelete(false)}>Không xoá</button>
          <button type="button" className="btn btn-danger" disabled={remove.isPending} onClick={() => remove.mutate()}>
            {remove.isPending && <Spinner />} Xoá vĩnh viễn
          </button>
        </>}>
        <div className="alert alert-warn">
          Kế hoạch của <strong>{target}</strong> sẽ bị xoá vĩnh viễn, không thể khôi phục.
          Nếu chỉ muốn ẩn khỏi học viên, giữ ở trạng thái Lưu trữ là đủ.
        </div>
      </Dialog>
    </section>
  );
}
