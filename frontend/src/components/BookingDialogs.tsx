import { useEffect, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CalendarCheck2, Clock, MapPin, Package, User, X } from 'lucide-react';
import { bookingsApi } from '../api/endpoints';
import type { Booking, ClassSession, UserResponse } from '../api/types';
import { dmy, dow, hm, initials } from '../lib/format';
import { MemberSearch } from './MemberSearch';
import { Dialog, ErrorBox, Spinner, useToast } from './ui';

/** Booking có thể đặt được không (phía client — backend vẫn kiểm tra lại). */
export const isBookable = (s: ClassSession, now = Date.now()) =>
  s.status === 'SCHEDULED' && new Date(s.startTime).getTime() > now && s.availableSlots > 0;

/** Mọi thứ phụ thuộc vào sĩ số / lượt tập cần tải lại sau khi đặt hoặc huỷ. */
function invalidateBookingData(qc: ReturnType<typeof useQueryClient>) {
  ['sessions', 'upcoming-sessions', 'my-schedule', 'my-bookings', 'my-subscription', 'my-package-summary', 'booking-sub-preview', 'session-roster', 'member-subs', 'member-bookings']
    .forEach((k) => qc.invalidateQueries({ queryKey: [k] }));
}

function SessionSummary({ s }: { s: { className: string; startTime: string; endTime: string; roomName: string; coachName: string } }) {
  return (
    <div className="stack" style={{ ['--gap' as string]: '4px', padding: '12px 16px', borderRadius: 12, background: 'var(--surface-2)' }}>
      <span className="strong" style={{ fontSize: 16 }}>{s.className}</span>
      <span className="small muted row" style={{ ['--gap' as string]: '4px 12px' }}>
        <span><Clock size={13} aria-hidden="true" style={{ verticalAlign: -2 }} /> {dow(s.startTime)} {dmy(s.startTime)} · {hm(s.startTime)} – {hm(s.endTime)}</span>
        <span><MapPin size={13} aria-hidden="true" style={{ verticalAlign: -2 }} /> {s.roomName}</span>
        <span><User size={13} aria-hidden="true" style={{ verticalAlign: -2 }} /> {s.coachName}</span>
      </span>
    </div>
  );
}

/** Cho biết buổi này sẽ trừ vào gói nào (gói đang dùng / gói kế tiếp / kích hoạt sớm gói kế tiếp). */
function DeductFrom({ sessionId, memberId }: { sessionId: number; memberId?: number }) {
  const q = useQuery({
    queryKey: ['booking-sub-preview', sessionId, memberId ?? 'me'],
    queryFn: () => bookingsApi.subscriptionPreview(sessionId, memberId),
    retry: false,
  });
  if (q.isLoading) return <p className="small muted" style={{ margin: 0 }}>Đang kiểm tra gói tập…</p>;
  if (q.isError) return <ErrorBox error={q.error} />;
  const p = q.data!;
  const left = p.remainingClasses;
  return (
    <div className={`alert ${p.activatesEarly ? 'alert-info' : 'alert-neutral'}`} style={{ margin: 0 }}>
      <Package size={16} aria-hidden="true" style={{ flexShrink: 0, marginTop: 2 }} />
      <span className="small">
        {left == null
          ? <>Dùng gói <strong>{p.planName}</strong> (không giới hạn buổi).</>
          : <>Trừ <strong>1 buổi</strong> của gói <strong>{p.planName}</strong>: còn {left} → <strong>{left - 1}</strong> buổi.</>}
        {p.activatesEarly
          ? <> Gói hiện tại đã hết buổi nên gói này sẽ được <strong>kích hoạt từ hôm nay</strong> ({dmy(p.startDate)} – {dmy(p.endDate)}).</>
          : !p.isCurrentPackage && <> Đây là gói kế tiếp (hiệu lực {dmy(p.startDate)} – {dmy(p.endDate)}).</>}
        {' '}Huỷ trước giờ học sẽ được hoàn lượt.
      </span>
    </div>
  );
}

/* ── Hội viên tự đặt ───────────────────────────────────────────────────── */
export function MemberBookDialog({ session, onClose }: { session?: ClassSession; onClose: () => void }) {
  const qc = useQueryClient();
  const toast = useToast();
  const book = useMutation({
    mutationFn: () => bookingsApi.create(session!.sessionId),
    onSuccess: (b) => {
      invalidateBookingData(qc);
      toast(`Đã đặt chỗ ${b.className} lúc ${hm(b.sessionStartTime)} ${dmy(b.sessionStartTime)}.`);
      onClose();
    },
  });
  const close = () => { book.reset(); onClose(); };

  return (
    <Dialog open={!!session} onClose={close} title="Xác nhận đặt chỗ"
      actions={<>
        <button type="button" className="btn btn-ghost" onClick={close}>Để sau</button>
        <button type="button" className="btn btn-primary" autoFocus disabled={book.isPending} onClick={() => book.mutate()}>
          {book.isPending ? <Spinner /> : <CalendarCheck2 size={18} aria-hidden="true" />} Đặt chỗ
        </button>
      </>}>
      {session && (
        <div className="stack" style={{ ['--gap' as string]: '12px' }}>
          <SessionSummary s={session} />
          <DeductFrom sessionId={session.sessionId} />
          {book.isError && <ErrorBox error={book.error} />}
        </div>
      )}
    </Dialog>
  );
}

