import { useMemo, useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { BellRing, CalendarDays, ClipboardList, Dumbbell, Search, Users, UserRound } from 'lucide-react';
import { coachApi } from '../../api/endpoints';
import { errorMessage } from '../../api/client';
import type { SessionResultResponse, UserResponse, WorkoutPlanResponse } from '../../api/types';
import { addDays, dmyhm, goalLabel, initials, levelLabel, toDateOnly } from '../../lib/format';
import { WorkoutDayList } from '../../components/WorkoutSchedule';
import {
  Badge, Dialog, Empty, ErrorBox, SkeletonRows, Spinner, StatusBadge, useDebounced, useToast,
} from '../../components/ui';
import { CreateWorkoutPlanDialog } from '../../components/WorkoutPlanDialog';

const planStatusMap: Record<string, [string, string]> = {
  DRAFT: ['Nháp', 'neutral'],
  ACTIVE: ['Đang áp dụng', 'success'],
  COMPLETED: ['Hoàn thành', 'info'],
  ARCHIVED: ['Lưu trữ', 'neutral'],
};

const attendanceMap: Record<string, [string, string]> = {
  ATTENDED: ['Có mặt', 'success'],
  NO_SHOW: ['Vắng mặt', 'danger'],
  BOOKED: ['Chưa điểm danh', 'warn'],
};

export default function CoachRoster() {
  const [classId, setClassId] = useState<number | null>(null);
  const [search, setSearch] = useState('');
  const debounced = useDebounced(search, 300);
  const [selected, setSelected] = useState<UserResponse | null>(null);

  const classesQ = useQuery({ queryKey: ['coach-my-classes'], queryFn: coachApi.myClasses });

  const allMembersQ = useQuery({
    queryKey: ['coach-my-members', classId == null ? debounced.trim() : ''],
    queryFn: () => coachApi.myMembers(classId == null ? (debounced.trim() || undefined) : undefined),
    enabled: classId == null,
  });

  const classMembersQ = useQuery({
    queryKey: ['coach-class-members', classId],
    queryFn: () => coachApi.classMembers(classId!),
    enabled: classId != null,
  });

  const activeQ = classId == null ? allMembersQ : classMembersQ;
  const members = activeQ.data ?? [];
  const classes = classesQ.data ?? [];
  const selectedClass = classes.find((c) => c.classId === classId) ?? null;

  const filtered = useMemo(() => {
    const kw = search.trim().toLowerCase();
    if (!kw) return members;
    return members.filter((u) =>
      u.fullName.toLowerCase().includes(kw) ||
      u.phone.includes(kw) ||
      (u.email ?? '').toLowerCase().includes(kw));
  }, [members, search]);

  // Trong một lớp: tách người còn buổi sắp tới khỏi người chỉ đặt các buổi đã qua.
  const current = selectedClass ? filtered.filter((m) => m.nextSessionAt) : filtered;
  const past = selectedClass ? filtered.filter((m) => !m.nextSessionAt) : [];
  const pastTotal = selectedClass ? selectedClass.memberCount - selectedClass.upcomingMemberCount : 0;

  return (
    <main className="page">
      <div className="page-head">
        <div>
          <h1 className="page-title">Lớp &amp; học viên</h1>
          <p className="page-sub">
            {classes.length > 0
              ? `Bạn phụ trách ${classes.length} lớp — hiển thị cả khi tuần này không có buổi dạy. Chọn lớp để xem và tìm học viên.`
              : 'Các lớp và học viên bạn phụ trách.'}
          </p>
        </div>
      </div>

      <section className="stack" style={{ ['--gap' as string]: '12px' }}>
        <div className="row-between">
          <h2 className="strong">Lớp tôi phụ trách</h2>
          {classesQ.isFetching && <span className="small muted">Đang tải…</span>}
        </div>
        {classesQ.isError ? <ErrorBox error={classesQ.error} onRetry={() => classesQ.refetch()} />
          : classesQ.isLoading ? <SkeletonRows rows={2} />
          : classes.length === 0 ? (
            <div className="card">
              <Empty title="Bạn chưa được phân công lớp nào" icon={<Users size={32} aria-hidden="true" />}>
                <span>Khi quản lý xếp lớp/buổi dạy cho bạn, lớp sẽ xuất hiện ở đây kể cả tuần này không có buổi.</span>
              </Empty>
            </div>
          ) : (
            <div className="grid-auto" style={{ ['--min' as string]: '190px' }}>
              <ClassCard active={classId == null} title="Tất cả học viên" subtitle="Tìm trên mọi lớp"
                onClick={() => setClassId(null)} />
              {classes.map((c) => (
                <ClassCard key={c.classId} active={classId === c.classId} title={c.className}
                  subtitle={[c.sportName, levelLabel[c.level] ?? c.level].filter(Boolean).join(' · ')}
                  count={c.upcomingMemberCount} pastCount={c.memberCount - c.upcomingMemberCount}
                  noSchedule={c.upcomingSessionCount === 0} onClick={() => setClassId(c.classId)} />
              ))}
            </div>
          )}
      </section>

      <section className="card stack" style={{ ['--gap' as string]: '12px', marginTop: 16 }}>
        <div className="row-between" style={{ ['--gap' as string]: '12px', flexWrap: 'wrap' }}>
          <div>
            <h2 className="strong">{selectedClass ? `Học viên · ${selectedClass.className}` : 'Học viên của tôi'}</h2>
            <p className="small muted" style={{ margin: 0 }}>
              {selectedClass
                ? `${selectedClass.upcomingMemberCount} học viên đang học${pastTotal > 0 ? ` · ${pastTotal} chỉ học các buổi đã qua` : ''}`
                  + (selectedClass.upcomingSessionCount === 0 ? ' · lớp chưa có buổi sắp tới' : '')
                : 'Tìm theo tên, số điện thoại hoặc email trong các lớp bạn dạy.'}
            </p>
          </div>
          <div className="row" style={{ ['--gap' as string]: '8px', flexWrap: 'nowrap', flex: '1 1 220px', maxWidth: 340 }}>
            <Search size={16} aria-hidden="true" style={{ flex: 'none' }} />
            <input className="input" placeholder="Tìm học viên…" value={search} onChange={(e) => setSearch(e.target.value)} />
          </div>
        </div>

        {activeQ.isLoading ? <SkeletonRows rows={4} />
          : activeQ.isError ? <ErrorBox error={activeQ.error} onRetry={() => activeQ.refetch()} />
          : filtered.length === 0 ? (
            <Empty
              title={members.length === 0 ? 'Chưa có học viên nào' : 'Không tìm thấy học viên phù hợp'}
              icon={<UserRound size={32} aria-hidden="true" />}>
              <span>{members.length === 0
                ? 'Học viên sẽ xuất hiện khi họ đặt buổi trong lớp bạn phụ trách.'
                : 'Thử từ khóa khác hoặc chọn lớp khác.'}</span>
            </Empty>
          ) : (
            <div className="stack" style={{ ['--gap' as string]: '8px' }}>
              {selectedClass && past.length > 0 && current.length > 0 && <span className="eyebrow">Đang học · có buổi sắp tới</span>}
              {current.map((m) => (
                <MemberRow key={m.userId} member={m} onOpen={() => setSelected(m)}
                  note={selectedClass && m.nextSessionAt ? `Buổi tới: ${dmyhm(m.nextSessionAt)}` : undefined} />
              ))}
              {past.length > 0 && (
                <>
                  <span className="eyebrow" style={{ marginTop: current.length > 0 ? 8 : 0 }}>Đã từng học · không còn buổi sắp tới</span>
                  {past.map((m) => (
                    <MemberRow key={m.userId} member={m} dim onOpen={() => setSelected(m)}
                      note={m.lastSessionAt ? `Buổi gần nhất: ${dmyhm(m.lastSessionAt)}` : 'Không còn buổi sắp tới'} />
                  ))}
                </>
              )}
            </div>
          )}
      </section>

      {selected && <MemberDetailDialog member={selected} onClose={() => setSelected(null)} />}
    </main>
  );
}

function ClassCard({ active, title, subtitle, count, pastCount, noSchedule, onClick }: {
  active: boolean; title: string; subtitle?: string; count?: number; pastCount?: number; noSchedule?: boolean; onClick: () => void;
}) {
  return (
    <button type="button" onClick={onClick} className="stack" style={{
      ['--gap' as string]: '4px', textAlign: 'left', font: 'inherit', cursor: 'pointer', width: '100%',
      padding: 16, borderRadius: 12,
      border: active ? '2px solid var(--primary)' : '1px solid var(--line-soft)',
      background: active ? 'var(--primary-soft)' : '#fff',
    }}>
      <span className="row-between" style={{ ['--gap' as string]: '8px', width: '100%' }}>
        <span className="strong" style={{ fontSize: 16 }}>{title}</span>
        {noSchedule && <Badge tone="warn">Chưa có lịch</Badge>}
      </span>
      {subtitle && <span className="small muted">{subtitle}</span>}
      {count != null && (
        <span className="small">
          <Users size={12} aria-hidden="true" style={{ verticalAlign: -2 }} /> {count} đang học
          {pastCount ? <span className="muted"> · {pastCount} đã từng học</span> : null}
        </span>
      )}
    </button>
  );
}

function MemberRow({ member, onOpen, note, dim }: {
  member: UserResponse; onOpen: () => void; note?: string; dim?: boolean;
}) {
  const p = member.memberProfile;
  return (
    <div role="button" tabIndex={0} onClick={onOpen}
      onKeyDown={(e) => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); onOpen(); } }}
      className="row-between" style={{
        padding: 12, borderRadius: 10, border: '1px solid var(--line-soft)', background: '#fff',
        ['--gap' as string]: '12px', flexWrap: 'wrap', textAlign: 'left', font: 'inherit', cursor: 'pointer', width: '100%',
        opacity: dim ? 0.7 : 1,
      }}>
      <div className="row" style={{ ['--gap' as string]: '12px', minWidth: 0 }}>
        <span className="avatar avatar-soft" style={{ width: 36, height: 36, fontSize: 12 }}>{initials(member.fullName)}</span>
        <div style={{ minWidth: 0 }}>
          <div className="strong">{member.fullName}</div>
          <div className="small muted">{member.phone}{member.email ? ` · ${member.email}` : ''}</div>
          {note && <div className="small" style={{ color: dim ? 'var(--muted)' : 'var(--primary)' }}>{note}</div>}
        </div>
      </div>
      <div className="row" style={{ ['--gap' as string]: '8px', flexWrap: 'wrap' }}>
        {p?.fitnessGoal && <Badge tone="info">{goalLabel[p.fitnessGoal] ?? p.fitnessGoal}</Badge>}
        {p?.experienceLevel && <Badge tone="neutral">{levelLabel[p.experienceLevel] ?? p.experienceLevel}</Badge>}
        <span className="small strong" style={{ color: 'var(--primary)' }}>Xem hồ sơ →</span>
      </div>
    </div>
  );
}

