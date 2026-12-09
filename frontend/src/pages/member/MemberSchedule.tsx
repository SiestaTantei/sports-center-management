import { useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { CalendarCheck2, Clock, Dumbbell, MapPin, Sparkles, User } from 'lucide-react';
import { bookingsApi, coachApi, membershipApi } from '../../api/endpoints';
import { ApiError } from '../../api/client';
import type { Booking, ClassSession } from '../../api/types';
import { SessionBoard } from '../../components/SessionBoard';
import { CancelBookingDialog, MemberBookDialog, isBookable } from '../../components/BookingDialogs';
import { WorkoutDayList } from '../../components/WorkoutSchedule';
import { Badge, ErrorBox, SkeletonRows, StatusBadge } from '../../components/ui';
import { addDays, bookingStatus, dmy, dow, hm, toDateOnly } from '../../lib/format';

export default function MemberSchedule() {
  const sub = useQuery({ queryKey: ['my-subscription'], queryFn: membershipApi.mySubscription });
  const mine = useQuery({ queryKey: ['my-bookings'], queryFn: () => bookingsApi.mine() });
  const [booking, setBooking] = useState<ClassSession>();
  const [cancelling, setCancelling] = useState<Booking>();

  const scheduleFrom = toDateOnly(new Date());
  const scheduleTo = toDateOnly(addDays(new Date(), 30));
  const planSchedule = useQuery({
    queryKey: ['my-workout-schedule', scheduleFrom, scheduleTo],
    queryFn: () => coachApi.myWorkoutSchedule(scheduleFrom, scheduleTo),
  });

  const noSub = sub.error instanceof ApiError && (sub.error.code === 'NO_ACTIVE_SUBSCRIPTION' || sub.error.status === 404);
  const now = Date.now();

  // sessionId → lượt đặt còn hiệu lực (bỏ qua lượt đã huỷ để còn đặt lại được)
  const bySession = useMemo(() => {
    const m = new Map<number, Booking>();
    (mine.data?.items ?? []).forEach((b) => { if (b.status !== 'CANCELLED' && !m.has(b.sessionId)) m.set(b.sessionId, b); });
    return m;
  }, [mine.data]);

  // Lịch đã đặt + trạng thái điểm danh (giữ cả buổi đã qua để hội viên biết mình đã được điểm danh chưa).
  const myBookings = useMemo(() => {
    const items = (mine.data?.items ?? []).filter((b) => b.status !== 'CANCELLED');
    const future = items
      .filter((b) => new Date(b.sessionStartTime).getTime() > now)
      .sort((a, b) => a.sessionStartTime.localeCompare(b.sessionStartTime));
    const past = items
      .filter((b) => new Date(b.sessionStartTime).getTime() <= now)
      .sort((a, b) => b.sessionStartTime.localeCompare(a.sessionStartTime));
    return [...future, ...past];
  }, [mine.data, now]);

  const renderAction = (s: ClassSession) => {
    const b = bySession.get(s.sessionId);
    const started = new Date(s.startTime).getTime() <= now;
    if (b) {
      if (b.status === 'BOOKED' && !started) {
        return <>
          <Badge tone="info"><CalendarCheck2 size={13} aria-hidden="true" /> Đã đặt</Badge>
          <button type="button" className="btn btn-sm btn-ghost" onClick={() => setCancelling(b)}>Huỷ</button>
        </>;
      }
      return <StatusBadge map={bookingStatus} value={b.status} />;
    }
    if (s.status !== 'SCHEDULED' || started) return null;
    if (!isBookable(s, now)) return <button type="button" className="btn btn-sm btn-ghost" disabled>Hết chỗ</button>;
    return (
      <button type="button" className="btn btn-sm btn-primary" disabled={noSub || mine.isLoading}
        title={noSub ? 'Cần có gói tập đang hoạt động' : undefined} onClick={() => setBooking(s)}>
        Đặt chỗ
      </button>
    );
  };

  return (
    <main className="page">
      <div className="page-head">
        <div>
          <h1 className="page-title">Lịch lớp</h1>
          <p className="page-sub">Chọn buổi học và đặt chỗ ngay. Số chỗ còn trống cập nhật theo thời gian thực.</p>
        </div>
      </div>

      {mine.isLoading ? <SkeletonRows rows={2} />
        : mine.isError ? <ErrorBox error={mine.error} onRetry={() => mine.refetch()} />
        : myBookings.length > 0 && (
          <section className="card stack" aria-labelledby="da-dat" style={{ ['--gap' as string]: '10px', padding: '18px 20px' }}>
            <h2 id="da-dat" className="card-title">Lịch đã đặt &amp; điểm danh <span className="muted small">({myBookings.length})</span></h2>
            {myBookings.map((b) => {
              const started = new Date(b.sessionStartTime).getTime() <= now;
              return (
                <div key={b.bookingId} className="row" style={{ ['--gap' as string]: '12px 14px', paddingTop: 10, borderTop: '1px solid var(--line-soft)' }}>
                  <div style={{ width: 56, flex: 'none', borderRadius: 12, background: 'var(--primary-soft)', padding: '6px 0', textAlign: 'center' }}>
                    <div className="small strong" style={{ color: 'var(--primary)' }}>{dow(b.sessionStartTime)}</div>
                    <div style={{ fontSize: 20, fontWeight: 800, lineHeight: 1.1 }}>{new Date(b.sessionStartTime).getDate()}</div>
                  </div>
                  <div style={{ flex: '1 1 220px', minWidth: 0 }}>
                    <div className="strong">{b.className}</div>
                    <div className="small muted row" style={{ ['--gap' as string]: '2px 12px' }}>
                      <span><Clock size={12} aria-hidden="true" style={{ verticalAlign: -1 }} /> {dmy(b.sessionStartTime)} · {hm(b.sessionStartTime)} – {hm(b.sessionEndTime)}</span>
                      <span><MapPin size={12} aria-hidden="true" style={{ verticalAlign: -1 }} /> {b.roomName}</span>
                      <span><User size={12} aria-hidden="true" style={{ verticalAlign: -1 }} /> {b.coachName}</span>
                    </div>
                  </div>
                  <div className="row" style={{ ['--gap' as string]: '8px', flexWrap: 'nowrap' }}>
                    <StatusBadge map={bookingStatus} value={b.status} />
                    {b.status === 'BOOKED' && !started && (
                      <button type="button" className="btn btn-sm btn-ghost" onClick={() => setCancelling(b)}>Huỷ chỗ</button>
                    )}
                  </div>
                </div>
              );
            })}
          </section>
        )}

      <section className="card stack" aria-labelledby="plan-schedule" style={{ ['--gap' as string]: '10px', padding: '18px 20px', marginBottom: 14 }}>
        <div className="row-between">
          <h2 id="plan-schedule" className="card-title"><Dumbbell size={19} /> Lịch tập theo giáo án</h2>
          <Link to="/app/progress" className="btn btn-sm btn-ghost">Xem giáo án</Link>
        </div>
        <p className="small muted" style={{ margin: 0 }}>Bài tập HLV giao, trải theo từng ngày (có giờ và ghi chú) trong 30 ngày tới.</p>
        {planSchedule.isLoading ? <SkeletonRows rows={2} />
          : planSchedule.isError ? <ErrorBox error={planSchedule.error} onRetry={() => planSchedule.refetch()} />
          : <WorkoutDayList days={planSchedule.data} emptyText="Chưa có bài tập nào trong 30 ngày tới." />}
      </section>

      <SessionBoard
        renderAction={renderAction}
        notice={noSub ? (
          <div className="alert alert-warn">
            <span style={{ flex: 1 }}>Bạn cần một gói tập đang hoạt động để đặt chỗ.</span>
            <Link to="/app/plans" className="btn btn-sm btn-ghost"><Sparkles size={16} aria-hidden="true" /> Chọn gói tập</Link>
          </div>
        ) : sub.data ? (
          <div className="alert alert-info">
            Gói giới hạn buổi: mỗi buổi đặt trừ 1 lượt, huỷ trước giờ học được hoàn lượt.
            Nếu có nhiều gói, hệ thống dùng gói còn hiệu lực vào ngày học và hết hạn sớm nhất.
          </div>
        ) : null}
      />

      <MemberBookDialog session={booking} onClose={() => setBooking(undefined)} />
      <CancelBookingDialog booking={cancelling} onClose={() => setCancelling(undefined)} />
    </main>
  );
}
