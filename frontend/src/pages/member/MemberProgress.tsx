import { useQuery } from '@tanstack/react-query';
import { Link } from 'react-router-dom';
import { Activity, CalendarCheck2, Dumbbell, MessageSquareText } from 'lucide-react';
import { bookingsApi, coachApi } from '../../api/endpoints';
import { Empty, ErrorBox, SkeletonRows } from '../../components/ui';
import { exerciseMeta, groupExercisesByDay } from '../../components/WorkoutSchedule';
import { bookingStatus, dmy, hm } from '../../lib/format';
import type { BookingStatus } from '../../api/types';

const attendanceLabel: Record<string, string> = {
  ATTENDED: 'Đã tham gia', BOOKED: 'Đã đặt', CANCELLED: 'Đã huỷ', NO_SHOW: 'Vắng mặt',
};

export default function MemberProgress() {
  const plans = useQuery({ queryKey: ['member-workout-plans'], queryFn: coachApi.myWorkoutPlans });
  const results = useQuery({ queryKey: ['member-session-results'], queryFn: coachApi.myResults });
  const bookings = useQuery({ queryKey: ['member-booking-history'], queryFn: () => bookingsApi.mine({ pageSize: 100 }) });

  return <main className="page">
    <div className="page-head"><div><h1 className="page-title">Tiến độ tập luyện</h1><p className="page-sub">Giáo án, điểm danh và nhận xét từ huấn luyện viên.</p></div><Link className="btn btn-ghost" to="/app/coaches">Xem hồ sơ huấn luyện viên</Link></div>
    <section className="card stack" aria-labelledby="plans-title">
      <h2 id="plans-title" className="card-title"><Dumbbell size={19} /> Giáo án của tôi</h2>
      {plans.isLoading ? <SkeletonRows rows={2} /> : plans.isError ? <ErrorBox error={plans.error} onRetry={() => plans.refetch()} />
        : !plans.data?.length ? <Empty title="Chưa có giáo án được giao" /> : plans.data.map((p) => <article key={p.planId} className="card" style={{ padding: 16 }}>
          <div className="row-between"><h3>{p.title}</h3><span className="badge badge-info">{p.status}</span></div>
          <p className="muted">{p.description || 'Huấn luyện viên chưa thêm mô tả.'}</p>
          <p className="small muted">{p.startDate || 'Chưa đặt ngày bắt đầu'} – {p.endDate || 'Chưa đặt ngày kết thúc'}</p>
          <div className="stack" style={{ ['--gap' as string]: '10px' }}>
            {groupExercisesByDay(p.exercises).map((g) => (
              <div key={g.key} className="stack" style={{ ['--gap' as string]: '4px' }}>
                <span className="eyebrow" style={{ margin: 0 }}>{g.label}</span>
                {g.note && <span className="small" style={{ color: 'var(--warn, #9a6b00)' }}>Ghi chú: {g.note}</span>}
                <div className="grid-auto">
                  {g.exercises.map((e, i) => (
                    <div className="card" key={`${p.planId}-${g.label}-${i}`} style={{ padding: 12 }}>
                      <strong>{e.exerciseName}</strong>
                      <div className="small muted">{exerciseMeta(e) || '—'}</div>
                      {e.notes && <p className="small">{e.notes}</p>}
                    </div>
                  ))}
                </div>
              </div>
            ))}
          </div>
        </article>)}
    </section>
    <div className="grid-auto" style={{ ['--min' as string]: '360px' }}>
      <section className="card stack" aria-labelledby="attendance-title"><h2 id="attendance-title" className="card-title"><CalendarCheck2 size={19} /> Lịch sử điểm danh</h2>
        {bookings.isLoading ? <SkeletonRows rows={3} /> : bookings.isError ? <ErrorBox error={bookings.error} onRetry={() => bookings.refetch()} />
          : !bookings.data?.items.length ? <Empty title="Chưa có lịch sử đặt lớp" /> : bookings.data.items.map((b) => <div key={b.bookingId} className="row-between" style={{ borderTop: '1px solid var(--line-soft)', paddingTop: 10 }}>
            <div><strong>{b.className}</strong><div className="small muted">{dmy(b.sessionStartTime)} · {hm(b.sessionStartTime)} · {b.roomName}</div></div>
            <span className={`badge badge-${b.status === 'ATTENDED' ? 'success' : b.status === 'NO_SHOW' ? 'danger' : b.status === 'BOOKED' ? 'info' : 'neutral'}`}>{attendanceLabel[b.status] ?? bookingStatus[b.status as BookingStatus]?.[0] ?? b.status}</span>
          </div>)}
      </section>
      <section className="card stack" aria-labelledby="results-title"><h2 id="results-title" className="card-title"><Activity size={19} /> Kết quả & nhận xét</h2>
        {results.isLoading ? <SkeletonRows rows={3} /> : results.isError ? <ErrorBox error={results.error} onRetry={() => results.refetch()} />
          : !results.data?.length ? <Empty title="Chưa có kết quả buổi tập" /> : results.data.map((r) => <article key={r.resultId} className="card" style={{ padding: 14 }}>
            <div className="row-between"><strong>{r.sessionStartTime ? dmy(r.sessionStartTime) : `Buổi #${r.sessionId}`}</strong>{r.performanceScore != null && <span className="badge badge-lime">Điểm {r.performanceScore}/5</span>}</div>
            <div className="small muted">Điểm danh: {attendanceLabel[r.attendanceStatus] ?? r.attendanceStatus}</div>
            {r.coachFeedback && <p><MessageSquareText size={15} /> {r.coachFeedback}</p>}{r.progressNote && <p className="small">{r.progressNote}</p>}
          </article>)}
      </section>
    </div>
  </main>;
}