function Stat({ label, value }: { label: string; value: string }) {
  return (
    <div className="field" style={{ padding: '12px 12px', borderRadius: 10, background: '#f7f8f5' }}>
      <span className="eyebrow">{label}</span>
      <span className="strong" style={{ fontSize: 18 }}>{value}</span>
    </div>
  );
}

function Field({ label, value }: { label: string; value: string }) {
  return (
    <div className="field">
      <span className="eyebrow">{label}</span>
      <span className="strong">{value}</span>
    </div>
  );
}

function MemberDetailDialog({ member, onClose }: { member: UserResponse; onClose: () => void }) {
  const [planOpen, setPlanOpen] = useState(false);
  const [notifyOpen, setNotifyOpen] = useState(false);

  const profileQ = useQuery({
    queryKey: ['coach-member-profile', member.userId],
    queryFn: () => coachApi.memberProfile(member.userId),
  });
  const plansQ = useQuery({
    queryKey: ['coach-member-plans', member.userId],
    queryFn: () => coachApi.workoutPlans.byMember(member.userId),
  });
  const resultsQ = useQuery({
    queryKey: ['coach-member-results', member.userId],
    queryFn: () => coachApi.sessionResults.byMember(member.userId),
  });

  const scheduleQ = useQuery({
    queryKey: ['coach-member-schedule', member.userId],
    queryFn: () => {
      const from = toDateOnly(new Date());
      return coachApi.memberWorkoutSchedule(member.userId, from, toDateOnly(addDays(new Date(), 30)));
    },
  });

  const user = profileQ.data ?? member;
  const p = user.memberProfile;
  const plans = plansQ.data ?? [];
  const results = resultsQ.data ?? [];

  const attended = results.filter((r) => r.attendanceStatus === 'ATTENDED').length;
  const scored = results.filter((r) => r.performanceScore != null);
  const avgScore = scored.length
    ? (scored.reduce((sum, r) => sum + (r.performanceScore ?? 0), 0) / scored.length).toFixed(1)
    : '—';
  const attendanceRate = results.length ? Math.round((attended / results.length) * 100) : null;

  return (
    <>
      <Dialog open wide onClose={onClose} title={`Hồ sơ học viên · ${user.fullName}`}
        actions={<>
          <button type="button" className="btn btn-ghost" onClick={() => setNotifyOpen(true)}>
            <BellRing size={16} aria-hidden="true" /> Gửi thông báo
          </button>
          <button type="button" className="btn btn-primary" onClick={() => setPlanOpen(true)}>
            <Dumbbell size={16} aria-hidden="true" /> Lên kế hoạch tập
          </button>
          <button type="button" className="btn btn-ghost" onClick={onClose}>Đóng</button>
        </>}>
        {profileQ.isLoading ? <SkeletonRows rows={4} />
          : profileQ.isError ? <ErrorBox error={profileQ.error} onRetry={() => profileQ.refetch()} />
          : (
            <div className="stack" style={{ ['--gap' as string]: '16px' }}>
              <div className="grid-auto" style={{ ['--min' as string]: '160px' }}>
                <Field label="Họ tên" value={user.fullName} />
                <Field label="Số điện thoại" value={user.phone} />
                <Field label="Email" value={user.email || 'Chưa cập nhật'} />
                <Field label="Mã học viên" value={p?.memberCode ?? '—'} />
                <Field label="Mục tiêu tập luyện" value={p?.fitnessGoal ? (goalLabel[p.fitnessGoal] ?? p.fitnessGoal) : 'Chưa cập nhật'} />
                <Field label="Trình độ" value={p?.experienceLevel ? (levelLabel[p.experienceLevel] ?? p.experienceLevel) : 'Chưa cập nhật'} />
                <Field label="Chiều cao" value={p?.heightCm != null ? `${p.heightCm} cm` : '—'} />
                <Field label="Cân nặng" value={p?.weightKg != null ? `${p.weightKg} kg` : '—'} />
                <Field label="Liên hệ khẩn cấp" value={p?.emergencyContact || '—'} />
              </div>

              {p?.medicalNotes && (
                <div className="alert alert-info">
                  <span><strong>Lưu ý y tế:</strong> {p.medicalNotes}</span>
                </div>
              )}

              <div className="grid-auto" style={{ ['--min' as string]: '150px' }}>
                <Stat label="Buổi đã đánh giá" value={String(results.length)} />
                <Stat label="Tỉ lệ có mặt" value={attendanceRate == null ? '—' : `${attendanceRate}%`} />
                <Stat label="Điểm trung bình" value={avgScore === '—' ? '—' : `${avgScore}/5`} />
                <Stat label="Kế hoạch tập" value={String(plans.length)} />
              </div>

              <section className="stack" style={{ ['--gap' as string]: '8px' }}>
                <div className="row" style={{ ['--gap' as string]: '8px' }}>
                  <CalendarDays size={16} aria-hidden="true" />
                  <h3 className="strong" style={{ margin: 0 }}>Lịch tập theo ngày</h3>
                </div>
                {scheduleQ.isLoading ? <SkeletonRows rows={2} />
                  : scheduleQ.isError ? <ErrorBox error={scheduleQ.error} onRetry={() => scheduleQ.refetch()} />
                  : <WorkoutDayList days={scheduleQ.data} emptyText="Học viên chưa có bài tập nào trong 30 ngày tới. Tạo kế hoạch để bài hiện trên lịch." />}
              </section>

              <section className="stack" style={{ ['--gap' as string]: '8px' }}>
                <div className="row" style={{ ['--gap' as string]: '8px' }}>
                  <Dumbbell size={16} aria-hidden="true" />
                  <h3 className="strong" style={{ margin: 0 }}>Kế hoạch tập luyện</h3>
                </div>
                {plansQ.isLoading ? <SkeletonRows rows={2} />
                  : plansQ.isError ? <ErrorBox error={plansQ.error} onRetry={() => plansQ.refetch()} />
                  : plans.length === 0 ? <p className="small muted" style={{ margin: 0 }}>Chưa có kế hoạch nào cho học viên này.</p>
                  : (
                    <div className="stack" style={{ ['--gap' as string]: '8px' }}>
                      {plans.map((plan) => <PlanRow key={plan.planId} plan={plan} />)}
                    </div>
                  )}
              </section>

              <section className="stack" style={{ ['--gap' as string]: '8px' }}>
                <div className="row" style={{ ['--gap' as string]: '8px' }}>
                  <ClipboardList size={16} aria-hidden="true" />
                  <h3 className="strong" style={{ margin: 0 }}>Đánh giá theo từng buổi</h3>
                </div>
                {resultsQ.isLoading ? <SkeletonRows rows={3} />
                  : resultsQ.isError ? <ErrorBox error={resultsQ.error} onRetry={() => resultsQ.refetch()} />
                  : results.length === 0 ? (
                    <p className="small muted" style={{ margin: 0 }}>
                      Chưa có đánh giá nào. Mở “Điểm danh &amp; kết quả” của một buổi dạy để ghi nhận xét cho học viên.
                    </p>
                  ) : (
                    <div className="stack" style={{ ['--gap' as string]: '8px' }}>
                      {results.map((r) => <ReviewRow key={r.resultId} review={r} />)}
                    </div>
                  )}
              </section>
            </div>
          )}
      </Dialog>

      {planOpen && (
        <CreateWorkoutPlanDialog
          onClose={() => setPlanOpen(false)}
          initialMember={{ userId: user.userId, fullName: user.fullName }}
        />
      )}

      {notifyOpen && <MemberNotificationDialog member={user} onClose={() => setNotifyOpen(false)} />}
    </>
  );
}