/* ── Huỷ chỗ (hội viên) ────────────────────────────────────────────────── */
export function CancelBookingDialog({ booking, onClose }: { booking?: Booking; onClose: () => void }) {
  const qc = useQueryClient();
  const toast = useToast();
  const [reason, setReason] = useState('');
  const cancel = useMutation({
    mutationFn: () => bookingsApi.cancel(booking!.bookingId, reason.trim()),
    onSuccess: () => {
      invalidateBookingData(qc);
      toast('Đã huỷ đặt chỗ, lượt tập đã được hoàn lại.');
      close();
    },
  });
  function close() { setReason(''); cancel.reset(); onClose(); }

  return (
    <Dialog open={!!booking} onClose={close} title="Huỷ đặt chỗ?"
      actions={<>
        <button type="button" className="btn btn-ghost" onClick={close} autoFocus>Giữ chỗ</button>
        <button type="button" className="btn btn-danger" disabled={cancel.isPending} onClick={() => cancel.mutate()}>
          {cancel.isPending ? <Spinner /> : <X size={16} aria-hidden="true" />} Huỷ đặt chỗ
        </button>
      </>}>
      {booking && (
        <div className="stack" style={{ ['--gap' as string]: '12px' }}>
          <SessionSummary s={{ ...booking, startTime: booking.sessionStartTime, endTime: booking.sessionEndTime }} />
          <div className="field">
            <label className="label" htmlFor="cancel-booking-reason">Lý do <span className="muted small">(không bắt buộc)</span></label>
            <input id="cancel-booking-reason" className="input" maxLength={255} value={reason}
              onChange={(e) => setReason(e.target.value)} placeholder="VD: Bận việc đột xuất" />
          </div>
          <p className="hint" style={{ margin: 0 }}>Chỗ của bạn sẽ nhường cho hội viên khác và lượt tập được hoàn vào gói.</p>
          {cancel.isError && <ErrorBox error={cancel.error} />}
        </div>
      )}
    </Dialog>
  );
}

/* ── Lễ tân / quản lý đặt hộ ───────────────────────────────────────────── */
export function DeskBookDialog({ session, initialMember, onClose }: { session?: ClassSession; initialMember?: UserResponse; onClose: () => void }) {
  const qc = useQueryClient();
  const toast = useToast();
  const [member, setMember] = useState<UserResponse | undefined>(initialMember);
  useEffect(() => {
    if (session) setMember(initialMember);
  }, [session, initialMember]);
  const book = useMutation({
    mutationFn: () => bookingsApi.create(session!.sessionId, member!.userId),
    onSuccess: (b) => {
      invalidateBookingData(qc);
      toast(`Đã đặt chỗ cho ${b.memberName} · ${b.className} ${hm(b.sessionStartTime)}.`);
      close();
    },
  });
  function close() { setMember(undefined); book.reset(); onClose(); }

  return (
    <Dialog open={!!session} wide onClose={close} title="Đặt chỗ hộ hội viên"
      actions={<>
        <button type="button" className="btn btn-ghost" onClick={close}>Đóng</button>
        <button type="button" className="btn btn-primary" disabled={!member || book.isPending} onClick={() => book.mutate()}>
          {book.isPending ? <Spinner /> : <CalendarCheck2 size={18} aria-hidden="true" />} Xác nhận đặt chỗ
        </button>
      </>}>
      {session && (
        <div className="stack" style={{ ['--gap' as string]: '16px' }}>
          <SessionSummary s={session} />
          <p className="small muted" style={{ margin: 0 }}>Còn <strong>{session.availableSlots}</strong> / {session.maxCapacity} chỗ trống.</p>
          <div className="field">
            <span className="label" id="lbl-book-member">Hội viên</span>
            {member ? (
              <div className="row" style={{ padding: '12px 16px', borderRadius: 12, border: '2px solid var(--primary)', background: 'var(--primary-soft)', ['--gap' as string]: '12px', flexWrap: 'nowrap' }}>
                <span className="avatar avatar-soft">{initials(member.fullName)}</span>
                <div style={{ flex: 1, minWidth: 0 }}>
                  <div className="strong">{member.fullName}</div>
                  <div className="small muted">{member.phone}{member.email ? ` · ${member.email}` : ''}</div>
                </div>
                <button type="button" className="icon-btn" aria-label="Chọn hội viên khác" onClick={() => { setMember(undefined); book.reset(); }}><X size={18} /></button>
              </div>
            ) : (
              <MemberSearch labelledBy="lbl-book-member" onPick={(u) => { setMember(u); book.reset(); }} />
            )}
          </div>
          {member && <DeductFrom sessionId={session.sessionId} memberId={member.userId} />}
          {book.isError && <ErrorBox error={book.error} />}
        </div>
      )}
    </Dialog>
  );
}
