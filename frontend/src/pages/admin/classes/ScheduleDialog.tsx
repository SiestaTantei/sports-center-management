import { useEffect, useMemo, useState } from 'react';
import { useMutation, useQuery } from '@tanstack/react-query';
import { AlertTriangle, CheckCircle2, Clock } from 'lucide-react';
import { catalogApi } from '../../../api/endpoints';
import { errorMessage } from '../../../api/client';
import type { BulkItemResult, BulkSessionsRequest, BulkSessionsResponse, ClassItem } from '../../../api/types';
import { addDays, dmy, dow, hm, toDateOnly } from '../../../lib/format';
import {
  addMinutes, atTime, busyIn, DAY_PRESETS, WEEK_DAYS,
} from '../../../lib/scheduling';
import { Dialog, ErrorBox, Spinner, useDebounced, useToast } from '../../../components/ui';
import { coachOptionLabel, useCatalogRefs, useDaySessions, useInvalidateSchedule, useRankedCoaches } from './shared';

type Mode = 'single' | 'weekly';

const RESULT_TEXT: Record<BulkItemResult, [string, string]> = {
  OK: ['Trống', 'success'],
  CREATED: ['Đã tạo', 'success'],
  ROOM_CONFLICT: ['Trùng phòng', 'danger'],
  COACH_CONFLICT: ['Trùng HLV', 'danger'],
  PAST: ['Đã qua', 'neutral'],
};

const RANGE_PRESETS = [4, 8, 12];

/** Đọc lịch cố định "T2, T4, T6 - 18:00" (server suy ra từ buổi đã xếp) ⇒ thứ + giờ để điền sẵn. */
function parsePattern(p?: string | null) {
  if (!p) return undefined;
  const up = p.toUpperCase();
  const days = WEEK_DAYS.filter((d) => new RegExp(`(^|[^0-9A-Z])${d.l}(?![0-9])`).test(up)).map((d) => d.v);
  const t = up.match(/(\d{1,2})\s*[:H]\s*(\d{2})/);
  const time = t ? `${t[1].padStart(2, '0')}:${t[2]}` : undefined;
  return days.length ? { days, time } : undefined;
}

/**
 * Xếp lịch cho lớp: 1 buổi hoặc lặp lại hằng tuần.
 * - Chọn lớp ⇒ tự điền HLV, phòng, sức chứa, thời lượng, thứ & giờ từ mặc định của lớp.
 * - Tự kiểm tra trùng phòng/HLV ngay khi nhập (xem trước phía server, không cần bấm).
 * - Trùng HLV / phòng ⇒ gợi ý người / phòng đang rảnh, bấm 1 lần để đổi.
 * - Buổi bị trùng trong lịch lặp lại được bỏ qua, không chặn cả đợt.
 */