function PlanRow({ plan }: { plan: WorkoutPlanResponse }) {
  return (
    <div className="row-between" style={{ padding: '8px 12px', borderRadius: 8, background: '#f7f8f5', ['--gap' as string]: '8px', flexWrap: 'wrap' }}>
      <div style={{ minWidth: 0 }}>
        <span className="strong">{plan.title}</span>
        <span className="small muted"> · {plan.exercises.length} bài tập</span>
      </div>
      <StatusBadge map={planStatusMap} value={plan.status} />
    </div>
  );
}

function ReviewRow({ review }: { review: SessionResultResponse }) {
  const when = review.sessionStartTime ?? review.createdAt;
  const stars = review.performanceScore != null ? `${'★'.repeat(review.performanceScore)}${'☆'.repeat(5 - review.performanceScore)}` : null;
  return (
    <div className="stack" style={{ padding: 12, borderRadius: 10, border: '1px solid var(--line-soft)', ['--gap' as string]: '4px' }}>
      <div className="row-between" style={{ ['--gap' as string]: '8px', flexWrap: 'wrap' }}>
        <span className="small strong">{dmyhm(when)}</span>
        <div className="row" style={{ ['--gap' as string]: '8px', flexWrap: 'wrap' }}>
          <StatusBadge map={attendanceMap} value={review.attendanceStatus} />
          {stars && <span className="small" style={{ color: '#c98a15', letterSpacing: 1 }} aria-label={`${review.performanceScore}/5`}>{stars}</span>}
        </div>
      </div>
      {review.coachFeedback && <div className="small"><strong>Nhận xét:</strong> {review.coachFeedback}</div>}
      {review.progressNote && <div className="small muted"><strong>Tiến độ:</strong> {review.progressNote}</div>}
      {!review.coachFeedback && !review.progressNote && <span className="small muted">Không có nhận xét chi tiết.</span>}
    </div>
  );
}

