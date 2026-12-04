import { useEffect, useMemo, useState } from 'react';
import { useMutation } from '@tanstack/react-query';
import { Clock } from 'lucide-react';
import { catalogApi } from '../../../api/endpoints';
import { errorMessage } from '../../../api/client';
import type { ClassSession } from '../../../api/types';
import { dmy, dow, hm, toDateOnly } from '../../../lib/format';
import { addMinutes, atTime, busyIn } from '../../../lib/scheduling';
import { Dialog, Spinner, useToast } from '../../../components/ui';
import { useCatalogRefs, useDaySessions, useInvalidateSchedule } from './shared';

const minutesBetween = (a: string, b: string) => Math.round((new Date(b).getTime() - new Date(a).getTime()) / 60_000);

/**
 * Sửa 1 buổi học: dời ngày / giờ, đổi thời lượng, phòng, sức chứa, ghi chú.
 * Đổi HLV dùng ChangeCoachDialog. Backend vẫn chặn trùng phòng / HLV — ở đây chỉ báo trước cho dễ chọn.
 */
export function EditSessionDialog({ session, onClose }: { session?: ClassSession; onClose: () => void }) {
  const toast = useToast();
  const invalidate = useInvalidateSchedule();
  const refs = useCatalogRefs();

  const [date, setDate] = useState('');
  const [time, setTime] = useState('');
  const [duration, setDuration] = useState('');
  const [roomId, setRoomId] = useState('');
  const [capacity, setCapacity] = useState('');
  const [notes, setNotes] = useState('');

  useEffect(() => {
    if (!session) return;
    const start = new Date(session.startTime);
    setDate(toDateOnly(start));
    setTime(hm(session.startTime));
    setDuration(String(minutesBetween(session.startTime, session.endTime)));
    setRoomId(String(session.roomId));
    setCapacity(String(session.maxCapacity));
    setNotes(session.notes ?? '');
  }, [session]);

  const durationNum = Number(duration);
  const capacityNum = Number(capacity);
  const validTime = /^\d{2}:\d{2}$/.test(time) && !!date;
  const start = validTime ? atTime(date, time) : undefined;
  const end = start && durationNum > 0 ? addMinutes(start, durationNum) : undefined;
  const room = refs.rooms.find((r) => String(r.roomId) === roomId);

  const daySessions = useDaySessions(session && date ? date : undefined);
  const busy = useMemo(
    () => (start && end ? busyIn(daySessions.data?.items, start, end, session?.sessionId) : undefined),
    [daySessions.data, start?.getTime(), end?.getTime(), session?.sessionId],
  );
  const roomBusy = busy?.rooms.get(Number(roomId));
  const coachBusy = session ? busy?.coaches.get(session.coachId) : undefined;

  // Chỉ gửi trường thực sự đổi.
  const changes = useMemo(() => {
    if (!session || !start || !end) return {};
    const body: Parameters<typeof catalogApi.updateSession>[1] = {};
    if (start.getTime() !== new Date(session.startTime).getTime()) body.startTime = start.toISOString();
    if (end.getTime() !== new Date(session.endTime).getTime()) body.endTime = end.toISOString();
    if (Number(roomId) !== session.roomId) body.roomId = Number(roomId);
    if (capacityNum !== session.maxCapacity) body.maxCapacity = capacityNum;
    if (notes.trim() !== (session.notes ?? '').trim()) body.notes = notes.trim();
    return body;
  }, [session, start?.getTime(), end?.getTime(), roomId, capacityNum, notes]);

  const timeChanged = !!(changes.startTime || changes.endTime);
  /** Backend gửi thông báo cho học viên đã đặt khi đổi giờ / phòng / HLV. */
  const notifies = (timeChanged || !!changes.roomId) && (session?.enrolledCount ?? 0) > 0;
  const problems = [
    !validTime && 'Chọn ngày và giờ bắt đầu.',
    validTime && !(durationNum > 0 && durationNum <= 300) && 'Thời lượng phải từ 1 đến 300 phút.',
    start && timeChanged && start <= new Date() && 'Không thể dời buổi học về thời điểm đã qua.',
    !roomId && 'Chọn phòng.',
    !(capacityNum >= 1) && 'Sức chứa phải lớn hơn 0.',
    session && capacityNum < session.enrolledCount && `Sức chứa không được nhỏ hơn ${session.enrolledCount} học viên đã đặt.`,
    room && capacityNum > room.capacity && `Phòng ${room.name} chỉ chứa tối đa ${room.capacity} người.`,
    roomBusy && `Phòng đang có ${roomBusy.className} lúc ${hm(roomBusy.startTime)}–${hm(roomBusy.endTime)}.`,
    coachBusy && `${session?.coachName} đang dạy ${coachBusy.className} lúc ${hm(coachBusy.startTime)}–${hm(coachBusy.endTime)} — đổi giờ khác hoặc đổi HLV trước.`,
  ].filter(Boolean) as string[];
  const hasChanges = Object.keys(changes).length > 0;

  const m = useMutation({
    mutationFn: () => catalogApi.updateSession(session!.sessionId, changes),
    onSuccess: (s) => {
      toast(`Đã cập nhật buổi ${s.className} · ${dow(s.startTime)} ${dmy(s.startTime).slice(0, 5)} ${hm(s.startTime)}.`
        + (notifies ? ` Đã gửi thông báo cho ${s.enrolledCount} học viên.` : ''));
      invalidate();
      onClose();
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  return (
    <Dialog open={!!session} onClose={onClose} wide title="Sửa buổi học"
      actions={<>
        <button type="button" className="btn btn-ghost" onClick={onClose}>Huỷ</button>
        <button type="button" className="btn btn-primary" disabled={!hasChanges || problems.length > 0 || m.isPending} onClick={() => m.mutate()}>
          {m.isPending && <Spinner />} Lưu thay đổi
        </button>
      </>}>
      {session && (
        <>
          <div className="alert alert-info">
            <span>
              <strong>{session.className}</strong> · hiện tại {dow(session.startTime)} {dmy(session.startTime)} {hm(session.startTime)}–{hm(session.endTime)} · {session.roomName}
              <br />HLV: <strong>{session.coachName}</strong> · {session.enrolledCount}/{session.maxCapacity} đã đặt
            </span>
          </div>

          <div className="form-grid">
            <div className="field">
              <label className="label" htmlFor="es-date">Ngày</label>
              <input id="es-date" className="input" type="date" min={toDateOnly(new Date())} value={date} onChange={(e) => setDate(e.target.value)} />
            </div>

            <div className="field">
              <label className="label" htmlFor="es-time">Giờ bắt đầu</label>
              <input id="es-time" className="input" type="time" step={300} value={time} onChange={(e) => setTime(e.target.value)} />
              {end && <span className="hint"><Clock size={12} aria-hidden="true" /> Kết thúc {hm(end)}</span>}
            </div>

            <div className="field">
              <label className="label" htmlFor="es-dur">Thời lượng (phút)</label>
              <input id="es-dur" className="input" type="number" min={1} max={300} value={duration} onChange={(e) => setDuration(e.target.value)} />
            </div>

            <div className="field">
              <label className="label" htmlFor="es-room">Phòng</label>
              <select id="es-room" className="select" value={roomId} onChange={(e) => setRoomId(e.target.value)}>
                {!refs.rooms.some((r) => r.roomId === session.roomId) && <option value={session.roomId}>{session.roomName}</option>}
                {refs.rooms.map((r) => {
                  const b = busy?.rooms.get(r.roomId);
                  return <option key={r.roomId} value={r.roomId}>{r.name} · {r.capacity} chỗ{b ? ` · đang dùng ${hm(b.startTime)}–${hm(b.endTime)}` : ''}</option>;
                })}
              </select>
            </div>

            <div className="field">
              <label className="label" htmlFor="es-cap">Sức chứa</label>
              <input id="es-cap" className="input" type="number" min={Math.max(1, session.enrolledCount)} max={room?.capacity ?? 500}
                value={capacity} onChange={(e) => setCapacity(e.target.value)} />
              <span className="hint">
                {session.enrolledCount > 0 ? `Tối thiểu ${session.enrolledCount} (đã đặt)` : 'Chưa ai đặt'}{room ? ` · tối đa ${room.capacity} theo phòng` : ''}.
              </span>
            </div>

            <div className="field" style={{ gridColumn: '1 / -1' }}>
              <label className="label" htmlFor="es-notes">Ghi chú</label>
              <input id="es-notes" className="input" maxLength={500} value={notes} onChange={(e) => setNotes(e.target.value)} />
            </div>
          </div>

          <section aria-live="polite" className="stack" style={{ ['--gap' as string]: '8px' }}>
            {problems.length > 0 ? (
              <div className="alert alert-warn">{problems[0]}</div>
            ) : notifies ? (
              <div className="alert alert-info">
                {session.enrolledCount} học viên đã đặt vẫn được giữ chỗ và sẽ nhận thông báo về thay đổi khi bạn lưu.
              </div>
            ) : null}
          </section>
        </>
      )}
    </Dialog>
  );
}
