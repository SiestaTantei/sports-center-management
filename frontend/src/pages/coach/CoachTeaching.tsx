import { useMemo, useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Link } from 'react-router-dom';
import { CalendarDays, CalendarX2, Check, ChevronLeft, ChevronRight, ClipboardList, Clock, MapPin, Star, UserRound, UserX } from 'lucide-react';
import { bookingApi, coachApi, catalogApi } from '../../api/endpoints';
import { errorMessage } from '../../api/client';
import type { SessionRosterEntry, SessionResultResponse } from '../../api/types';
import { addDays, attendanceWindow, dmy, dowLong, hm, sessionStatus, startOfWeek, toDateOnly } from '../../lib/format';
import { Badge, Dialog, Empty, ErrorBox, SkeletonRows, Spinner, StatusBadge, useToast } from '../../components/ui';
import { WorkoutDayList } from '../../components/WorkoutSchedule';

const bookingStatusMap: Record<string, [string, string]> = {
  BOOKED: ['Chờ điểm danh', 'warn'],
  ATTENDED: ['Có mặt', 'success'],
  NO_SHOW: ['Vắng mặt', 'danger'],
  CANCELLED: ['Đã huỷ', 'neutral'],
};

export default function CoachTeaching() {
  const [weekStart, setWeekStart] = useState(() => startOfWeek(new Date()));
  const [openSessionId, setOpenSessionId] = useState<number | null>(null);

  const q = useQuery({
    queryKey: ['my-schedule', toDateOnly(weekStart)],
    queryFn: () => catalogApi.mySchedule({ fromDate: weekStart.toISOString(), toDate: addDays(weekStart, 7).toISOString() }),
  });

  const sessions = useMemo(() =>
    [...(q.data?.items ?? [])]
      .filter((s) => s.status !== 'CANCELLED')
      .sort((a, b) => a.startTime.localeCompare(b.startTime)), [q.data]);

  return (
    <main className="page">
      <div className="page-head">
        <div>
          <h1 className="page-title">Điểm danh &amp; kết quả</h1>
          <p className="page-sub">
            {dmy(weekStart)} – {dmy(addDays(weekStart, 6))} · {sessions.length} buổi dạy. Chọn buổi để điểm danh và ghi kết quả.
          </p>
        </div>
        <div className="row" style={{ ['--gap' as string]: '8px' }}>
          <button type="button" className="icon-btn" aria-label="Tuần trước" onClick={() => setWeekStart((w) => addDays(w, -7))}><ChevronLeft size={18} /></button>
          <button type="button" className="btn btn-sm btn-ghost" onClick={() => setWeekStart(startOfWeek(new Date()))}>Tuần này</button>
          <button type="button" className="icon-btn" aria-label="Tuần sau" onClick={() => setWeekStart((w) => addDays(w, 7))}><ChevronRight size={18} /></button>
        </div>
      </div>

      {q.isLoading ? <SkeletonRows rows={4} />
        : q.isError ? <ErrorBox error={q.error} onRetry={() => q.refetch()} />
        : sessions.length === 0 ? (
          <div className="card">
            <Empty title="Tuần này bạn không có buổi dạy nào" icon={<CalendarX2 size={36} aria-hidden="true" />}>
              <span>Bạn vẫn có thể xem các lớp và học viên mình phụ trách, kể cả khi tuần này không có buổi.</span>
              <Link to="/coach/roster" className="btn btn-sm btn-primary" style={{ marginTop: 8 }}>Xem lớp &amp; học viên</Link>
            </Empty>
          </div>
        ) : (
          <div className="stack" style={{ ['--gap' as string]: '12px' }}>
            {sessions.map((s) => (
              <section key={s.sessionId} className="card row-between" style={{ ['--gap' as string]: '12px', flexWrap: 'wrap' }}>
                <div style={{ minWidth: 0 }}>
                  <div className="row" style={{ ['--gap' as string]: '8px', flexWrap: 'wrap' }}>
                    <span className="strong" style={{ fontSize: 16 }}>{s.className}</span>
                    <StatusBadge map={sessionStatus} value={s.status} />
                  </div>
                  <div className="small muted row" style={{ ['--gap' as string]: '4px 12px', marginTop: 4 }}>
                    <span><Clock size={13} aria-hidden="true" style={{ verticalAlign: -2 }} /> {dowLong(new Date(s.startTime))} {dmy(s.startTime)} · {hm(s.startTime)}–{hm(s.endTime)}</span>
                    <span><MapPin size={13} aria-hidden="true" style={{ verticalAlign: -2 }} /> {s.roomName}</span>
                    <span>{s.enrolledCount}/{s.maxCapacity} học viên</span>
                  </div>
                </div>
                <button type="button" className="btn btn-primary btn-sm" onClick={() => setOpenSessionId(s.sessionId)}>
                  <ClipboardList size={16} aria-hidden="true" /> Điểm danh & kết quả
                </button>
              </section>
            ))}
          </div>
        )}

      {openSessionId != null && (
        <SessionDetailDialog sessionId={openSessionId} onClose={() => setOpenSessionId(null)} />
      )}
    </main>
  );
}

