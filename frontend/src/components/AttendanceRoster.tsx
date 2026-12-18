import { useEffect, useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CheckCheck, Clock, MapPin, UserCheck, UserX, Users } from 'lucide-react';
import { bookingsApi } from '../api/endpoints';
import { errorMessage } from '../api/client';
import type { Booking, ClassSession } from '../api/types';
import { useAuth } from '../auth/authStore';
import {
  attendanceWindow, bookingStatus, dmy, dow, hm, initials,
} from '../lib/format';
import { Dialog, Empty, ErrorBox, SkeletonRows, Spinner, StatusBadge, useToast } from './ui';

type Action = 'checkin' | 'noshow' | 'cancel';

/** Giờ hiện tại, tự cập nhật mỗi 30s để nút điểm danh mở/khoá đúng lúc khi dialog đang mở. */
function useNow(active: boolean) {
  const [now, setNow] = useState(() => Date.now());
  useEffect(() => {
    if (!active) return;
    setNow(Date.now());
    const t = setInterval(() => setNow(Date.now()), 30_000);
    return () => clearInterval(t);
  }, [active]);
  return now;
}

/**
 * Danh sách học viên của 1 buổi.
 * Chỉ COACH phụ trách mới được điểm danh học viên (có mặt / vắng).
 * Lễ tân / quản lý chỉ xem danh sách + trạng thái và có thể hỗ trợ huỷ chỗ trước giờ học.
 */
