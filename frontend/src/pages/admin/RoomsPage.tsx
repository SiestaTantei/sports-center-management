import { useEffect, useMemo, useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Ban, Pencil, Plus, RotateCcw, Search, Wrench } from 'lucide-react';
import { catalogApi } from '../../api/endpoints';
import { errorMessage } from '../../api/client';
import type { ClassSession, Room, RoomStatus } from '../../api/types';
import { dmy, dow, hm } from '../../lib/format';
import { Dialog, Empty, ErrorBox, SkeletonRows, Spinner, useDebounced, useToast } from '../../components/ui';
import { PageHeader } from '../../components/kit';
import { suggestRoomCode } from './classes/QuickAddRoom';

const CODE_RE = /^[A-Za-z0-9_-]{1,30}$/;

const STATUS_BADGE: Record<string, [string, string]> = {
  ACTIVE: ['Đang dùng', 'badge-success'],
  MAINTENANCE: ['Bảo trì', 'badge-warn'],
  INACTIVE: ['Ngừng dùng', 'badge-neutral'],
};

/** Làm mới mọi danh sách phòng (trang này + dropdown ở Lớp học / Lịch) và lịch buổi học. */
function useInvalidateRooms() {
  const qc = useQueryClient();
  return () => {
    qc.invalidateQueries({ queryKey: ['rooms'] });
    qc.invalidateQueries({ queryKey: ['sessions'] });
  };
}