function SessionDetailDialog({ sessionId, onClose }: { sessionId: number; onClose: () => void }) {
  const rosterQ = useQuery({ queryKey: ['coach-roster', sessionId], queryFn: () => coachApi.roster(sessionId) });
  const resultsQ = useQuery({ queryKey: ['coach-results', sessionId], queryFn: () => coachApi.sessionResults.bySession(sessionId) });
  const [recordFor, setRecordFor] = useState<SessionRosterEntry | null>(null);
  const [profileFor, setProfileFor] = useState<SessionRosterEntry | null>(null);

  const resultByMember = useMemo(() => {
    const m = new Map<number, SessionResultResponse>();
    (resultsQ.data ?? []).forEach((r) => m.set(r.memberId, r));
    return m;
  }, [resultsQ.data]);

  return (
    <>
      <Dialog open onClose={onClose} title={rosterQ.data ? `Buổi học · ${rosterQ.data.className}` : 'Buổi học'}>
        {rosterQ.isLoading ? <SkeletonRows rows={3} />
          : rosterQ.isError ? <ErrorBox error={rosterQ.error} onRetry={() => rosterQ.refetch()} />
          : rosterQ.data ? (
            <div className="stack" style={{ ['--gap' as string]: '12px' }}>
              <p className="small muted" style={{ margin: 0 }}>
                {dmy(rosterQ.data.startTime)} · {hm(rosterQ.data.startTime)}–{hm(rosterQ.data.endTime)} · {rosterQ.data.enrolledCount}/{rosterQ.data.maxCapacity} học viên
              </p>
              {(() => {
                const win = attendanceWindow(rosterQ.data.startTime, rosterQ.data.endTime);
                if (win.closed) return <div className="alert alert-info">Đã khoá sổ điểm danh (24 giờ sau khi buổi học kết thúc).</div>;
                if (!win.canCheckIn) return <div className="alert alert-info">Điểm danh mở lúc <strong>{hm(win.opensAt)}</strong> {dmy(rosterQ.data.startTime)} (30 phút trước giờ học).</div>;
                if (!win.canNoShow) return <p className="hint" style={{ margin: 0 }}>Chỉ đánh dấu vắng được sau khi buổi học bắt đầu ({hm(rosterQ.data.startTime)}).</p>;
                return null;
              })()}
              {rosterQ.data.members.length === 0 && <Empty title="Chưa có học viên nào đặt chỗ" />}
              {rosterQ.data.members.map((m) => {
                const result = resultByMember.get(m.memberId);
                return (
                  <RosterRow key={m.bookingId} entry={m} sessionId={sessionId} recorded={!!result}
                    attendance={attendanceWindow(rosterQ.data!.startTime, rosterQ.data!.endTime)}
                    onRecord={() => setRecordFor(m)} onProfile={() => setProfileFor(m)} />
                );
              })}
            </div>
          ) : null}
        </Dialog>

        {profileFor && (
          <MemberProfileDialog member={profileFor} onClose={() => setProfileFor(null)} />
        )}

        {recordFor && (
          <RecordResultDialog sessionId={sessionId} member={recordFor} onClose={() => setRecordFor(null)} />
        )}
      </>
  );
}