function MemberNotificationDialog({ member, onClose }: { member: UserResponse; onClose: () => void }) {
  const toast = useToast();
  const qc = useQueryClient();
  const [title, setTitle] = useState('');
  const [message, setMessage] = useState('');
  const [type, setType] = useState('REMINDER');

  const send = useMutation({
    mutationFn: () => coachApi.notifications.send({
      recipientUserId: member.userId,
      title: title.trim(),
      message: message.trim(),
      type,
    }),
    onSuccess: () => {
      toast(`Đã gửi thông báo tới ${member.fullName}.`);
      qc.invalidateQueries({ queryKey: ['coach-notifs-sent'] });
      onClose();
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  function submit(e: FormEvent) {
    e.preventDefault();
    if (!title.trim() || !message.trim()) {
      toast('Nhập tiêu đề và nội dung.', 'error');
      return;
    }
    send.mutate();
  }

  return (
    <Dialog open onClose={onClose} title={`Gửi thông báo · ${member.fullName}`}
      actions={<>
        <button type="button" className="btn btn-ghost" onClick={onClose}>Huỷ</button>
        <button type="submit" form="member-notif-form" className="btn btn-primary" disabled={send.isPending}>
          {send.isPending ? <Spinner /> : <BellRing size={16} aria-hidden="true" />} Gửi
        </button>
      </>}>
      <form id="member-notif-form" className="stack" onSubmit={submit} noValidate style={{ ['--gap' as string]: '12px' }}>
        <div className="grid-auto" style={{ ['--min' as string]: '200px' }}>
          <div className="field">
            <label className="label" htmlFor="mn-title">Tiêu đề *</label>
            <input id="mn-title" className="input" value={title} onChange={(e) => setTitle(e.target.value)}
              placeholder="Ví dụ: Nhắc lịch tập" />
          </div>
          <div className="field">
            <label className="label" htmlFor="mn-type">Loại</label>
            <select id="mn-type" className="select" value={type} onChange={(e) => setType(e.target.value)}>
              <option value="REMINDER">Lời nhắc</option>
              <option value="GENERAL">Thông báo chung</option>
              <option value="SCHEDULE_CHANGE">Lịch thay đổi</option>
            </select>
          </div>
        </div>
        <div className="field">
          <label className="label" htmlFor="mn-message">Nội dung *</label>
          <textarea id="mn-message" className="input" style={{ height: 'auto', minHeight: 90, paddingTop: 12, paddingBottom: 12 }}
            value={message} onChange={(e) => setMessage(e.target.value)} />
        </div>
      </form>
    </Dialog>
  );
}
