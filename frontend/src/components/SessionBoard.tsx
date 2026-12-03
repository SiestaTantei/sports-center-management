import { useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CalendarX2, Check, ChevronLeft, ChevronRight, Clock, MapPin, User, UserPlus, Users, X } from 'lucide-react';
import { bookingsApi, catalogApi, membershipApi } from '../api/endpoints';
import { errorMessage } from '../api/client';
import type { ClassSession, UserResponse } from '../api/types';
import {
  addDays, bookingStatus, dmy, dowLong, hm, initials, sessionStatus, startOfDay, startOfWeek, subscriptionStatus, toDateOnly,
} from '../lib/format';
import { MemberAutocomplete } from './MemberAutocomplete';
import { Dialog, Empty, ErrorBox, SkeletonRows, Spinner, StatusBadge, useToast } from './ui';

/** Lịch lớp theo tuần, nhóm theo ngày, lọc bộ môn — hỗ trợ đặt lớp hộ & điểm danh cho Lễ tân (deskMode) và tự đặt chỗ cho Hội viên. */
export function SessionBoard({
  showBookingHint = false,
  deskMode = false,
}: {
  showBookingHint?: boolean;
  deskMode?: boolean;
}) {
  const qc = useQueryClient();
  const toast = useToast();

  const [weekStart, setWeekStart] = useState(() => startOfWeek(new Date()));
  const [sportId, setSportId] = useState<number | undefined>();
  const [bookingSession, setBookingSession] = useState<ClassSession>();
  const [rosterSession, setRosterSession] = useState<ClassSession>();
  const weekEnd = addDays(weekStart, 6);

  const sports = useQuery({ queryKey: ['sports'], queryFn: catalogApi.sports, staleTime: 10 * 60_000 });
  const q = useQuery({
    queryKey: ['sessions', toDateOnly(weekStart), sportId],
    queryFn: () => catalogApi.sessions({
      fromDate: weekStart.toISOString(),
      toDate: addDays(weekStart, 7).toISOString(),
      sportId,
    }),
  });

  const myBookings = useQuery({
    queryKey: ['bookings', 'mine', toDateOnly(weekStart)],
    queryFn: () => bookingsApi.list({
      fromDate: weekStart.toISOString(),
      toDate: addDays(weekStart, 7).toISOString(),
      pageSize: 100,
    }),
    enabled: showBookingHint && !deskMode,
  });

  const selfBook = useMutation({
    mutationFn: (sessionId: number) => bookingsApi.create({ sessionId }),
    onSuccess: (b) => {
      toast(`Đã đặt chỗ lớp ${b.className}`);
      qc.invalidateQueries({ queryKey: ['sessions'] });
      qc.invalidateQueries({ queryKey: ['bookings'] });
      qc.invalidateQueries({ queryKey: ['my-sub'] });
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const selfCancel = useMutation({
    mutationFn: (bookingId: number) => bookingsApi.cancel(bookingId, 'Hội viên tự huỷ trên lịch lớp'),
    onSuccess: () => {
      toast('Đã huỷ đặt chỗ và hoàn lại lượt tập (nếu có).');
      qc.invalidateQueries({ queryKey: ['sessions'] });
      qc.invalidateQueries({ queryKey: ['bookings'] });
      qc.invalidateQueries({ queryKey: ['my-sub'] });
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const groups = useMemo(() => {
    const items = [...(q.data?.items ?? [])].sort((a, b) => a.startTime.localeCompare(b.startTime));
    const map = new Map<string, ClassSession[]>();
    items.forEach((s) => {
      const k = toDateOnly(new Date(s.startTime));
      map.set(k, [...(map.get(k) ?? []), s]);
    });
    return [...map.entries()];
  }, [q.data]);

  const myBookedMap = useMemo(() => {
    const m = new Map<number, number>();
    (myBookings.data?.items ?? []).forEach((b) => {
      if (b.status === 'BOOKED') m.set(b.sessionId, b.bookingId);
    });
    return m;
  }, [myBookings.data]);

  const today = toDateOnly(new Date());
  const isThisWeek = toDateOnly(weekStart) === toDateOnly(startOfWeek(new Date()));

  return (
    <div className="stack">
      <div className="row-between">
        <div className="row" style={{ ['--gap' as string]: '8px' }}>
          <button type="button" className="icon-btn" aria-label="Tuần trước" onClick={() => setWeekStart((w) => addDays(w, -7))}><ChevronLeft size={18} /></button>
          <button type="button" className="btn btn-sm btn-ghost" disabled={isThisWeek} onClick={() => setWeekStart(startOfWeek(new Date()))}>Tuần này</button>
          <button type="button" className="icon-btn" aria-label="Tuần sau" onClick={() => setWeekStart((w) => addDays(w, 7))}><ChevronRight size={18} /></button>
          <span className="strong" aria-live="polite">{dmy(weekStart)} – {dmy(weekEnd)}</span>
        </div>
        <div className="row" role="group" aria-label="Lọc bộ môn" style={{ ['--gap' as string]: '8px' }}>
          <button type="button" className="chip" aria-pressed={!sportId} onClick={() => setSportId(undefined)}>Tất cả</button>
          {sports.data?.filter((s) => s.isActive).map((s) => (
            <button key={s.sportId} type="button" className="chip" aria-pressed={sportId === s.sportId} onClick={() => setSportId(s.sportId)}>
              {s.name.split(/[&·]/)[0].trim()}
            </button>
          ))}
        </div>
      </div>

      {q.isLoading ? <SkeletonRows rows={5} />
        : q.isError ? <ErrorBox error={q.error} onRetry={() => q.refetch()} />
        : groups.length === 0 ? (
          <div className="card">
            <Empty title="Không có buổi học nào trong tuần này" icon={<CalendarX2 size={36} aria-hidden="true" />}>
              <span>Thử xem tuần sau hoặc chọn bộ môn khác.</span>
            </Empty>
          </div>
        ) : groups.map(([day, list]) => {
          const d = startOfDay(new Date(list[0].startTime));
          return (
            <section key={day} className="card" style={{ padding: '18px 20px' }} aria-label={`${dowLong(d)} ${dmy(d)}`}>
              <h2 className="row" style={{ fontSize: 16, fontWeight: 800, ['--gap' as string]: '8px', marginBottom: 4 }}>
                {dowLong(d)}, {dmy(d)} {day === today && <span className="badge badge-lime">Hôm nay</span>}
              </h2>
              {list.map((s) => (
                <SessionRow
                  key={s.sessionId}
                  s={s}
                  deskMode={deskMode}
                  memberMode={showBookingHint && !deskMode}
                  myBookingId={myBookedMap.get(s.sessionId)}
                  busy={selfBook.isPending || selfCancel.isPending}
                  onDeskBook={() => setBookingSession(s)}
                  onOpenRoster={() => setRosterSession(s)}
                  onMemberBook={() => selfBook.mutate(s.sessionId)}
                  onMemberCancel={(id) => selfCancel.mutate(id)}
                />
              ))}
            </section>
          );
        })}

      {bookingSession && (
        <DeskBookSessionDialog
          session={bookingSession}
          onClose={() => setBookingSession(undefined)}
          onBooked={() => {
            setBookingSession(undefined);
            qc.invalidateQueries({ queryKey: ['sessions'] });
            qc.invalidateQueries({ queryKey: ['bookings'] });
          }}
        />
      )}

      {rosterSession && (
        <SessionRosterDialog
          session={rosterSession}
          onClose={() => setRosterSession(undefined)}
          onChanged={() => {
            qc.invalidateQueries({ queryKey: ['sessions'] });
            qc.invalidateQueries({ queryKey: ['bookings'] });
          }}
        />
      )}
    </div>
  );
}

function SessionRow({
  s,
  deskMode,
  memberMode,
  myBookingId,
  busy,
  onDeskBook,
  onOpenRoster,
  onMemberBook,
  onMemberCancel,
}: {
  s: ClassSession;
  deskMode: boolean;
  memberMode: boolean;
  myBookingId?: number;
  busy: boolean;
  onDeskBook: () => void;
  onOpenRoster: () => void;
  onMemberBook: () => void;
  onMemberCancel: (bookingId: number) => void;
}) {
  const cancelled = s.status === 'CANCELLED';
  const ended = new Date(s.endTime).getTime() <= Date.now() || s.status === 'COMPLETED';
  const canBook = !cancelled && !ended && s.availableSlots > 0;
  const pct = s.maxCapacity ? Math.round((s.enrolledCount / s.maxCapacity) * 100) : 0;
  const almostFull = !cancelled && pct >= 80;

  return (
    <div className="row" style={{ padding: '14px 0', borderTop: '1px solid var(--line-soft)', ['--gap' as string]: '10px 20px', opacity: cancelled ? 0.7 : 1 }}>
      <div style={{ width: 120, flex: 'none' }} className="strong mono">
        <Clock size={14} aria-hidden="true" style={{ verticalAlign: -2, marginRight: 4 }} />{hm(s.startTime)} – {hm(s.endTime)}
      </div>
      <div style={{ flex: '1 1 220px', minWidth: 0 }}>
        <div className="strong" style={{ fontSize: 16, textDecoration: cancelled ? 'line-through' : undefined }}>{s.className}</div>
        <div className="small muted row" style={{ ['--gap' as string]: '4px 12px' }}>
          <span><User size={13} aria-hidden="true" style={{ verticalAlign: -2 }} /> {s.coachName}</span>
          <span><MapPin size={13} aria-hidden="true" style={{ verticalAlign: -2 }} /> {s.roomName}</span>
        </div>
        {s.notes && <div className="small muted" style={{ marginTop: 2 }}>{s.notes}</div>}
      </div>
      <div style={{ width: 165, flex: 'none' }} className="stack" aria-label={`Đã đặt ${s.enrolledCount} trên ${s.maxCapacity} chỗ`}>
        {cancelled ? <StatusBadge map={sessionStatus} value={s.status} /> : (
          <>
            <span className="small" style={{ color: almostFull ? 'var(--warn)' : 'var(--muted)', fontWeight: almostFull ? 700 : 400 }}>
              {s.availableSlots > 0 ? `Còn ${s.availableSlots} chỗ` : 'Hết chỗ'} · {s.enrolledCount}/{s.maxCapacity}
            </span>
            <div className="bar" style={{ ['--gap' as string]: 0 }}><span style={{ width: `${pct}%`, background: almostFull ? 'var(--warn)' : undefined }} /></div>
          </>
        )}
      </div>

      {deskMode && !cancelled && (
        <div className="row" style={{ ['--gap' as string]: '8px', flex: 'none' }}>
          <button type="button" className="btn btn-sm btn-ghost" onClick={onOpenRoster}>
            <Users size={15} /> Học viên ({s.enrolledCount})
          </button>
          <button type="button" className="btn btn-sm btn-primary" disabled={!canBook} onClick={onDeskBook}>
            <UserPlus size={15} /> Đặt hộ
          </button>
        </div>
      )}

      {memberMode && !cancelled && !ended && (
        <div style={{ flex: 'none' }}>
          {myBookingId ? (
            <button type="button" className="btn btn-sm btn-outline" disabled={busy} onClick={() => onMemberCancel(myBookingId)}>
              Huỷ đặt chỗ
            </button>
          ) : (
            <button type="button" className="btn btn-sm btn-primary" disabled={!canBook || busy} onClick={onMemberBook}>
              {s.availableSlots > 0 ? 'Đặt chỗ' : 'Hết chỗ'}
            </button>
          )}
        </div>
      )}
    </div>
  );
}

function DeskBookSessionDialog({
  session,
  onClose,
  onBooked,
}: {
  session: ClassSession;
  onClose: () => void;
  onBooked: () => void;
}) {
  const toast = useToast();
  const [member, setMember] = useState<UserResponse>();

  const subs = useQuery({
    queryKey: ['member-subs', member?.userId],
    queryFn: () => membershipApi.subscriptions({ memberId: member!.userId, pageSize: 5 }),
    enabled: !!member,
  });

  const activeSub = subs.data?.items.find((s) => s.status === 'ACTIVE');

  const book = useMutation({
    mutationFn: () => bookingsApi.create({ sessionId: session.sessionId, memberId: member!.userId }),
    onSuccess: (b) => {
      toast(`Đã đặt lớp ${b.className} cho ${b.memberName}`);
      onBooked();
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  return (
    <Dialog
      open
      onClose={onClose}
      title={`Đặt lớp hộ · ${session.className}`}
      actions={
        <>
          <button type="button" className="btn btn-ghost" onClick={onClose}>Đóng</button>
          <button
            type="button"
            className="btn btn-primary"
            disabled={!member || book.isPending}
            onClick={() => book.mutate()}
          >
            {book.isPending && <Spinner />} Xác nhận đặt lớp
          </button>
        </>
      }
    >
      <div className="stack" style={{ ['--gap' as string]: '14px' }}>
        <div className="small muted">
          {dmy(session.startTime)} · {hm(session.startTime)} – {hm(session.endTime)} · {session.roomName} · HLV {session.coachName} · Còn{' '}
          <strong>{session.availableSlots}/{session.maxCapacity}</strong> chỗ trống.
        </div>

        <div className="field">
          <span className="label">Chọn hội viên cần đặt lớp</span>
          {!member ? (
            <MemberAutocomplete autoFocus onPick={setMember} />
          ) : (
            <div className="row" style={{ padding: '10px 12px', borderRadius: 10, background: 'var(--surface-2)', ['--gap' as string]: '10px' }}>
              <span className="avatar avatar-soft" style={{ width: 32, height: 32, fontSize: 12 }}>{initials(member.fullName)}</span>
              <div style={{ flex: 1 }}>
                <div className="strong">{member.fullName} {member.memberProfile?.memberCode ? `(#${member.memberProfile.memberCode})` : ''}</div>
                <div className="small muted">{member.phone}</div>
              </div>
              <button type="button" className="icon-btn" onClick={() => setMember(undefined)}><X size={16} /></button>
            </div>
          )}
        </div>

        {member && (
          subs.isLoading ? <SkeletonRows rows={1} /> : activeSub ? (
            <div className="alert alert-info">
              <div>
                <div className="row" style={{ ['--gap' as string]: '8px' }}>
                  <strong>{activeSub.planName}</strong>
                  <StatusBadge map={subscriptionStatus} value={activeSub.status} />
                </div>
                <div className="small">
                  Hiệu lực: {dmy(activeSub.startDate)} – {dmy(activeSub.endDate)} · Buổi còn lại:{' '}
                  <strong>{activeSub.remainingClasses == null ? 'Không giới hạn' : activeSub.remainingClasses}</strong>
                </div>
              </div>
            </div>
          ) : (
            <div className="alert alert-danger">
              Hội viên hiện chưa có gói tập ACTIVE hợp lệ (hoặc gói đang bảo lưu / hết hạn).
            </div>
          )
        )}
      </div>
    </Dialog>
  );
}

function SessionRosterDialog({
  session,
  onClose,
  onChanged,
}: {
  session: ClassSession;
  onClose: () => void;
  onChanged: () => void;
}) {
  const toast = useToast();
  const roster = useQuery({
    queryKey: ['bookings', 'session', session.sessionId],
    queryFn: () => bookingsApi.list({ sessionId: session.sessionId, pageSize: 100 }),
  });

  const cancel = useMutation({
    mutationFn: (bookingId: number) => bookingsApi.cancel(bookingId, 'Lễ tân huỷ đặt lớp tại quầy'),
    onSuccess: () => {
      toast('Đã huỷ đặt lớp, cập nhật lại số chỗ trống và hoàn buổi cho hội viên.');
      roster.refetch();
      onChanged();
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const checkin = useMutation({
    mutationFn: (bookingId: number) => bookingsApi.checkin(bookingId),
    onSuccess: () => {
      toast('Đã điểm danh học viên vào lớp.');
      roster.refetch();
      onChanged();
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  return (
    <Dialog
      open
      onClose={onClose}
      title={`Danh sách lớp · ${session.className} (${hm(session.startTime)} ${dmy(session.startTime)})`}
      actions={<button type="button" className="btn btn-ghost" onClick={onClose}>Đóng</button>}
    >
      {roster.isLoading ? <SkeletonRows rows={3} />
        : roster.isError ? <ErrorBox error={roster.error} onRetry={() => roster.refetch()} />
        : !roster.data?.items.length ? <Empty title="Chưa có học viên nào đăng ký buổi học này" />
        : (
          <div className="stack" style={{ ['--gap' as string]: '8px', maxHeight: 420, overflowY: 'auto' }}>
            {roster.data.items.map((b) => (
              <div
                key={b.bookingId}
                className="row-between"
                style={{ padding: '10px 12px', borderRadius: 10, border: '1px solid var(--line)' }}
              >
                <div>
                  <div className="row" style={{ ['--gap' as string]: '8px' }}>
                    <span className="strong">{b.memberName}</span>
                    {b.memberCode && <span className="mono small muted">#{b.memberCode}</span>}
                    <StatusBadge map={bookingStatus} value={b.status} />
                  </div>
                  <div className="small muted">{b.memberPhone}</div>
                </div>
                {b.status === 'BOOKED' && (
                  <div className="row" style={{ ['--gap' as string]: '6px' }}>
                    <button
                      type="button"
                      className="btn btn-sm btn-primary"
                      disabled={checkin.isPending}
                      onClick={() => checkin.mutate(b.bookingId)}
                    >
                      <Check size={14} /> Điểm danh
                    </button>
                    <button
                      type="button"
                      className="btn btn-sm btn-ghost"
                      disabled={cancel.isPending}
                      onClick={() => cancel.mutate(b.bookingId)}
                    >
                      Huỷ lớp
                    </button>
                  </div>
                )}
              </div>
            ))}
          </div>
        )}
    </Dialog>
  );
}