export function AttendanceRoster({ session, onClose, canCancel = false }: {
  session?: ClassSession;
  onClose: () => void;
  canCancel?: boolean;
}) {
  const auth = useAuth();
  const isCoach = auth?.user.roleCode === 'COACH';
  const qc = useQueryClient();
  const toast = useToast();
  const now = useNow(!!session);
  const [confirmCancel, setConfirmCancel] = useState<number>();
  const key = ['session-roster', session?.sessionId];

  const q = useQuery({
    queryKey: key,
    queryFn: () => bookingsApi.bySession(session!.sessionId),
    enabled: !!session,
  });

  const start = session ? new Date(session.startTime).getTime() : 0;
  const cancelledSession = session?.status === 'CANCELLED';
  // Khung điểm danh khớp backend; trong khung được sửa qua lại có mặt ↔ vắng.
  const win = session ? attendanceWindow(session.startTime, session.endTime, now) : null;
  const closed = !!win?.closed;
  const canCheckIn = isCoach && !cancelledSession && !!win?.canCheckIn;
  const canNoShow = isCoach && !cancelledSession && !!win?.canNoShow;
  const canAttendance = canCheckIn || canNoShow;
  const beforeStart = now < start;

  const all = q.data?.items ?? [];
  const active = all.filter((b) => b.status !== 'CANCELLED');
  const cancelledCount = all.length - active.length;
  const attended = active.filter((b) => b.status === 'ATTENDED').length;
  const absent = active.filter((b) => b.status === 'NO_SHOW').length;
  const pending = active.filter((b) => b.status === 'BOOKED');

  const replace = (b: Booking) =>
    qc.setQueryData<typeof q.data>(key, (old) => old && { ...old, items: old.items.map((x) => (x.bookingId === b.bookingId ? b : x)) });

  const act = useMutation({
    mutationFn: ({ id, action }: { id: number; action: Action }) =>
      action === 'checkin' ? bookingsApi.checkIn(id)
        : action === 'noshow' ? bookingsApi.noShow(id)
        : bookingsApi.cancel(id, 'Lễ tân huỷ tại quầy.'),
    onSuccess: (b, { action }) => {
      replace(b);
      if (action === 'cancel') {
        setConfirmCancel(undefined);
        toast(`Đã huỷ chỗ của ${b.memberName}, lượt tập đã được hoàn.`);
        qc.invalidateQueries({ queryKey: ['sessions'] });
        qc.invalidateQueries({ queryKey: ['my-schedule'] });
      }
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const checkAll = useMutation({
    mutationFn: async () => {
      // Tuần tự để không dồn request; dừng ở lỗi đầu tiên.
      for (const b of pending) replace(await bookingsApi.checkIn(b.bookingId));
    },
    onSuccess: () => toast('Đã điểm danh có mặt cho tất cả học viên còn lại.'),
    onError: (e) => { toast(errorMessage(e), 'error'); q.refetch(); },
  });

  const busyId = act.isPending ? act.variables?.id : undefined;

  const windowNote = useMemo(() => {
    if (!session || !isCoach) return null;
    if (cancelledSession) return <div className="alert alert-danger">Buổi học đã bị huỷ, không thể điểm danh.</div>;
    if (closed) return <div className="alert alert-info">Đã khoá sổ điểm danh (24 giờ sau khi buổi học kết thúc).</div>;
    if (!canCheckIn) {
      return (
        <div className="alert alert-info">
          <Clock size={18} aria-hidden="true" style={{ flex: 'none', marginTop: 1 }} />
          <span>Điểm danh mở lúc <strong>{hm(win!.opensAt)}</strong> {dmy(session.startTime)} (30 phút trước giờ học).</span>
        </div>
      );
    }
    if (!canNoShow) return <p className="hint" style={{ margin: 0 }}>Chỉ đánh dấu vắng được sau khi buổi học bắt đầu ({hm(session.startTime)}).</p>;
    return null;
  }, [session, isCoach, cancelledSession, closed, canCheckIn, canNoShow, win]);

  const dialogTitle = session
    ? `${isCoach ? 'Điểm danh' : 'Danh sách học viên'} · ${session.className}`
    : (isCoach ? 'Điểm danh' : 'Danh sách học viên');

  return (
    <Dialog open={!!session} wide onClose={() => { setConfirmCancel(undefined); onClose(); }}
      title={dialogTitle}
      actions={<>
        {canCheckIn && pending.length > 0 && (
          <button type="button" className="btn btn-ghost" disabled={checkAll.isPending || act.isPending} onClick={() => checkAll.mutate()}>
            {checkAll.isPending ? <Spinner /> : <CheckCheck size={18} aria-hidden="true" />} Tất cả có mặt ({pending.length})
          </button>
        )}
        <button type="button" className="btn btn-primary" onClick={onClose}>Xong</button>
      </>}>
      {session && (
        <div className="stack" style={{ ['--gap' as string]: '16px' }}>
          <div className="small muted row" style={{ ['--gap' as string]: '4px 14px' }}>
            <span><Clock size={13} aria-hidden="true" style={{ verticalAlign: -2 }} /> {dow(session.startTime)} {dmy(session.startTime)} · {hm(session.startTime)} – {hm(session.endTime)}</span>
            <span><MapPin size={13} aria-hidden="true" style={{ verticalAlign: -2 }} /> {session.roomName}</span>
            <span><Users size={13} aria-hidden="true" style={{ verticalAlign: -2 }} /> HLV {session.coachName}</span>
          </div>

          {!q.isLoading && !q.isError && active.length > 0 && (
            <div className="row" style={{ ['--gap' as string]: '8px' }} aria-live="polite">
              <span className="badge badge-success">Có mặt {attended}</span>
              <span className="badge badge-danger">Vắng {absent}</span>
              <span className="badge badge-info">Chưa điểm danh {pending.length}</span>
              <span className="small muted">/ {active.length} học viên{cancelledCount > 0 && ` · ${cancelledCount} lượt đã huỷ`}</span>
            </div>
          )}

          {windowNote}

          {q.isLoading ? <SkeletonRows rows={3} />
            : q.isError ? <ErrorBox error={q.error} onRetry={() => q.refetch()} />
            : active.length === 0 ? <Empty title="Chưa có học viên nào đặt chỗ" icon={<Users size={32} aria-hidden="true" />} />
            : (
              <ul className="stack" style={{ ['--gap' as string]: 0, listStyle: 'none', margin: 0, padding: 0, maxHeight: '55vh', overflowY: 'auto' }}>
                {active.map((b) => {
                  const busy = busyId === b.bookingId || checkAll.isPending;
                  return (
                    <li key={b.bookingId} className="row" style={{ padding: '12px 2px', borderTop: '1px solid var(--line-soft)', ['--gap' as string]: '10px 12px' }}>
                      <span className="avatar avatar-soft" style={{ width: 34, height: 34, fontSize: 12 }}>{initials(b.memberName)}</span>
                      <div style={{ flex: '1 1 160px', minWidth: 0 }}>
                        <div className="strong">{b.memberName}</div>
                        <div className="small muted">
                          {b.memberPhone}
                          {b.status === 'ATTENDED' && b.checkedInAt && ` · vào lúc ${hm(b.checkedInAt)}`}
                        </div>
                      </div>
                      {/* Ngoài khung điểm danh chỉ hiện badge; trong khung thì 2 nút Có mặt / Vắng đã thể hiện trạng thái */}
                      {!canAttendance && <StatusBadge map={bookingStatus} value={b.status} />}
                      {canCancel && beforeStart && b.status === 'BOOKED' ? (
                        confirmCancel === b.bookingId ? (
                          <span className="row" style={{ ['--gap' as string]: '8px' }}>
                            <button type="button" className="btn btn-sm btn-danger" disabled={busy} onClick={() => act.mutate({ id: b.bookingId, action: 'cancel' })}>
                              {busy && <Spinner />} Xác nhận huỷ
                            </button>
                            <button type="button" className="btn btn-sm btn-ghost" onClick={() => setConfirmCancel(undefined)}>Không</button>
                          </span>
                        ) : (
                          <button type="button" className="btn btn-sm btn-ghost" onClick={() => setConfirmCancel(b.bookingId)}>Huỷ chỗ</button>
                        )
                      ) : null}
                      {canAttendance && (
                        <div className="segmented" role="group" aria-label={`Điểm danh ${b.memberName}`}>
                          <button type="button" aria-pressed={b.status === 'ATTENDED'} disabled={!canCheckIn || busy}
                            onClick={() => act.mutate({ id: b.bookingId, action: 'checkin' })}>
                            <UserCheck size={15} aria-hidden="true" style={{ verticalAlign: -3 }} /> Có mặt
                          </button>
                          <button type="button" aria-pressed={b.status === 'NO_SHOW'} disabled={!canNoShow || busy}
                            title={!canNoShow ? 'Chỉ đánh vắng sau khi buổi học bắt đầu' : undefined}
                            onClick={() => act.mutate({ id: b.bookingId, action: 'noshow' })}>
                            <UserX size={15} aria-hidden="true" style={{ verticalAlign: -3 }} /> Vắng
                          </button>
                        </div>
                      )}
                    </li>
                  );
                })}
              </ul>
            )}
        </div>
      )}
    </Dialog>
  );
}