export function ScheduleDialog({ open, initialClassId, onClose }: {
  open: boolean; initialClassId?: number; onClose: () => void;
}) {
  const toast = useToast();
  const invalidate = useInvalidateSchedule();
  const refs = useCatalogRefs();
  const classes = useQuery({
    queryKey: ['classes', 'active-all'],
    queryFn: () => catalogApi.classes({ status: 'ACTIVE', pageSize: 100 }),
    enabled: open,
  });

  const tomorrow = toDateOnly(addDays(new Date(), 1));
  const [classId, setClassId] = useState('');
  const [mode, setMode] = useState<Mode>('weekly');
  const [date, setDate] = useState(tomorrow);
  const [fromDate, setFromDate] = useState(tomorrow);
  const [toDate, setToDate] = useState(toDateOnly(addDays(new Date(), 28)));
  const [days, setDays] = useState<number[]>([]);
  const [time, setTime] = useState('18:00');
  const [coachId, setCoachId] = useState('');
  const [pickedRoomId, setRoomId] = useState('');
  const [pickedCapacity, setCapacity] = useState('');
  const [duration, setDuration] = useState('60');
  const [notes, setNotes] = useState('');

  const cls: ClassItem | undefined = classes.data?.items.find((c) => String(c.classId) === classId);
  const sport = refs.sports.find((s) => s.sportId === cls?.sportId);
  // Lớp đã có phòng mặc định ⇒ phòng & sức chứa luôn lấy theo lớp (suy ra trực tiếp, không
  // dựa vào state — tránh giữ phòng đã chọn từ lần mở trước). Đổi phòng cho cả lớp → "Sửa lớp";
  // chuyển riêng 1 buổi → "Sửa buổi".
  const lockedRoom = !!cls?.defaultRoomId;
  const roomId = lockedRoom ? String(cls!.defaultRoomId) : pickedRoomId;
  const room = refs.rooms.find((r) => String(r.roomId) === roomId);
  const capacity = lockedRoom
    ? String(room ? Math.min(cls!.defaultCapacity, room.capacity) : cls!.defaultCapacity)
    : pickedCapacity;
  const lockedRoomInactive = lockedRoom && !refs.loading && !room;

  // Mở hộp thoại ⇒ reset + chọn sẵn lớp được truyền vào.
  useEffect(() => {
    if (!open) return;
    setClassId(initialClassId ? String(initialClassId) : '');
    setDate(tomorrow); setFromDate(tomorrow); setToDate(toDateOnly(addDays(new Date(), 28)));
    setNotes('');
  }, [open, initialClassId]); // eslint-disable-line react-hooks/exhaustive-deps

  // Chọn lớp ⇒ điền mặc định của lớp.
  useEffect(() => {
    if (!cls) return;
    setCoachId(cls.defaultCoachId ? String(cls.defaultCoachId) : '');
    setRoomId(cls.defaultRoomId ? String(cls.defaultRoomId) : '');
    setDuration(String(cls.durationMinutes));
    const r = refs.rooms.find((x) => x.roomId === cls.defaultRoomId);
    setCapacity(String(r ? Math.min(cls.defaultCapacity, r.capacity) : cls.defaultCapacity));
    const p = parsePattern(cls.schedulePattern);
    if (p) { setDays(p.days); if (p.time) setTime(p.time); setMode('weekly'); }
    else setDays([new Date(`${tomorrow}T00:00`).getDay()]);
  }, [open, cls?.classId, refs.rooms.length]); // eslint-disable-line react-hooks/exhaustive-deps

  const pickRoom = (id: string) => {
    setRoomId(id);
    const r = refs.rooms.find((x) => String(x.roomId) === id);
    if (r && (!capacity || Number(capacity) > r.capacity)) setCapacity(String(Math.min(cls?.defaultCapacity ?? r.capacity, r.capacity)));
  };
  const toggleDay = (v: number) => setDays((xs) => (xs.includes(v) ? xs.filter((x) => x !== v) : [...xs, v]));

  // ── Ai / phòng nào đang bận (chỉ áp dụng chế độ 1 buổi) ───────────────
  const durationNum = Number(duration);
  const singleStart = mode === 'single' && date && time ? atTime(date, time) : undefined;
  const singleEnd = singleStart && durationNum > 0 ? addMinutes(singleStart, durationNum) : undefined;
  const daySessions = useDaySessions(mode === 'single' && open ? date : undefined);
  const busy = useMemo(
    () => (singleStart && singleEnd ? busyIn(daySessions.data?.items, singleStart, singleEnd) : undefined),
    [daySessions.data, singleStart?.getTime(), singleEnd?.getTime()], // eslint-disable-line react-hooks/exhaustive-deps
  );
  const ranked = useRankedCoaches(refs.coaches, sport, busy?.coaches);

  // ── Kiểm tra hợp lệ + xem trước (dryRun) tự động ─────────────────────
  const capNum = Number(capacity);
  const problems = [
    !cls && 'Chọn lớp.',
    !coachId && 'Chọn huấn luyện viên.',
    !roomId && 'Chọn phòng.',
    lockedRoomInactive && `Phòng của lớp (${cls?.defaultRoomName ?? 'mặc định'}) đang không hoạt động — đổi phòng trong "Sửa lớp".`,
    (!Number.isInteger(capNum) || capNum < 1 || (room && capNum > room.capacity)) && `Sức chứa phải từ 1 đến ${room?.capacity ?? 500}.`,
    (!Number.isInteger(durationNum) || durationNum < 1 || durationNum > 300) && 'Thời lượng từ 1 đến 300 phút.',
    !/^\d{2}:\d{2}$/.test(time) && 'Chọn giờ bắt đầu.',
    mode === 'weekly' && !days.length && 'Chọn ít nhất một thứ trong tuần.',
    mode === 'weekly' && toDate < fromDate && 'Ngày kết thúc phải sau ngày bắt đầu.',
  ].filter(Boolean) as string[];

  const body: Omit<BulkSessionsRequest, 'dryRun'> | null = problems.length ? null : {
    classId: cls!.classId,
    coachId: Number(coachId),
    roomId: Number(roomId),
    maxCapacity: capNum,
    durationMinutes: durationNum,
    fromDate: mode === 'single' ? date : fromDate,
    toDate: mode === 'single' ? date : toDate,
    daysOfWeek: mode === 'single' ? [atTime(date, '00:00').getDay()] : [...days].sort(),
    startTime: `${time}:00`,
    notes: notes.trim() || undefined,
  };
  const bodyKey = useDebounced(body ? JSON.stringify(body) : '', 350);
  const preview = useQuery({
    queryKey: ['bulk-preview', bodyKey],
    queryFn: () => catalogApi.bulkSessions({ ...JSON.parse(bodyKey), dryRun: true }),
    enabled: open && !!bodyKey,
    retry: false,
    staleTime: 0,
  });
  const previewFresh = !!body && bodyKey === JSON.stringify(body) && preview.isSuccess;
  const okCount = previewFresh ? preview.data!.ok : 0;

  const create = useMutation({
    // Lịch cố định của lớp do server tự suy ra từ các buổi đã xếp — không cần cập nhật tay.
    mutationFn: () => catalogApi.bulkSessions({ ...body!, dryRun: false }),
    onSuccess: (res) => {
      toast(res.skipped
        ? `Đã tạo ${res.ok} buổi · bỏ qua ${res.skipped} buổi bị trùng hoặc đã qua.`
        : `Đã tạo ${res.ok} buổi cho lớp ${cls?.name}.`);
      invalidate();
      onClose();
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const singleItem = mode === 'single' && previewFresh ? preview.data!.items[0] : undefined;
  const freeCoaches = ranked.filter((r) => !r.busy && String(r.coach.userId) !== coachId).slice(0, 4);
  const freeRooms = refs.rooms
    .filter((r) => !busy?.rooms.has(r.roomId) && String(r.roomId) !== roomId && r.capacity >= capNum)
    .sort((a, b) => a.capacity - b.capacity).slice(0, 4);

  return (
    <Dialog open={open} onClose={onClose} wide title="Xếp lịch học"
      actions={<>
        <button type="button" className="btn btn-ghost" onClick={onClose}>Huỷ</button>
        <button type="button" className="btn btn-primary" disabled={!okCount || create.isPending} onClick={() => create.mutate()}>
          {create.isPending && <Spinner />}
          {okCount ? `Tạo ${okCount} buổi` : 'Tạo buổi học'}
        </button>
      </>}>
      <div className="form-grid">
        <div className="field" style={{ gridColumn: '1 / -1' }}>
          <label className="label" htmlFor="sd-class">Lớp</label>
          <select id="sd-class" className="select" value={classId} onChange={(e) => setClassId(e.target.value)} autoFocus={!initialClassId}>
            <option value="">— Chọn lớp —</option>
            {classes.data?.items.map((c) => <option key={c.classId} value={c.classId}>{c.name} · {c.code} · {c.sportName}</option>)}
          </select>
        </div>

        <div className="field" style={{ gridColumn: '1 / -1' }}>
          <div className="segmented" role="group" aria-label="Kiểu xếp lịch">
            <button type="button" aria-pressed={mode === 'weekly'} onClick={() => setMode('weekly')}>Lặp lại hằng tuần</button>
            <button type="button" aria-pressed={mode === 'single'} onClick={() => setMode('single')}>Một buổi</button>
          </div>
        </div>

        {mode === 'single' ? (
          <div className="field">
            <label className="label" htmlFor="sd-date">Ngày</label>
            <input id="sd-date" className="input" type="date" min={toDateOnly(new Date())} value={date} onChange={(e) => setDate(e.target.value)} />
          </div>
        ) : (
          <>
            <div className="field" style={{ gridColumn: '1 / -1' }}>
              <span className="label" id="sd-days">Các thứ trong tuần</span>
              <div className="row" style={{ ['--gap' as string]: '8px' }} role="group" aria-labelledby="sd-days">
                {WEEK_DAYS.map((d) => (
                  <button key={d.v} type="button" className="chip" aria-pressed={days.includes(d.v)} onClick={() => toggleDay(d.v)}>{d.l}</button>
                ))}
                <span className="muted small" style={{ marginLeft: 8 }}>Nhanh:</span>
                {DAY_PRESETS.map((p) => (
                  <button key={p.l} type="button" className="btn btn-sm btn-ghost" onClick={() => setDays(p.days)}>{p.l}</button>
                ))}
              </div>
            </div>
            <div className="field">
              <label className="label" htmlFor="sd-from">Từ ngày</label>
              <input id="sd-from" className="input" type="date" min={toDateOnly(new Date())} value={fromDate} onChange={(e) => setFromDate(e.target.value)} />
            </div>
            <div className="field">
              <label className="label" htmlFor="sd-to">Đến ngày</label>
              <input id="sd-to" className="input" type="date" min={fromDate} value={toDate} onChange={(e) => setToDate(e.target.value)} />
              <div className="row" style={{ ['--gap' as string]: '8px' }}>
                {RANGE_PRESETS.map((w) => (
                  <button key={w} type="button" className="btn btn-sm btn-ghost"
                    onClick={() => setToDate(toDateOnly(addDays(atTime(fromDate, '00:00'), w * 7 - 1)))}>{w} tuần</button>
                ))}
              </div>
            </div>
          </>
        )}

        <div className="field">
          <label className="label" htmlFor="sd-time">Giờ bắt đầu</label>
          <input id="sd-time" className="input" type="time" step={300} value={time} onChange={(e) => setTime(e.target.value)} />
          {/^\d{2}:\d{2}$/.test(time) && durationNum > 0 && (
            <span className="hint"><Clock size={12} aria-hidden="true" /> Kết thúc {hm(addMinutes(atTime(tomorrow, time), durationNum))} ({durationNum} phút)</span>
          )}
        </div>

        <div className="field">
          <label className="label" htmlFor="sd-coach">Huấn luyện viên</label>
          <select id="sd-coach" className="select" value={coachId} onChange={(e) => setCoachId(e.target.value)}>
            <option value="">— Chọn HLV —</option>
            {ranked.map((r) => <option key={r.coach.userId} value={r.coach.userId}>{coachOptionLabel(r)}</option>)}
          </select>
          {cls?.defaultCoachId && String(cls.defaultCoachId) !== coachId && (
            <button type="button" className="btn btn-sm btn-ghost" style={{ alignSelf: 'flex-start' }} onClick={() => setCoachId(String(cls.defaultCoachId))}>
              Dùng HLV mặc định: {cls.defaultCoachName}
            </button>
          )}
        </div>

        {lockedRoom ? (
          <>
            <div className="field">
              <span className="label" id="sd-room">Phòng</span>
              <div className="input" aria-labelledby="sd-room" aria-readonly="true" style={{ background: 'var(--surface-2, #f1f5f9)', display: 'flex', alignItems: 'center' }}>
                {room ? `${room.name} · ${room.capacity} chỗ` : cls?.defaultRoomName ?? '—'}
              </div>
              <span className="hint">Theo lớp. Đổi phòng cho cả lớp ở "Sửa lớp".</span>
            </div>
            <div className="field">
              <span className="label" id="sd-cap">Sức chứa</span>
              <div className="input" aria-labelledby="sd-cap" aria-readonly="true" style={{ background: 'var(--surface-2, #f1f5f9)', display: 'flex', alignItems: 'center' }}>
                {capacity} chỗ
              </div>
              <span className="hint">Theo lớp.</span>
            </div>
          </>
        ) : (
          <>
            <div className="field">
              <label className="label" htmlFor="sd-room">Phòng</label>
              <select id="sd-room" className="select" value={roomId} onChange={(e) => pickRoom(e.target.value)}>
                <option value="">— Chọn phòng —</option>
                {refs.rooms.map((r) => {
                  const b = busy?.rooms.get(r.roomId);
                  return <option key={r.roomId} value={r.roomId}>{r.name} · {r.capacity} chỗ{b ? ` · đang dùng ${hm(b.startTime)}–${hm(b.endTime)}` : ''}</option>;
                })}
              </select>
              {cls && <span className="hint">Lớp chưa có phòng mặc định — nên đặt trong "Sửa lớp".</span>}
            </div>

            <div className="field">
              <label className="label" htmlFor="sd-cap">Sức chứa</label>
              <input id="sd-cap" className="input" type="number" min={1} max={room?.capacity ?? 500} value={capacity} onChange={(e) => setCapacity(e.target.value)} />
              {room && <span className="hint">Tối đa {room.capacity} theo phòng.</span>}
            </div>
          </>
        )}

        <div className="field">
          <label className="label" htmlFor="sd-dur">Thời lượng (phút)</label>
          <input id="sd-dur" className="input" type="number" min={1} max={300} value={duration} onChange={(e) => setDuration(e.target.value)} />
        </div>

        <div className="field" style={{ gridColumn: '1 / -1' }}>
          <label className="label" htmlFor="sd-notes">Ghi chú (không bắt buộc)</label>
          <input id="sd-notes" className="input" maxLength={500} value={notes} onChange={(e) => setNotes(e.target.value)} />
        </div>
      </div>

      {/* ── Xem trước ─────────────────────────────────────────────────── */}
      <section aria-live="polite" aria-label="Xem trước lịch" className="stack" style={{ ['--gap' as string]: '12px' }}>
        {problems.length > 0 ? (
          cls && <p className="hint" style={{ margin: 0 }}>{problems[0]}</p>
        ) : preview.isError && bodyKey === JSON.stringify(body) ? (
          <ErrorBox error={preview.error} />
        ) : !previewFresh ? (
          <div className="row muted small"><Spinner label="Đang kiểm tra lịch" /> Đang kiểm tra trùng lịch…</div>
        ) : mode === 'single' && singleItem ? (
          singleItem.result === 'OK' ? (
            <div className="alert alert-success">
              <CheckCircle2 size={18} aria-hidden="true" />
              <span>{dow(singleItem.startTime)} {dmy(singleItem.startTime)} · {hm(singleItem.startTime)}–{hm(singleItem.endTime)} — HLV và phòng đều trống.</span>
            </div>
          ) : (
            <div className="stack" style={{ ['--gap' as string]: '8px' }}>
              <div className="alert alert-danger"><AlertTriangle size={18} aria-hidden="true" /><span>{singleItem.message}</span></div>
              {singleItem.result === 'COACH_CONFLICT' && freeCoaches.length > 0 && (
                <div className="row" style={{ ['--gap' as string]: '8px' }}>
                  <span className="small muted">HLV đang rảnh:</span>
                  {freeCoaches.map((r) => (
                    <button key={r.coach.userId} type="button" className="btn btn-sm btn-outline" onClick={() => setCoachId(String(r.coach.userId))}>
                      {r.coach.fullName}{r.match ? ' ★' : ''}
                    </button>
                  ))}
                </div>
              )}
              {singleItem.result === 'ROOM_CONFLICT' && lockedRoom && (
                <p className="hint" style={{ margin: 0 }}>Phòng của lớp đang bận giờ này — chọn ngày/giờ khác.</p>
              )}
              {singleItem.result === 'ROOM_CONFLICT' && !lockedRoom && freeRooms.length > 0 && (
                <div className="row" style={{ ['--gap' as string]: '8px' }}>
                  <span className="small muted">Phòng đang trống:</span>
                  {freeRooms.map((r) => (
                    <button key={r.roomId} type="button" className="btn btn-sm btn-outline" onClick={() => pickRoom(String(r.roomId))}>
                      {r.name} · {r.capacity} chỗ
                    </button>
                  ))}
                </div>
              )}
            </div>
          )
        ) : preview.data && (
          <WeeklyPreview data={preview.data} />
        )}
      </section>
    </Dialog>
  );
}

function WeeklyPreview({ data }: { data: BulkSessionsResponse }) {
  const conflicts = data.items.filter((i) => i.result !== 'OK');
  return (
    <div className="stack" style={{ ['--gap' as string]: '8px' }}>
      <div className={`alert ${data.ok ? (data.skipped ? 'alert-warn' : 'alert-success') : 'alert-danger'}`}>
        {data.skipped ? <AlertTriangle size={18} aria-hidden="true" /> : <CheckCircle2 size={18} aria-hidden="true" />}
        <span>
          {data.ok} / {data.total} buổi trống lịch · HLV {data.coachName} · {data.roomName}
          {data.skipped > 0 && ` — ${data.skipped} buổi sẽ được bỏ qua.`}
        </span>
      </div>
      {conflicts.length > 0 && (
        <ul className="stack" style={{ ['--gap' as string]: '4px', margin: 0, padding: 0, listStyle: 'none', maxHeight: 160, overflowY: 'auto' }}>
          {conflicts.map((i) => (
            <li key={i.startTime} className="row small" style={{ ['--gap' as string]: '8px' }}>
              <span className={`badge badge-${RESULT_TEXT[i.result][1]}`}>{RESULT_TEXT[i.result][0]}</span>
              <span className="strong">{dow(i.startTime)} {dmy(i.startTime)} {hm(i.startTime)}</span>
              <span className="muted">{i.message}</span>
            </li>
          ))}
        </ul>
      )}
      <details>
        <summary className="small muted" style={{ cursor: 'pointer' }}>Xem tất cả {data.total} buổi</summary>
        <div className="row" style={{ ['--gap' as string]: '4px', marginTop: 8 }}>
          {data.items.map((i) => (
            <span key={i.startTime} className={`badge badge-${RESULT_TEXT[i.result][1]}`} title={i.message ?? undefined}>
              {dow(i.startTime)} {dmy(i.startTime).slice(0, 5)}
            </span>
          ))}
        </div>
      </details>
    </div>
  );
}
