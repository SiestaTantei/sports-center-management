import { useMemo, useState } from 'react';
import { useMutation, useQuery } from '@tanstack/react-query';
import { Dumbbell, Sparkles, Save } from 'lucide-react';
import { aiApi, coachApi } from '../../api/endpoints';
import { errorMessage } from '../../api/client';
import type { AiWorkoutRecommendationResponse, CreateWorkoutPlanRequest, WorkoutPlanExercise } from '../../api/types';
import { ErrorBox, Skeleton, Spinner, useToast } from '../../components/ui';
import { EmptyState, PageHeader, SectionHead } from '../../components/kit';
import { useAuth } from '../../auth/authStore';

const DAY_LABEL: Record<string, string> = {
  MON: 'Thứ 2', TUE: 'Thứ 3', WED: 'Thứ 4', THU: 'Thứ 5', FRI: 'Thứ 6', SAT: 'Thứ 7', SUN: 'Chủ nhật',
};
const DAY_ORDER = ['MON', 'TUE', 'WED', 'THU', 'FRI', 'SAT', 'SUN'];
const FOCUS_OPTIONS: Array<{ value: string; label: string }> = [
  { value: 'MIXED', label: 'Tổng hợp' },
  { value: 'STRENGTH', label: 'Sức mạnh' },
  { value: 'CARDIO', label: 'Cardio' },
  { value: 'FLEXIBILITY', label: 'Dẻo dai' },
  { value: 'BALANCE', label: 'Thăng bằng' },
];