function RosterRow({ entry, sessionId, recorded, attendance: win, onRecord, onProfile }: {
  entry: SessionRosterEntry; sessionId: number; recorded: boolean;
  attendance: ReturnType<typeof attendanceWindow>; onRecord: () => void; onProfile: () => void;
}) {
  const toast = useToast();
  const qc = useQueryClient();
  const invalidate = () => {
    qc.invalidateQueries({ queryKey: ['coach-roster', sessionId] });
    qc.invalidateQueries({ queryKey: ['coach-results', sessionId] });
  };

  const checkIn = useMutation({
    mutationFn: () => bookingApi.checkIn(entry.bookingId),
    onSuccess: () => { toast(`${entry.memberName}: đã điểm danh.`); invalidate(); },
    onError: (e) => toast(errorMessage(e), 'error'),
  });
  const noShow = useMutation({
    mutationFn: () => bookingApi.markNoShow(entry.bookingId),
    onSuccess: () => { toast(`${entry.memberName}: vắng mặt.`); invalidate(); },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const pending = entry.status === 'BOOKED';

  return (
    <div className="row-between" style={{
      padding: 12, borderRadius: 10, border: '1px solid var(--line-soft)',
      background: pending ? 'var(--primary-soft)' : '#f7f8f5', ['--gap' as string]: '12px', flexWrap: 'wrap',
    }}>
      <div style={{ minWidth: 0, flex: '1 1 160px' }}>
        <div className="strong">{entry.memberName}</div>
        <div className="row" style={{ ['--gap' as string]: '8px', marginTop: 2 }}>
          <StatusBadge map={bookingStatusMap} value={entry.status} />
          {recorded && <Badge tone="lime">Đã có kết quả</Badge>}
        </div>
      </div>
      <div className="row" style={{ ['--gap' as string]: '8px', flexWrap: 'nowrap' }}>
        <>
          <button type="button" className="btn btn-sm btn-primary" aria-pressed={entry.status === 'ATTENDED'}
            disabled={!win.canCheckIn || checkIn.isPending || entry.status === 'ATTENDED'}
            title={!win.canCheckIn ? (win.closed ? 'Đã khoá sổ điểm danh' : 'Chưa tới giờ điểm danh') : undefined}
            onClick={() => checkIn.mutate()}>
            {checkIn.isPending ? <Spinner /> : <Check size={15} aria-hidden="true" />} Có mặt
          </button>
          <button type="button" className="btn btn-sm btn-ghost" aria-pressed={entry.status === 'NO_SHOW'}
            disabled={!win.canNoShow || noShow.isPending || entry.status === 'NO_SHOW'}
            title={!win.canNoShow ? (win.closed ? 'Đã khoá sổ điểm danh' : 'Chỉ đánh vắng sau khi buổi học bắt đầu') : undefined}
            onClick={() => noShow.mutate()}>
            {noShow.isPending ? <Spinner /> : <UserX size={15} aria-hidden="true" />} Vắng
          </button>
        </>
        <button type="button" className="btn btn-sm btn-ghost" onClick={onProfile}>
          <UserRound size={15} aria-hidden="true" /> Hồ sơ
        </button>
        <button type="button" className="btn btn-sm btn-ghost" onClick={onRecord}>
          <ClipboardList size={15} aria-hidden="true" /> Kết quả
        </button>
      </div>
    </div>
  );
}

function MemberProfileDialog({ member, onClose }: { member: SessionRosterEntry; onClose: () => void }) {
  const q = useQuery({ queryKey: ['coach-member-profile', member.memberId], queryFn: () => coachApi.memberProfile(member.memberId) });
  const scheduleQ = useQuery({
    queryKey: ['coach-member-schedule', member.memberId],
    queryFn: () => coachApi.memberWorkoutSchedule(
      member.memberId,
      toDateOnly(new Date()),
      toDateOnly(addDays(new Date(), 30))),
  });
  const p = q.data?.memberProfile;

  return (
    <Dialog open onClose={onClose} title={`Hồ sơ · ${member.memberName}`}
      actions={<button type="button" className="btn btn-ghost" onClick={onClose}>Đóng</button>}>
      {q.isLoading ? <SkeletonRows rows={3} />
        : q.isError ? <ErrorBox error={q.error} onRetry={() => q.refetch()} />
        : q.data ? (
          <div className="stack" style={{ ['--gap' as string]: '12px' }}>
            <div className="grid-auto" style={{ ['--min' as string]: '160px' }}>
              <ReadField label="Họ tên" value={q.data.fullName} />
              <ReadField label="Số điện thoại" value={q.data.phone} />
              <ReadField label="Email" value={q.data.email || 'Chưa cập nhật'} />
              <ReadField label="Mã học viên" value={p?.memberCode ?? '—'} />
            </div>
            {p ? (
              <div className="grid-auto" style={{ ['--min' as string]: '160px' }}>
                <ReadField label="Mục tiêu tập luyện" value={goalLabel(p.fitnessGoal)} />
                <ReadField label="Trình độ" value={levelLabel(p.experienceLevel)} />
                <ReadField label="Chiều cao" value={p.heightCm != null ? `${p.heightCm} cm` : '—'} />
                <ReadField label="Cân nặng" value={p.weightKg != null ? `${p.weightKg} kg` : '—'} />
                <ReadField label="Liên hệ khẩn cấp" value={p.emergencyContact || '—'} />
              </div>
            ) : <p className="small muted" style={{ margin: 0 }}>Học viên chưa cập nhật hồ sơ tập luyện.</p>}
            {p?.medicalNotes && (
              <div className="field">
                <span className="eyebrow">Lưu ý y tế</span>
                <span className="strong">{p.medicalNotes}</span>
              </div>
            )}

            <div className="stack" style={{ ['--gap' as string]: '8px' }}>
              <div className="row" style={{ ['--gap' as string]: '8px' }}>
                <CalendarDays size={16} aria-hidden="true" />
                <span className="strong">Lịch tập theo ngày</span>
              </div>
              {scheduleQ.isLoading ? <SkeletonRows rows={2} />
                : scheduleQ.isError ? <ErrorBox error={scheduleQ.error} onRetry={() => scheduleQ.refetch()} />
                : <WorkoutDayList days={scheduleQ.data} emptyText="Chưa có bài tập nào trong 30 ngày tới." />}
            </div>
          </div>
        ) : null}
    </Dialog>
  );
}

function ReadField({ label, value }: { label: string; value: string }) {
  return (
    <div className="field">
      <span className="eyebrow">{label}</span>
      <span className="strong">{value}</span>
    </div>
  );
}

const GOAL_LABELS: Record<string, string> = {
  WEIGHT_LOSS: 'Giảm cân', MUSCLE_GAIN: 'Tăng cơ', ENDURANCE: 'Sức bền',
  FLEXIBILITY: 'Dẻo dai', REHAB: 'Phục hồi', GENERAL_FITNESS: 'Thể lực chung',
};
const LEVEL_LABELS: Record<string, string> = { BEGINNER: 'Mới bắt đầu', INTERMEDIATE: 'Trung cấp', ADVANCED: 'Nâng cao' };
const goalLabel = (v: string) => GOAL_LABELS[v] ?? v;
const levelLabel = (v: string) => LEVEL_LABELS[v] ?? v;

function RecordResultDialog({ sessionId, member, onClose }: {
  sessionId: number; member: SessionRosterEntry; onClose: () => void;
}) {
  const toast = useToast();
  const qc = useQueryClient();
  const [attendance, setAttendance] = useState(entryToAttendance(member.status));
  const [score, setScore] = useState('');
  const [feedback, setFeedback] = useState('');
  const [progress, setProgress] = useState('');

  const save = useMutation({
    mutationFn: () => coachApi.sessionResults.record(sessionId, {
      memberId: member.memberId,
      attendanceStatus: attendance,
      performanceScore: score ? Number(score) : null,
      coachFeedback: feedback.trim() || null,
      progressNote: progress.trim() || null,
    }),
    onSuccess: () => {
      toast('Đã lưu kết quả buổi tập.');
      qc.invalidateQueries({ queryKey: ['coach-results', sessionId] });
      onClose();
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  function submit(e: FormEvent) {
    e.preventDefault();
    save.mutate();
  }

  return (
    <Dialog open onClose={onClose} title={`Kết quả · ${member.memberName}`}
      actions={<>
        <button type="button" className="btn btn-ghost" onClick={onClose}>Huỷ</button>
        <button type="submit" form="record-form" className="btn btn-primary" disabled={save.isPending}>
          {save.isPending ? <Spinner /> : <Star size={16} aria-hidden="true" />} Lưu kết quả
        </button>
      </>}>
      <form id="record-form" className="stack" onSubmit={submit} noValidate style={{ ['--gap' as string]: '12px' }}>
        <div className="grid-auto" style={{ ['--min' as string]: '160px' }}>
          <div className="field">
            <label className="label" htmlFor="rr-att">Trạng thái</label>
            <select id="rr-att" className="select" value={attendance} onChange={(e) => setAttendance(e.target.value)}>
              <option value="ATTENDED">Có mặt</option>
              <option value="NO_SHOW">Vắng mặt</option>
            </select>
          </div>
          <div className="field">
            <label className="label" htmlFor="rr-score">Điểm đánh giá (1–5)</label>
            <select id="rr-score" className="select" value={score} onChange={(e) => setScore(e.target.value)}>
              <option value="">Không chấm</option>
              {[1, 2, 3, 4, 5].map((n) => <option key={n} value={n}>{n} sao</option>)}
            </select>
          </div>
        </div>
        <div className="field">
          <label className="label" htmlFor="rr-feedback">Nhận xét</label>
          <textarea id="rr-feedback" className="input" style={{ height: 'auto', minHeight: 70, paddingTop: 12, paddingBottom: 12 }}
            value={feedback} onChange={(e) => setFeedback(e.target.value)} placeholder="Ví dụ: tư thế tốt, cần tăng sức bền…" />
        </div>
        <div className="field">
          <label className="label" htmlFor="rr-progress">Ghi nhận tiến độ</label>
          <textarea id="rr-progress" className="input" style={{ height: 'auto', minHeight: 70, paddingTop: 12, paddingBottom: 12 }}
            value={progress} onChange={(e) => setProgress(e.target.value)} placeholder="Ví dụ: giảm 1,5kg sau 2 tuần…" />
        </div>
      </form>
    </Dialog>
  );
}

function entryToAttendance(status: string) {
  if (status === 'NO_SHOW') return 'NO_SHOW';
  return 'ATTENDED';
}