export default function RoomsPage() {
  const [keyword, setKeyword] = useState('');
  const [status, setStatus] = useState<RoomStatus | ''>('ACTIVE');
  const kw = useDebounced(keyword.trim(), 300);
  const [form, setForm] = useState<{ editing?: Room }>();
  const [changing, setChanging] = useState<{ room: Room; to: RoomStatus }>();

  const rooms = useQuery({
    queryKey: ['rooms', 'admin', kw, status],
    queryFn: () => catalogApi.roomsAdmin({ keyword: kw || undefined, status: status || undefined }),
    placeholderData: (p) => p,
  });

  return (
    <main className="page">
      <PageHeader
        title="Phòng tập"
        description={<>{rooms.data ? `${rooms.data.length} phòng` : '…'} · chỉ phòng đang dùng mới được xếp buổi học.</>}
        actions={<button type="button" className="btn btn-primary" onClick={() => setForm({})}>
          <Plus size={18} aria-hidden="true" /> Thêm phòng
        </button>}
      />

      <div className="row">
        <div style={{ position: 'relative', flex: '1 1 260px' }}>
          <Search size={18} aria-hidden="true" style={{ position: 'absolute', left: 14, top: 14, color: 'var(--muted)' }} />
          <label htmlFor="room-kw" className="sr-only">Tìm phòng</label>
          <input id="room-kw" className="input" style={{ paddingLeft: 42 }} placeholder="Tìm theo tên hoặc mã phòng"
            value={keyword} onChange={(e) => setKeyword(e.target.value)} />
        </div>
        <div className="segmented" role="group" aria-label="Trạng thái phòng">
          {([['ACTIVE', 'Đang dùng'], ['MAINTENANCE', 'Bảo trì'], ['INACTIVE', 'Ngừng dùng'], ['', 'Tất cả']] as const).map(([v, l]) => (
            <button key={l} type="button" aria-pressed={status === v} onClick={() => setStatus(v)}>{l}</button>
          ))}
        </div>
      </div>

      <section className="card card-tight" aria-label="Danh sách phòng tập">
        {rooms.isLoading ? <div style={{ padding: 16 }}><SkeletonRows /></div>
          : rooms.isError ? <div style={{ padding: 16 }}><ErrorBox error={rooms.error} onRetry={() => rooms.refetch()} /></div>
          : !rooms.data?.length ? (
            <Empty title={kw ? 'Không có phòng phù hợp'
              : status === 'MAINTENANCE' ? 'Không có phòng nào đang bảo trì'
              : status === 'INACTIVE' ? 'Không có phòng nào ngừng dùng'
              : status === 'ACTIVE' ? 'Chưa có phòng nào đang dùng'
              : 'Chưa có phòng tập nào'}>
              {!kw && (status === 'ACTIVE' || status === '') && <button type="button" className="btn btn-sm btn-primary" onClick={() => setForm({})}><Plus size={14} aria-hidden="true" /> Thêm phòng</button>}
            </Empty>
          ) : (
            <div className="table-wrap">
              <table className="table">
                <thead><tr><th>Phòng</th><th>Vị trí</th><th className="right">Sức chứa</th><th>Trạng thái</th><th /></tr></thead>
                <tbody>
                  {rooms.data.map((r) => {
                    const [label, tone] = STATUS_BADGE[r.status] ?? [r.status, 'badge-neutral'];
                    return (
                      <tr key={r.roomId}>
                        <td><div className="strong">{r.name}</div><div className="small muted">{r.code}</div></td>
                        <td className="muted">{r.location || '—'}</td>
                        <td className="right">{r.capacity}</td>
                        <td><span className={`badge ${tone}`}>{label}</span></td>
                        <td className="right nowrap">
                          <button type="button" className="icon-btn" style={{ marginRight: 8 }} aria-label={`Sửa phòng ${r.name}`} title="Sửa"
                            onClick={() => setForm({ editing: r })}>
                            <Pencil size={16} />
                          </button>
                          {r.status === 'ACTIVE' ? (
                            <>
                              <button type="button" className="icon-btn" style={{ marginRight: 8 }} aria-label={`Chuyển phòng ${r.name} sang bảo trì`} title="Bảo trì"
                                onClick={() => setChanging({ room: r, to: 'MAINTENANCE' })}>
                                <Wrench size={16} />
                              </button>
                              <button type="button" className="icon-btn" aria-label={`Ngừng dùng phòng ${r.name}`} title="Ngừng dùng"
                                onClick={() => setChanging({ room: r, to: 'INACTIVE' })}>
                                <Ban size={16} />
                              </button>
                            </>
                          ) : (
                            <button type="button" className="icon-btn" aria-label={`Mở lại phòng ${r.name}`} title="Mở lại"
                              onClick={() => setChanging({ room: r, to: 'ACTIVE' })}>
                              <RotateCcw size={16} />
                            </button>
                          )}
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>
          )}
      </section>

      <RoomFormDialog open={!!form} editing={form?.editing} onClose={() => setForm(undefined)} />
      <RoomStatusDialog target={changing} onClose={() => setChanging(undefined)} />
    </main>
  );
}

/* ── Thêm / sửa phòng ─────────────────────────────────────────────────── */
type Form = { code: string; name: string; capacity: string; location: string };
const fromRoom = (r?: Room): Form => ({
  code: r?.code ?? '', name: r?.name ?? '', capacity: r ? String(r.capacity) : '', location: r?.location ?? '',
});

function RoomFormDialog({ open, editing, onClose }: { open: boolean; editing?: Room; onClose: () => void }) {
  const toast = useToast();
  const invalidate = useInvalidateRooms();
  const [f, setF] = useState<Form>(() => fromRoom(editing));
  const [codeTouched, setCodeTouched] = useState(false);
  const isEdit = !!editing;

  useEffect(() => {
    if (open) { setF(fromRoom(editing)); setCodeTouched(!!editing); }
  }, [open, editing?.roomId]); // eslint-disable-line react-hooks/exhaustive-deps

  const set = <K extends keyof Form>(k: K, v: Form[K]) => setF((x) => ({ ...x, [k]: v }));
  const cap = Number(f.capacity);
  const shrinking = isEdit && Number.isInteger(cap) && cap < editing!.capacity;

  const errors = useMemo(() => ({
    name: f.name.trim().length < 2 ? 'Nhập tên phòng.' : f.name.trim().length > 100 ? 'Tối đa 100 ký tự.' : '',
    code: !CODE_RE.test(f.code.trim()) ? 'Chỉ gồm chữ không dấu, số, "-" hoặc "_" (tối đa 30).' : '',
    capacity: !Number.isInteger(cap) || cap < 1 || cap > 500 ? 'Sức chứa từ 1 đến 500.' : '',
    location: f.location.length > 150 ? 'Tối đa 150 ký tự.' : '',
  }), [f, cap]);
  const valid = Object.values(errors).every((e) => !e);

  const m = useMutation({
    mutationFn: () => {
      const body = { code: f.code.trim().toUpperCase(), name: f.name.trim(), capacity: cap, location: f.location.trim() || null };
      return isEdit ? catalogApi.updateRoom(editing!.roomId, body) : catalogApi.createRoom(body);
    },
    onSuccess: (r) => {
      toast(isEdit ? `Đã lưu phòng ${r.name}.` : `Đã thêm phòng ${r.name}.`);
      invalidate();
      onClose();
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const submit = (e: FormEvent) => {
    e.preventDefault();
    if (valid && !m.isPending) m.mutate();
  };

  return (
    <Dialog open={open} onClose={onClose} title={isEdit ? `Sửa phòng ${editing!.code}` : 'Thêm phòng tập'}
      actions={<>
        <button type="button" className="btn btn-ghost" onClick={onClose}>Huỷ</button>
        <button type="submit" form="room-form" className="btn btn-primary" disabled={!valid || m.isPending}>
          {m.isPending && <Spinner />} {isEdit ? 'Lưu thay đổi' : 'Thêm phòng'}
        </button>
      </>}>
      <form id="room-form" className="form-grid" onSubmit={submit}>
        <div className="field" style={{ gridColumn: '1 / -1' }}>
          <label className="label" htmlFor="rf-name">Tên phòng *</label>
          <input id="rf-name" className="input" autoFocus maxLength={100} value={f.name} placeholder="VD: Studio Yoga A"
            onChange={(e) => {
              const name = e.target.value;
              setF((x) => ({ ...x, name, code: codeTouched ? x.code : suggestRoomCode(name) }));
            }} />
          {errors.name && f.name && <span className="field-error">{errors.name}</span>}
        </div>
        <div className="field">
          <label className="label" htmlFor="rf-code">Mã phòng *</label>
          <input id="rf-code" className="input" maxLength={30} value={f.code}
            onChange={(e) => { setCodeTouched(true); set('code', e.target.value.toUpperCase()); }} />
          {errors.code && f.code && <span className="field-error">{errors.code}</span>}
        </div>
        <div className="field">
          <label className="label" htmlFor="rf-cap">Sức chứa *</label>
          <input id="rf-cap" className="input" type="number" min={1} max={500} value={f.capacity}
            onChange={(e) => set('capacity', e.target.value)} />
          {errors.capacity && f.capacity ? <span className="field-error">{errors.capacity}</span>
            : shrinking && <span className="hint">Các buổi sắp tới và lớp dùng phòng này sẽ được hạ sức chứa theo. Buổi đã có nhiều người đặt hơn sẽ chặn việc giảm.</span>}
        </div>
        <div className="field" style={{ gridColumn: '1 / -1' }}>
          <label className="label" htmlFor="rf-loc">Vị trí</label>
          <input id="rf-loc" className="input" maxLength={150} value={f.location} placeholder="VD: Tầng 2, khu B"
            onChange={(e) => set('location', e.target.value)} />
        </div>
      </form>
    </Dialog>
  );
}

/* ── Đổi trạng thái phòng: xử lý các buổi sắp tới trước khi bảo trì / ngừng dùng ── */
const TO_LABEL: Record<RoomStatus, string> = { ACTIVE: 'Mở lại phòng', MAINTENANCE: 'Chuyển sang bảo trì', INACTIVE: 'Ngừng dùng phòng' };

function RoomStatusDialog({ target, onClose }: { target?: { room: Room; to: RoomStatus }; onClose: () => void }) {
  const toast = useToast();
  const invalidate = useInvalidateRooms();
  const [moveTo, setMoveTo] = useState<number>();
  const [reason, setReason] = useState('');
  const [failures, setFailures] = useState<{ s: ClassSession; msg: string }[]>([]);
  const deactivating = !!target && target.to !== 'ACTIVE';

  useEffect(() => { setMoveTo(undefined); setReason(''); setFailures([]); }, [target?.room.roomId, target?.to]);

  const upcoming = useQuery({
    queryKey: ['sessions', 'room-upcoming', target?.room.roomId],
    queryFn: () => catalogApi.sessions({ roomId: target!.room.roomId, status: 'SCHEDULED', fromDate: new Date().toISOString(), pageSize: 100 }),
    enabled: deactivating,
  });
  const sessions = useMemo(
    () => (upcoming.data?.items ?? []).filter((s) => new Date(s.startTime).getTime() > Date.now()),
    [upcoming.data],
  );

  const activeRooms = useQuery({ queryKey: ['rooms', 'ACTIVE'], queryFn: () => catalogApi.rooms('ACTIVE'), enabled: deactivating });
  const targets = (activeRooms.data ?? []).filter((r) => r.roomId !== target?.room.roomId);
  const dest = targets.find((r) => r.roomId === moveTo);

  /** Chạy lần lượt từng buổi; buổi lỗi (trùng lịch, quá sức chứa…) giữ lại kèm lý do. */
  const runEach = async (fn: (s: ClassSession) => Promise<unknown>) => {
    const failed: { s: ClassSession; msg: string }[] = [];
    for (const s of sessions) {
      try { await fn(s); } catch (e) { failed.push({ s, msg: errorMessage(e) }); }
    }
    return failed;
  };
  const afterBatch = (verb: string) => (failed: { s: ClassSession; msg: string }[]) => {
    const done = sessions.length - failed.length;
    setFailures(failed);
    if (done > 0) toast(`Đã ${verb} ${done} buổi.`);
    if (failed.length) toast(`${failed.length} buổi chưa xử lý được — xem lý do bên dưới.`, 'error');
    invalidate();
    upcoming.refetch();
  };

  const move = useMutation({
    mutationFn: () => runEach((s) => catalogApi.updateSession(s.sessionId, {
      roomId: dest!.roomId,
      ...(s.maxCapacity > dest!.capacity ? { maxCapacity: Math.max(dest!.capacity, s.enrolledCount) } : {}),
    })),
    onSuccess: afterBatch('chuyển'),
  });
  const cancel = useMutation({
    mutationFn: () => runEach((s) => catalogApi.cancelSession(s.sessionId, reason.trim() || `Phòng ${target!.room.name} ${target!.to === 'MAINTENANCE' ? 'bảo trì' : 'ngừng sử dụng'}`)),
    onSuccess: afterBatch('huỷ'),
  });
  const change = useMutation({
    mutationFn: () => catalogApi.setRoomStatus(target!.room.roomId, target!.to),
    onSuccess: (r) => { toast(`${r.name}: ${STATUS_BADGE[r.status]?.[0] ?? r.status}.`); invalidate(); onClose(); },
    onError: (e) => { toast(errorMessage(e), 'error'); upcoming.refetch(); },
  });

  const busy = move.isPending || cancel.isPending || change.isPending;
  const blocked = deactivating && (upcoming.isLoading || sessions.length > 0);

  return (
    <Dialog open={!!target} onClose={onClose} wide={deactivating && sessions.length > 0}
      title={target ? `${TO_LABEL[target.to]} · ${target.room.name}` : ''}
      actions={<>
        <button type="button" className="btn btn-ghost" onClick={onClose}>Đóng</button>
        <button type="button" className={`btn ${deactivating ? 'btn-danger' : 'btn-primary'}`} disabled={blocked || busy}
          onClick={() => change.mutate()}>
          {change.isPending && <Spinner />} {target ? TO_LABEL[target.to] : ''}
        </button>
      </>}>
      {target && !deactivating && <p>Phòng sẽ được dùng lại để xếp buổi học.</p>}
      {target && deactivating && (
        upcoming.isLoading ? <SkeletonRows rows={3} />
          : upcoming.isError ? <ErrorBox error={upcoming.error} onRetry={() => upcoming.refetch()} />
          : sessions.length === 0 ? (
            <div className="alert alert-info"><span>Phòng không còn buổi học nào sắp tới — có thể {TO_LABEL[target.to].toLowerCase()} ngay.</span></div>
          ) : (
            <div className="stack" style={{ ['--gap' as string]: '12px' }}>
              <div className="alert alert-warn">
                <span>Phòng còn <strong>{sessions.length} buổi học sắp tới</strong>. Hãy chuyển sang phòng khác hoặc huỷ các buổi này
                  (hội viên đã đặt được báo và hoàn lượt) trước khi {TO_LABEL[target.to].toLowerCase()}.</span>
              </div>
              <div className="table-wrap" style={{ maxHeight: 240, overflowY: 'auto' }}>
                <table className="table">
                  <thead><tr><th>Buổi</th><th>Thời gian</th><th className="right">Đã đặt</th><th>Lỗi</th></tr></thead>
                  <tbody>
                    {sessions.map((s) => (
                      <tr key={s.sessionId}>
                        <td>{s.className}<div className="small muted">{s.coachName}</div></td>
                        <td className="nowrap">{dow(s.startTime)} {dmy(s.startTime)} {hm(s.startTime)}–{hm(s.endTime)}</td>
                        <td className="right">{s.enrolledCount}/{s.maxCapacity}</td>
                        <td className="small" style={{ color: 'var(--danger)' }}>{failures.find((f) => f.s.sessionId === s.sessionId)?.msg ?? ''}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>

              <div className="row" style={{ ['--gap' as string]: '8px', alignItems: 'flex-end' }}>
                <div className="field" style={{ flex: '1 1 220px' }}>
                  <label className="label" htmlFor="rs-dest">Chuyển tất cả sang phòng</label>
                  <select id="rs-dest" className="input" value={moveTo ?? ''} onChange={(e) => setMoveTo(e.target.value ? Number(e.target.value) : undefined)}>
                    <option value="">— Chọn phòng —</option>
                    {targets.map((r) => <option key={r.roomId} value={r.roomId}>{r.name} · {r.capacity} chỗ</option>)}
                  </select>
                </div>
                <button type="button" className="btn btn-primary" disabled={!dest || busy} onClick={() => move.mutate()}>
                  {move.isPending && <Spinner />} Chuyển {sessions.length} buổi
                </button>
              </div>

              <div className="row" style={{ ['--gap' as string]: '8px', alignItems: 'flex-end' }}>
                <div className="field" style={{ flex: '1 1 220px' }}>
                  <label className="label" htmlFor="rs-reason">Hoặc huỷ tất cả — lý do gửi hội viên</label>
                  <input id="rs-reason" className="input" maxLength={200} value={reason} placeholder={`Phòng ${target.room.name} ${target.to === 'MAINTENANCE' ? 'bảo trì' : 'ngừng sử dụng'}`}
                    onChange={(e) => setReason(e.target.value)} />
                </div>
                <button type="button" className="btn btn-danger" disabled={busy} onClick={() => cancel.mutate()}>
                  {cancel.isPending && <Spinner />} Huỷ {sessions.length} buổi
                </button>
              </div>
            </div>
          )
      )}
    </Dialog>
  );
}