export default function CoachAiWorkout() {
  const toast = useToast();
  const auth = useAuth();
  const members = useQuery({ queryKey: ['coach-members'], queryFn: () => coachApi.myMembers() });
  const [memberId, setMemberId] = useState<number | undefined>();
  const [days, setDays] = useState(3);
  const [focus, setFocus] = useState('MIXED');
  const [result, setResult] = useState<AiWorkoutRecommendationResponse>();

  const recommend = useMutation({
    mutationFn: () => aiApi.recommendForMember({ memberId: memberId!, daysPerWeek: days, focus }),
    onSuccess: (r) => { setResult(r); toast('Đã tạo gợi ý kế hoạch.'); },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const save = useMutation({
    mutationFn: () => {
      const body: CreateWorkoutPlanRequest = {
        memberId: memberId!,
        title: `Kế hoạch AI — ${result!.summary.slice(0, 60)}`,
        description: `${result!.summary} ${result!.rationale}`,
        status: 'DRAFT',
        exercises: toExercises(result!),
      };
      return coachApi.workoutPlans.create(body);
    },
    onSuccess: () => toast('Đã lưu thành kế hoạch tập (bản nháp). Xem ở trang Kế hoạch tập.'),
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const byDay = useMemo(() => groupByDay(result?.exercises ?? []), [result]);
  const selectedMember = members.data?.find((m) => m.userId === memberId);

  return (
    <main className="page">
      <PageHeader title="AI gợi ý kế hoạch tập"
        description="Chọn học viên và để AI dựng kế hoạch mẫu dựa trên mục tiêu, trình độ và lịch sử tập. Bạn xem lại rồi lưu thành kế hoạch." />

      {members.isError ? <ErrorBox error={members.error} onRetry={() => members.refetch()} /> : (
        <section className="card stack" style={{ ['--gap' as string]: '12px' }}>
          <SectionHead title="Tham số gợi ý" />
          <div className="grid-auto" style={{ ['--min' as string]: '200px' }}>
            <label className="stack" style={{ ['--gap' as string]: '4px' }}>
              <span className="small muted">Học viên</span>
              <select className="input" value={memberId ?? ''} onChange={(e) => setMemberId(Number(e.target.value) || undefined)}>
                <option value="">— Chọn học viên —</option>
                {(members.data ?? []).map((m) => (
                  <option key={m.userId} value={m.userId}>{m.fullName} · {m.phone}</option>
                ))}
              </select>
            </label>
            <label className="stack" style={{ ['--gap' as string]: '4px' }}>
              <span className="small muted">Số buổi/tuần</span>
              <select className="input" value={days} onChange={(e) => setDays(Number(e.target.value))}>
                {[1, 2, 3, 4, 5, 6, 7].map((n) => <option key={n} value={n}>{n} buổi</option>)}
              </select>
            </label>
            <label className="stack" style={{ ['--gap' as string]: '4px' }}>
              <span className="small muted">Trọng tâm</span>
              <select className="input" value={focus} onChange={(e) => setFocus(e.target.value)}>
                {FOCUS_OPTIONS.map((f) => <option key={f.value} value={f.value}>{f.label}</option>)}
              </select>
            </label>
          </div>
          <div className="row-between">
            <span className="small muted">
              {selectedMember
                ? `Mục tiêu: ${goalLabel(selectedMember.memberProfile?.fitnessGoal)} · Trình độ: ${levelLabel(selectedMember.memberProfile?.experienceLevel)}`
                : members.isLoading ? 'Đang tải danh sách học viên…' : 'Chọn một học viên để bắt đầu.'}
            </span>
            <button type="button" className="btn btn-primary" disabled={!memberId || recommend.isPending}
              onClick={() => recommend.mutate()}>
              {recommend.isPending ? <Spinner label="AI đang tạo" /> : <Sparkles size={16} aria-hidden="true" />} Gợi ý bằng AI
            </button>
          </div>
        </section>
      )}

      <section style={{ marginTop: 16 }} aria-labelledby="ai-result">
        {recommend.isPending ? <div className="stack"><Skeleton h={80} /><Skeleton h={200} /></div>
          : !result ? (
            <div className="card"><EmptyState compact icon={Dumbbell} title="Chưa có gợi ý"
              text="Chọn học viên rồi nhấn “Gợi ý bằng AI” để xem kế hoạch mẫu." /></div>
          ) : (
            <div className="card stack" style={{ ['--gap' as string]: '12px' }}>
              <div className="row-between">
                <SectionHead id="ai-result" title={result.memberName}
                  description={`${result.summary} · ${result.recommendedDaysPerWeek} buổi/tuần`} />
                <button type="button" className="btn btn-secondary" disabled={save.isPending || !auth}
                  onClick={() => save.mutate()}>
                  {save.isPending ? <Spinner label="Đang lưu" /> : <Save size={16} aria-hidden="true" />} Lưu thành kế hoạch
                </button>
              </div>
              <p className="muted" style={{ margin: 0 }}><strong>Lý do:</strong> {result.rationale}</p>

              <div className="stack" style={{ ['--gap' as string]: '12px' }}>
                {byDay.map(([day, list]) => (
                  <div key={day} className="stack" style={{ ['--gap' as string]: '6px' }}>
                    <span className="eyebrow">{DAY_LABEL[day] ?? day}</span>
                    <div className="grid-auto" style={{ ['--min' as string]: '220px', ['--gap' as string]: '8px' }}>
                      {list.map((e, i) => (
                        <div key={i} className="ex-item">
                          <strong>{e.exerciseName}</strong>
                          <span className="small muted">{exerciseMeta(e)}</span>
                          {e.note && <span className="small">{e.note}</span>}
                        </div>
                      ))}
                    </div>
                  </div>
                ))}
              </div>

              <p className="small" style={{ color: 'var(--warn)' }}>{result.disclaimer}</p>
            </div>
          )}
      </section>
    </main>
  );
}

function exerciseMeta(e: { sets?: number | null; reps?: number | null; durationMinutes?: number | null; startTime?: string | null }): string {
  const parts: string[] = [];
  if (e.sets) parts.push(`${e.sets} hiệp`);
  if (e.reps) parts.push(`${e.reps} lần`);
  if (e.durationMinutes) parts.push(`${e.durationMinutes} phút`);
  return parts.join(' · ') || '—';
}

function groupByDay(exercises: AiWorkoutRecommendationResponse['exercises']): Array<[string, AiWorkoutRecommendationResponse['exercises']]> {
  const map = new Map<string, AiWorkoutRecommendationResponse['exercises']>();
  exercises.forEach((e) => {
    const k = e.dayOfWeek || 'OTHER';
    if (!map.has(k)) map.set(k, []);
    map.get(k)!.push(e);
  });
  return [...map.entries()].sort((a, b) => DAY_ORDER.indexOf(a[0]) - DAY_ORDER.indexOf(b[0]));
}

function toExercises(r: AiWorkoutRecommendationResponse): WorkoutPlanExercise[] {
  return r.exercises.map((e) => ({
    dayOfWeek: e.dayOfWeek,
    startTime: e.startTime ?? null,
    exerciseName: e.exerciseName,
    sets: e.sets ?? null,
    reps: e.reps ?? null,
    durationMinutes: e.durationMinutes ?? null,
    notes: e.note ?? null,
  }));
}

const goalLabel = (g?: string | null) => ({
  WEIGHT_LOSS: 'Giảm cân', MUSCLE_GAIN: 'Tăng cơ', STRENGTH: 'Sức mạnh',
  ENDURANCE: 'Sức bền', FLEXIBILITY: 'Dẻo dai', GENERAL_FITNESS: 'Thể lực chung',
} as Record<string, string>)[g ?? ''] ?? (g ?? '—');

const levelLabel = (l?: string | null) => ({
  BEGINNER: 'Mới bắt đầu', INTERMEDIATE: 'Trung cấp', ADVANCED: 'Nâng cao',
} as Record<string, string>)[l ?? ''] ?? (l ?? '—');
