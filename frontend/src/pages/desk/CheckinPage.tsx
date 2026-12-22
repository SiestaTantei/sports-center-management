import { useEffect, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertTriangle, CheckCircle2, ChevronLeft, ChevronRight, ClipboardCheck, Clock,
  LogOut, MapPin, Phone, QrCode, Search, ShieldAlert, Unlock, UserCheck, UserX, X,
} from 'lucide-react';
import { checkinsApi, coachAttendancesApi, membershipApi, catalogApi, bookingsApi, bookingApi } from '../../api/endpoints';
import { errorMessage } from '../../api/client';
import type { ClassSession, CoachAttendanceItem, CoachAttendanceStatus, UserResponse } from '../../api/types';
import {
  addDays, attendanceWindow, bookingStatus, dmy, dowLong, hm, initials, parseDateOnly,
  subscriptionStatus, toDateOnly,
} from '../../lib/format';
import { MemberAutocomplete } from '../../components/MemberAutocomplete';
import { Badge, Dialog, Empty, ErrorBox, SkeletonRows, Spinner, StatusBadge, useDebounced, useToast } from '../../components/ui';
import { PageHeader } from '../../components/kit';

type DeskTab = 'class' | 'coach' | 'gate';

const coachAttendanceBadge: Record<CoachAttendanceStatus, [string, string]> = {
  PRESENT: ['Có mặt', 'success'],
  LATE: ['Đi muộn', 'warn'],
  ABSENT: ['Vắng mặt', 'danger'],
};

function useNow() {
  const [now, setNow] = useState(() => Date.now());
  useEffect(() => {
    const t = setInterval(() => setNow(Date.now()), 30_000);
    return () => clearInterval(t);
  }, []);
  return now;
}

export default function CheckinPage() {
  const [tab, setTab] = useState<DeskTab>('coach');

  const head: Record<DeskTab, { title: string; sub: string }> = {
    coach: {
      title: 'Điểm danh Huấn luyện viên',
      sub: 'Lễ tân điểm danh HLV theo từng buổi dạy trong ngày (học viên trong lớp do chính HLV điểm danh).',
    },
    class: {
      title: 'Điểm danh lớp học',
      sub: 'Chọn buổi lớp trước, sau đó điểm danh từng học viên đã đặt trong buổi đó.',
    },
    gate: {
      title: 'Kiểm tra thẻ & Check-in cổng',
      sub: 'Quét mã hội viên hoặc SĐT để kiểm tra hiệu lực gói tập khi hội viên ra/vào trung tâm (không điểm danh buổi học).',
    },
  };

  return (
    <main className="page">
      <PageHeader
        title={head[tab].title}
        description={head[tab].sub}
        actions={
          <div className="segmented" role="tablist" aria-label="Chế độ tại quầy">
            <button
              type="button"
              role="tab"
              aria-selected={tab === 'class'}
              aria-pressed={tab === 'class'}
              onClick={() => setTab('class')}
            >
              <UserCheck size={16} aria-hidden="true" style={{ verticalAlign: -3, marginRight: 6 }} />
              Điểm danh lớp
            </button>
            <button
              type="button"
              role="tab"
              aria-selected={tab === 'coach'}
              aria-pressed={tab === 'coach'}
              onClick={() => setTab('coach')}
            >
              <ClipboardCheck size={16} aria-hidden="true" style={{ verticalAlign: -3, marginRight: 6 }} />
              Điểm danh HLV
            </button>
            <button
              type="button"
              role="tab"
              aria-selected={tab === 'gate'}
              aria-pressed={tab === 'gate'}
              onClick={() => setTab('gate')}
            >
              <QrCode size={16} aria-hidden="true" style={{ verticalAlign: -3, marginRight: 6 }} />
              Check-in thẻ hội viên
            </button>
          </div>
        }
      />

      {tab === 'class' ? <ClassAttendanceSection /> : tab === 'coach' ? <CoachAttendanceSection /> : <MemberGateCheckinSection />}
    </main>
  );
}

/* ── TAB ĐIỂM DANH LỚP HỌC: CHỌN BUỔI TRƯỚC → ĐIỂM DANH TỪNG HỌC VIÊN ────── */
function ClassAttendanceSection() {
  const qc = useQueryClient();
  const toast = useToast();
  const todayStr = toDateOnly(new Date());
  const [date, setDate] = useState(todayStr);
  const [selected, setSelected] = useState<ClassSession>();
  const selectedId = selected?.sessionId;
  const dateObj = parseDateOnly(date);

  const sessions = useQuery({
    queryKey: ['class-sessions-attendance', date],
    queryFn: () => catalogApi.sessions({ fromDate: `${date}T00:00:00`, toDate: `${date}T23:59:59`, pageSize: 100 }),
    refetchInterval: 30_000,
  });

  const roster = useQuery({
    queryKey: ['session-roster', selectedId],
    queryFn: () => bookingsApi.bySession(selectedId!),
    enabled: !!selectedId,
  });

  const mark = useMutation({
    mutationFn: ({ bookingId, action }: { bookingId: number; action: 'present' | 'absent' }) =>
      action === 'present' ? bookingApi.checkIn(bookingId) : bookingApi.markNoShow(bookingId),
    onSuccess: (_d, { action }) => {
      toast(action === 'present' ? 'Đã điểm danh học viên có mặt.' : 'Đã đánh dấu học viên vắng.');
      qc.invalidateQueries({ queryKey: ['session-roster', selectedId] });
      qc.invalidateQueries({ queryKey: ['class-sessions-attendance', date] });
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const busyBookingId = mark.isPending ? (mark.variables as { bookingId: number } | undefined)?.bookingId : undefined;
  const items = roster.data?.items ?? [];
  const active = items.filter((b) => b.status !== 'CANCELLED');
  const attended = active.filter((b) => b.status === 'ATTENDED').length;
  const shift = (d: number) => setDate(toDateOnly(addDays(dateObj, d)));

  const pick = (s: ClassSession) => setSelected(s);

  return (
    <div className="split">
      {/* CỘT TRÁI: CHỌN BUỔI LỚP */}
      <section className="main card stack" style={{ ['--gap' as string]: '16px' }} aria-label="Chọn buổi lớp để điểm danh">
        <div className="row-between" style={{ ['--gap' as string]: '12px', flexWrap: 'wrap' }}>
          <span className="label">1. Chọn buổi lớp</span>
          <div className="row" style={{ ['--gap' as string]: '8px' }}>
            <button type="button" className="icon-btn" aria-label="Ngày trước" onClick={() => shift(-1)}><ChevronLeft size={18} /></button>
            <input type="date" className="input" style={{ width: 170 }} aria-label="Chọn ngày" value={date} onChange={(e) => { if (e.target.value) { setDate(e.target.value); setSelected(undefined); } }} />
            <button type="button" className="icon-btn" aria-label="Ngày sau" onClick={() => shift(1)}><ChevronRight size={18} /></button>
            {date !== todayStr && <button type="button" className="btn btn-sm btn-ghost" onClick={() => { setDate(todayStr); setSelected(undefined); }}>Hôm nay</button>}
          </div>
        </div>
        <span className="small muted">{dowLong(dateObj)} · {dmy(dateObj)}</span>

        {sessions.isLoading ? <SkeletonRows rows={5} />
          : sessions.isError ? <ErrorBox error={sessions.error} onRetry={() => sessions.refetch()} />
          : !sessions.data?.items.length ? <Empty title="Không có buổi lớp nào trong ngày này"><span className="small muted">Chọn ngày khác để xem lịch lớp.</span></Empty>
          : (
            <div className="stack" style={{ ['--gap' as string]: '8px', maxHeight: 560, overflowY: 'auto' }}>
              {sessions.data.items.map((s) => {
                const isSel = s.sessionId === selectedId;
                return (
                  <button
                    key={s.sessionId}
                    type="button"
                    onClick={() => pick(s)}
                    className="row-between"
                    style={{
                      textAlign: 'left', padding: '12px 14px', borderRadius: 10, cursor: 'pointer',
                      border: `1px solid ${isSel ? 'var(--primary)' : 'var(--line)'}`,
                      background: isSel ? 'var(--primary-soft)' : 'var(--surface)', color: 'inherit', width: '100%',
                    }}
                  >
                    <div style={{ minWidth: 0 }}>
                      <div className="strong">{s.className}</div>
                      <div className="small muted">{hm(s.startTime)} – {hm(s.endTime)} · {s.roomName} · HLV {s.coachName}</div>
                    </div>
                    <div className="stack" style={{ ['--gap' as string]: '4px', alignItems: 'flex-end' }}>
                      <span className="mono strong small">{s.enrolledCount}/{s.maxCapacity}</span>
                      <Badge tone={s.status === 'SCHEDULED' ? 'info' : s.status === 'ONGOING' ? 'warn' : s.status === 'CANCELLED' ? 'danger' : 'neutral'}>
                        {s.status === 'SCHEDULED' ? 'Sắp diễn ra' : s.status === 'ONGOING' ? 'Đang diễn ra' : s.status === 'CANCELLED' ? 'Đã huỷ' : 'Đã kết thúc'}
                      </Badge>
                    </div>
                  </button>
                );
              })}
            </div>
          )}
      </section>

      {/* CỘT PHẢI: ĐIỂM DANH HỌC VIÊN CỦA BUỔI */}
      <aside className="side card stack" style={{ ['--gap' as string]: '14px' }} aria-label="Điểm danh học viên của buổi">
        {!selected ? (
          <Empty title="Chưa chọn buổi lớp"><span className="small muted">Chọn một buổi ở cột bên trái để điểm danh học viên.</span></Empty>
        ) : (
          <>
            <div className="row-between">
              <h2 className="card-title" style={{ fontSize: 16 }}>{selected.className}</h2>
              <span className="small muted">{hm(selected.startTime)} – {hm(selected.endTime)}</span>
            </div>
            <div className="row small" style={{ ['--gap' as string]: '8px', flexWrap: 'wrap' }}>
              <Badge tone="neutral">{active.length} học viên</Badge>
              <Badge tone="success">Có mặt: {attended}</Badge>
              <Badge tone="info">Chưa điểm danh: {Math.max(0, active.length - attended)}</Badge>
            </div>

            {roster.isLoading ? <SkeletonRows rows={4} />
              : roster.isError ? <ErrorBox error={roster.error} onRetry={() => roster.refetch()} />
              : !items.length ? <Empty title="Buổi này chưa có học viên đăng ký" />
              : (
                <div className="stack" style={{ ['--gap' as string]: '8px', maxHeight: 560, overflowY: 'auto' }}>
                  {items.map((b) => {
                    const done = b.status === 'ATTENDED' || b.status === 'NO_SHOW' || b.status === 'CANCELLED';
                    return (
                      <div key={b.bookingId} className="stack" style={{ padding: 10, borderRadius: 10, border: '1px solid var(--line-soft)', ['--gap' as string]: '8px' }}>
                        <div className="row-between" style={{ flexWrap: 'nowrap' }}>
                          <div style={{ minWidth: 0 }}>
                            <span className="strong">{b.memberName}</span>
                            {b.memberCode && <span className="mono muted small" style={{ marginLeft: 8 }}>#{b.memberCode}</span>}
                            <div className="small muted">{b.memberPhone}</div>
                          </div>
                          <StatusBadge map={bookingStatus} value={b.status} />
                        </div>
                        {!done && (
                          <div className="segmented" role="group" aria-label={`Điểm danh ${b.memberName}`}>
                            <button type="button" disabled={busyBookingId === b.bookingId} onClick={() => mark.mutate({ bookingId: b.bookingId, action: 'present' })}>
                              {busyBookingId === b.bookingId ? <Spinner /> : <UserCheck size={14} style={{ verticalAlign: -2 }} />} Có mặt
                            </button>
                            <button type="button" disabled={busyBookingId === b.bookingId} onClick={() => mark.mutate({ bookingId: b.bookingId, action: 'absent' })}>
                              <UserX size={14} style={{ verticalAlign: -2 }} /> Vắng
                            </button>
                          </div>
                        )}
                      </div>
                    );
                  })}
                </div>
              )}
          </>
        )}
      </aside>
    </div>
  );
}

/* ── TAB 1: ĐIỂM DANH HUẤN LUYỆN VIÊN THEO BUỔI DẠY ─────────────────────── */
function CoachAttendanceSection() {
  const qc = useQueryClient();
  const toast = useToast();
  const now = useNow();

  const todayStr = toDateOnly(new Date());
  const [date, setDate] = useState(todayStr);
  const [keyword, setKeyword] = useState('');
  const debouncedKw = useDebounced(keyword.trim(), 250);
  const [notes, setNotes] = useState<Record<number, string>>({});

  const list = useQuery({
    queryKey: ['coach-attendances', date, debouncedKw],
    queryFn: () => coachAttendancesApi.byDate({ date, keyword: debouncedKw || undefined }),
    refetchInterval: 20_000,
  });

  // Hộp xác nhận: "Có mặt" khi đã quá giờ (nhập giờ đến thực tế) và "Vắng" (có huỷ buổi không).
  const [presentFor, setPresentFor] = useState<{ item: CoachAttendanceItem; note?: string }>();
  const [arrivedAt, setArrivedAt] = useState('');
  const [absentFor, setAbsentFor] = useState<{ item: CoachAttendanceItem; note?: string }>();
  const [cancelSession, setCancelSession] = useState(true);

  const mark = useMutation({
    mutationFn: ({ sessionId, action, note, arrived, cancel }: {
      sessionId: number; action: 'present' | 'absent'; note?: string; arrived?: string; cancel?: boolean;
    }) =>
      action === 'present'
        ? coachAttendancesApi.markPresent(sessionId, note, arrived)
        : coachAttendancesApi.markAbsent(sessionId, note, cancel),
    onSuccess: (updated, { action, cancel }) => {
      setPresentFor(undefined);
      setAbsentFor(undefined);
      if (action === 'absent') {
        toast(cancel
          ? `Đã ghi HLV ${updated.coachName} vắng, huỷ buổi ${updated.className} và hoàn lượt cho hội viên.`
          : `Đã đánh dấu HLV ${updated.coachName} vắng buổi ${updated.className}.`);
        if (cancel) {
          qc.invalidateQueries({ queryKey: ['sessions'] });
          qc.invalidateQueries({ queryKey: ['session-roster'] });
        }
      } else if (updated.status === 'LATE') {
        toast(`Đã điểm danh HLV ${updated.coachName} (đi muộn ${updated.lateMinutes ?? 0} phút).`);
      } else {
        toast(`Đã điểm danh HLV ${updated.coachName} có mặt.`);
      }
      qc.invalidateQueries({ queryKey: ['coach-attendances'] });
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const busySessionId = mark.isPending ? mark.variables?.sessionId : undefined;
  const data = list.data;
  const selectedDateObj = parseDateOnly(date);

  const shiftDate = (delta: number) => {
    setDate(toDateOnly(addDays(selectedDateObj, delta)));
  };

  /** "HH:mm" (giờ VN) của ngày buổi dạy ⇒ ISO để gửi API. */
  const arrivalIso = (item: CoachAttendanceItem, time: string) => {
    const day = new Date(item.startTime);
    const [h, m] = time.split(':').map(Number);
    const vn = new Date(day.getTime() + 7 * 3600_000);          // ngày theo giờ VN
    const utc = Date.UTC(vn.getUTCFullYear(), vn.getUTCMonth(), vn.getUTCDate(), h - 7, m);
    return new Date(utc).toISOString();
  };

  const coachDialogs = (
    <>
      <Dialog
        open={!!presentFor}
        onClose={() => setPresentFor(undefined)}
        title="Điểm danh HLV có mặt"
        actions={<>
          <button type="button" className="btn btn-ghost" onClick={() => setPresentFor(undefined)}>Huỷ</button>
          <button
            type="button"
            className="btn btn-primary"
            disabled={mark.isPending || !/^\d{2}:\d{2}$/.test(arrivedAt)}
            onClick={() => presentFor && mark.mutate({
              sessionId: presentFor.item.sessionId, action: 'present', note: presentFor.note,
              arrived: arrivalIso(presentFor.item, arrivedAt),
            })}
          >
            {mark.isPending ? <Spinner /> : null} Xác nhận
          </button>
        </>}
      >
        {presentFor && (
          <div className="stack" style={{ ['--gap' as string]: '10px' }}>
            <p className="small muted" style={{ margin: 0 }}>
              Buổi {presentFor.item.className} bắt đầu lúc {hm(presentFor.item.startTime)}. Nhập giờ HLV {presentFor.item.coachName} đến
              thực tế — đến sau {hm(new Date(new Date(presentFor.item.startTime).getTime() + 5 * 60_000).toISOString())} sẽ tính là đi muộn.
            </p>
            <label className="field">
              <span className="label">Giờ đến</span>
              <input className="input" type="time" value={arrivedAt} onChange={(e) => setArrivedAt(e.target.value)} />
            </label>
          </div>
        )}
      </Dialog>

      <Dialog
        open={!!absentFor}
        onClose={() => setAbsentFor(undefined)}
        title="Đánh dấu HLV vắng"
        actions={<>
          <button type="button" className="btn btn-ghost" onClick={() => setAbsentFor(undefined)}>Huỷ</button>
          <button
            type="button"
            className="btn btn-danger"
            disabled={mark.isPending}
            onClick={() => absentFor && mark.mutate({
              sessionId: absentFor.item.sessionId, action: 'absent', note: absentFor.note, cancel: cancelSession,
            })}
          >
            {mark.isPending ? <Spinner /> : null} {cancelSession ? 'Ghi vắng & huỷ buổi' : 'Ghi vắng'}
          </button>
        </>}
      >
        {absentFor && (
          <div className="stack" style={{ ['--gap' as string]: '10px' }}>
            <p className="small" style={{ margin: 0 }}>
              HLV <strong>{absentFor.item.coachName}</strong> vắng buổi <strong>{absentFor.item.className}</strong> ({hm(absentFor.item.startTime)} – {hm(absentFor.item.endTime)}).
            </p>
            <label className="row" style={{ ['--gap' as string]: '8px', alignItems: 'flex-start' }}>
              <input type="checkbox" checked={cancelSession} onChange={(e) => setCancelSession(e.target.checked)} style={{ marginTop: 3 }} />
              <span className="small">
                <strong>Không có HLV dạy thay — huỷ buổi học.</strong> Mọi hội viên đã đặt (kể cả đã bị đánh vắng) được hoàn lượt và nhận
                thông báo. Không thể hoàn tác.
              </span>
            </label>
            {!cancelSession && (
              <p className="small muted" style={{ margin: 0 }}>
                Chỉ ghi nhận HLV vắng; buổi học vẫn giữ nguyên (ví dụ đã có HLV khác dạy thay — nhớ đổi HLV cho buổi ở màn Lớp học).
              </p>
            )}
          </div>
        )}
      </Dialog>
    </>
  );

  return (
    <div className="stack" style={{ ['--gap' as string]: '20px' }}>
      {coachDialogs}
      {/* Bộ lọc ngày & tìm kiếm + thống kê nhanh */}
      <section className="card stack" style={{ ['--gap' as string]: '16px' }} aria-label="Bộ lọc điểm danh HLV">
        <div className="row-between" style={{ ['--gap' as string]: '12px' }}>
          <div className="row" style={{ ['--gap' as string]: '8px' }}>
            <button type="button" className="icon-btn" aria-label="Ngày trước" onClick={() => shiftDate(-1)}>
              <ChevronLeft size={18} />
            </button>
            <input
              type="date"
              className="input"
              aria-label="Chọn ngày điểm danh HLV"
              style={{ width: 170 }}
              value={date}
              onChange={(e) => e.target.value && setDate(e.target.value)}
            />
            <button type="button" className="icon-btn" aria-label="Ngày sau" onClick={() => shiftDate(1)}>
              <ChevronRight size={18} />
            </button>
            {date !== todayStr && (
              <button type="button" className="btn btn-sm btn-ghost" onClick={() => setDate(todayStr)}>
                Hôm nay
              </button>
            )}
            <span className="small muted" style={{ marginLeft: 4 }}>
              {dowLong(selectedDateObj)} · {dmy(selectedDateObj)}
            </span>
          </div>

          <div style={{ position: 'relative', flex: '1 1 260px', maxWidth: 380 }}>
            <Search size={16} aria-hidden="true" style={{ position: 'absolute', left: 12, top: 15, color: 'var(--muted)' }} />
            <input
              className="input"
              style={{ paddingLeft: 34 }}
              placeholder="Tìm tên HLV, SĐT hoặc lớp dạy…"
              value={keyword}
              onChange={(e) => setKeyword(e.target.value)}
            />
          </div>
        </div>

        {data && (
          <div className="row" style={{ ['--gap' as string]: '8px' }} aria-live="polite">
            <Badge tone="neutral">Tổng buổi dạy: {data.total}</Badge>
            <Badge tone="success">Đúng giờ: {data.present}</Badge>
            <Badge tone="warn">Đi muộn: {data.late}</Badge>
            <Badge tone="danger">Vắng: {data.absent}</Badge>
            <Badge tone="info">Chưa điểm danh: {data.pending}</Badge>
          </div>
        )}
      </section>

      {/* Danh sách các buổi dạy của HLV trong ngày */}
      <section className="card card-tight" aria-label="Danh sách buổi dạy cần điểm danh HLV">
        {list.isLoading ? (
          <div style={{ padding: 16 }}><SkeletonRows rows={4} /></div>
        ) : list.isError ? (
          <div style={{ padding: 16 }}><ErrorBox error={list.error} onRetry={() => list.refetch()} /></div>
        ) : !data?.items.length ? (
          <Empty title="Không có buổi dạy nào trong ngày này">
            <span className="small muted">Chọn ngày khác hoặc xoá từ khoá tìm kiếm để xem lịch dạy của HLV.</span>
          </Empty>
        ) : (
          <div className="table-wrap">
            <table className="table">
              <thead>
                <tr>
                  <th>Khung giờ</th>
                  <th>Huấn luyện viên</th>
                  <th>Lớp &amp; Phòng</th>
                  <th>Trạng thái</th>
                  <th>Ghi chú</th>
                  <th className="right">Điểm danh HLV</th>
                </tr>
              </thead>
              <tbody>
                {data.items.map((item) => (
                  <CoachAttendanceRow
                    key={item.sessionId}
                    item={item}
                    now={now}
                    busy={busySessionId === item.sessionId}
                    noteDraft={notes[item.sessionId] ?? item.note ?? ''}
                    onNoteChange={(val) => setNotes((prev) => ({ ...prev, [item.sessionId]: val }))}
                    onMark={(action, note) => {
                      if (action === 'absent') {
                        setCancelSession(true);
                        setAbsentFor({ item, note });
                      } else if (Date.now() > new Date(item.startTime).getTime() + 5 * 60_000) {
                        // Đã quá giờ ⇒ có thể đang nhập bù: hỏi giờ HLV đến thực tế để tính muộn cho đúng.
                        setArrivedAt(hm(new Date().toISOString()));
                        setPresentFor({ item, note });
                      } else {
                        mark.mutate({ sessionId: item.sessionId, action, note });
                      }
                    }}
                    onEarlyClick={(msg) => toast(msg, 'error')}
                  />
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>
    </div>
  );
}

function CoachAttendanceRow({
  item,
  now,
  busy,
  noteDraft,
  onNoteChange,
  onMark,
  onEarlyClick,
}: {
  item: CoachAttendanceItem;
  now: number;
  busy: boolean;
  noteDraft: string;
  onNoteChange: (v: string) => void;
  onMark: (action: 'present' | 'absent', note?: string) => void;
  onEarlyClick: (message: string) => void;
}) {
  const win = attendanceWindow(item.startTime, item.endTime, now);
  const isPresentOrLate = item.status === 'PRESENT' || item.status === 'LATE';
  const isAbsent = item.status === 'ABSENT';

  return (
    <tr>
      <td className="nowrap">
        <div className="strong mono">{hm(item.startTime)} – {hm(item.endTime)}</div>
        <div className="small muted">
          {win.closed
            ? 'Đã khoá sổ'
            : !win.canCheckIn
              ? `Mở lúc ${hm(win.opensAt)}`
              : !win.canNoShow
                ? 'Đang mở điểm danh'
                : 'Đang diễn ra / đã dạy'}
        </div>
      </td>
      <td>
        <div className="row" style={{ ['--gap' as string]: '10px', flexWrap: 'nowrap' }}>
          <span className="avatar avatar-soft" style={{ width: 34, height: 34, fontSize: 12 }}>
            {initials(item.coachName)}
          </span>
          <div style={{ minWidth: 0 }}>
            <div className="strong">{item.coachName}</div>
            {item.coachPhone && (
              <div className="small muted">
                <Phone size={12} aria-hidden="true" style={{ verticalAlign: -1, marginRight: 4 }} />
                {item.coachPhone}
              </div>
            )}
          </div>
        </div>
      </td>
      <td>
        <div className="strong">{item.className}</div>
        <div className="small muted">
          <MapPin size={12} aria-hidden="true" style={{ verticalAlign: -1, marginRight: 4 }} />
          {item.roomName}
        </div>
      </td>
      <td>
        {item.status ? (
          <div className="stack" style={{ ['--gap' as string]: '4px' }}>
            <div>
              <StatusBadge map={coachAttendanceBadge} value={item.status} />
              {item.status === 'LATE' && item.lateMinutes != null && (
                <span className="small strong" style={{ color: 'var(--warn)', marginLeft: 6 }}>
                  +{item.lateMinutes} phút
                </span>
              )}
            </div>
            <div className="small muted">
              {item.checkedInAt ? `Lúc ${hm(item.checkedInAt)}` : ' Đã báo vắng'}
              {item.recordedByName ? ` · bởi ${item.recordedByName}` : ''}
            </div>
          </div>
        ) : (
          <Badge tone="info">Chưa điểm danh</Badge>
        )}
      </td>
      <td style={{ minWidth: 180 }}>
        <input
          className="input"
          style={{ height: 36, fontSize: 13, padding: '0 10px' }}
          placeholder="Ghi chú (tuỳ chọn)…"
          disabled={win.closed || busy}
          value={noteDraft}
          onChange={(e) => onNoteChange(e.target.value)}
        />
      </td>
      <td className="right nowrap">
        {item.sessionStatus === 'CANCELLED' ? (
          <Badge tone="danger">Buổi đã huỷ</Badge>
        ) : win.closed ? (
          <span className="small muted">Khoá sổ (24h)</span>
        ) : (
          <div className="segmented" role="group" aria-label={`Điểm danh HLV ${item.coachName}`}>
            <button
              type="button"
              aria-pressed={isPresentOrLate}
              aria-disabled={!win.canCheckIn || busy}
              disabled={busy}
              title={!win.canCheckIn ? `Mở điểm danh từ ${hm(win.opensAt)} (30 phút trước giờ dạy)` : 'Điểm danh HLV có mặt (tự tính đi muộn nếu quá 5 phút)'}
              onClick={() => {
                if (!win.canCheckIn) {
                  onEarlyClick(`Chưa tới giờ điểm danh HLV ${item.coachName}. Khung điểm danh mở lúc ${hm(win.opensAt)} (30 phút trước giờ dạy ${hm(item.startTime)}).`);
                  return;
                }
                onMark('present', noteDraft.trim() || undefined);
              }}
            >
              {busy ? <Spinner /> : <UserCheck size={15} aria-hidden="true" style={{ verticalAlign: -3 }} />} Có mặt
            </button>
            <button
              type="button"
              aria-pressed={isAbsent}
              aria-disabled={!win.canNoShow || busy}
              disabled={busy}
              title={!win.canNoShow ? `Chỉ đánh dấu HLV vắng sau khi buổi dạy bắt đầu (${hm(item.startTime)})` : 'Đánh dấu HLV vắng mặt'}
              onClick={() => {
                if (!win.canNoShow) {
                  onEarlyClick(`Chỉ đánh dấu HLV ${item.coachName} vắng mặt sau khi buổi dạy bắt đầu (${hm(item.startTime)}).`);
                  return;
                }
                onMark('absent', noteDraft.trim() || undefined);
              }}
            >
              <UserX size={15} aria-hidden="true" style={{ verticalAlign: -3 }} /> Vắng
            </button>
          </div>
        )}
      </td>
    </tr>
  );
}

/* ── TAB 2: CHECK-IN THẺ HỘI VIÊN VÀO CỔNG (KHÔNG ĐIỂM DANH LỚP HỌC) ──────── */
function MemberGateCheckinSection() {
  const qc = useQueryClient();
  const toast = useToast();
  const searchRef = useRef<HTMLInputElement>(null);

  const [selectedUser, setSelectedUser] = useState<UserResponse>();
  const [note, setNote] = useState('');
  const [todayFilter, setTodayFilter] = useState('');
  const debouncedFilter = useDebounced(todayFilter.trim(), 250);

  const lookupKey = selectedUser
    ? (selectedUser.memberProfile?.memberCode || String(selectedUser.userId))
    : undefined;

  const lookup = useQuery({
    queryKey: ['checkin-lookup', selectedUser?.userId],
    queryFn: () => checkinsApi.lookup(lookupKey!),
    enabled: !!lookupKey,
  });

  const directScan = useMutation({
    mutationFn: (rawIdentifier: string) => checkinsApi.lookup(rawIdentifier),
    onSuccess: (res) => {
      setSelectedUser(res.member);
      qc.setQueryData(['checkin-lookup', res.member.userId], res);
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const todayList = useQuery({
    queryKey: ['checkins-today', debouncedFilter],
    queryFn: () => checkinsApi.today({ keyword: debouncedFilter || undefined, pageSize: 40 }),
    refetchInterval: 20_000,
  });

  const clearSelection = () => {
    setSelectedUser(undefined);
    setNote('');
    setTimeout(() => searchRef.current?.focus(), 50);
  };

  const doCheckin = useMutation({
    mutationFn: () => checkinsApi.create({
      memberId: selectedUser!.userId,
      note: note.trim() || undefined,
    }),
    onSuccess: (res) => {
      toast(
        res.warningMessage
          ? `Đã check-in thẻ ${res.memberName} (${res.warningMessage})`
          : `Check-in vào cổng thành công: ${res.memberName}`,
      );
      qc.invalidateQueries({ queryKey: ['checkins-today'] });
      qc.invalidateQueries({ queryKey: ['checkin-lookup'] });
      clearSelection();
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const doUnfreeze = useMutation({
    mutationFn: (subscriptionId: number) => membershipApi.unfreeze(subscriptionId),
    onSuccess: () => {
      toast('Đã mở lại gói tập bảo lưu. Có thể thực hiện check-in ngay!');
      qc.invalidateQueries({ queryKey: ['checkin-lookup'] });
      qc.invalidateQueries({ queryKey: ['member-subs'] });
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const doCheckout = useMutation({
    mutationFn: (id: number) => checkinsApi.checkout(id),
    onSuccess: (r) => {
      toast(`Đã ghi nhận giờ ra về cho ${r.memberName}`);
      qc.invalidateQueries({ queryKey: ['checkins-today'] });
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const info = lookup.data;
  const sub = info?.currentSubscription;

  return (
    <div className="split">
      {/* CỘT TRÁI: QUÉT & XÁC THỰC THẺ HỘI VIÊN */}
      <section className="main card stack" style={{ ['--gap' as string]: '24px' }} aria-label="Kiểm tra thẻ hội viên vào cổng">
        <div className="row-between">
          <span className="label">
            <QrCode size={15} style={{ verticalAlign: -2, marginRight: 8 }} />
            1. Tìm / Quét mã thẻ hội viên
          </span>
          <div className="row" style={{ ['--gap' as string]: '8px' }}>
            <span className="badge badge-lime">Vào cổng hôm nay: {todayList.data?.totalToday ?? 0}</span>
            {(todayList.data?.warningCount ?? 0) > 0 && (
              <span className="badge badge-warn">Sắp hết hạn: {todayList.data?.warningCount}</span>
            )}
          </div>
        </div>

        <div className="field">
          {!selectedUser ? (
            <MemberAutocomplete
              inputRef={searchRef}
              autoFocus
              onPick={(u) => setSelectedUser(u)}
              onSubmitRaw={(raw) => directScan.mutate(raw)}
            />
          ) : (
            <div className="row" style={{ padding: '12px 16px', borderRadius: 12, background: 'var(--surface-2)', ['--gap' as string]: '12px', flexWrap: 'nowrap' }}>
              <span className="avatar avatar-soft">{initials(selectedUser.fullName)}</span>
              <div style={{ flex: 1, minWidth: 0 }}>
                <div className="strong">
                  {selectedUser.fullName}
                  {selectedUser.memberProfile?.memberCode && (
                    <span className="mono muted small" style={{ marginLeft: 8 }}>#{selectedUser.memberProfile.memberCode}</span>
                  )}
                </div>
                <div className="small muted">{selectedUser.phone}{selectedUser.email ? ` · ${selectedUser.email}` : ''}</div>
              </div>
              <button type="button" className="icon-btn" aria-label="Chọn hội viên khác" onClick={clearSelection}>
                <X size={18} />
              </button>
            </div>
          )}
        </div>

        {(directScan.isPending || (selectedUser && lookup.isLoading)) && <SkeletonRows rows={3} />}
        {selectedUser && lookup.isError && <ErrorBox error={lookup.error} onRetry={() => lookup.refetch()} />}

        {info && (
          <>
            {/* KẾT QUẢ KIỂM ĐỊNH GÓI TẬP TỰ ĐỘNG */}
            <div
              className={`alert ${
                info.evaluationStatus === 'ALLOWED'
                  ? 'alert-info'
                  : info.evaluationStatus === 'WARNING'
                    ? 'alert-warn'
                    : 'alert-danger'
              }`}
              style={{ alignItems: 'flex-start' }}
            >
              {info.evaluationStatus === 'ALLOWED' && <CheckCircle2 size={20} style={{ flex: 'none', marginTop: 2 }} />}
              {info.evaluationStatus === 'WARNING' && <AlertTriangle size={20} style={{ flex: 'none', marginTop: 2 }} />}
              {info.evaluationStatus === 'DENIED' && <ShieldAlert size={20} style={{ flex: 'none', marginTop: 2 }} />}
              <div className="stack" style={{ flex: 1, ['--gap' as string]: '8px' }}>
                <div className="strong">{info.evaluationMessage}</div>
                {sub && (
                  <div className="row small" style={{ ['--gap' as string]: '12px' }}>
                    <StatusBadge map={subscriptionStatus} value={sub.status} />
                    <span>Gói: <strong>{sub.planName}</strong></span>
                    <span>Hạn: <strong>{dmy(sub.startDate)} – {dmy(sub.endDate)}</strong></span>
                    <span>
                      Buổi còn lại:{' '}
                      <strong>{sub.remainingClasses == null ? 'Không giới hạn' : `${sub.remainingClasses} buổi`}</strong>
                    </span>
                  </div>
                )}
                {!info.canCheckin && (
                  <div className="row" style={{ ['--gap' as string]: '8px', marginTop: 4 }}>
                    {sub?.status === 'FROZEN' && (
                      <button
                        type="button"
                        className="btn btn-sm btn-primary"
                        disabled={doUnfreeze.isPending}
                        onClick={() => doUnfreeze.mutate(sub.subscriptionId)}
                      >
                        {doUnfreeze.isPending ? <Spinner /> : <Unlock size={15} />} Mở bảo lưu gói ngay
                      </button>
                    )}
                    <Link to="/desk" state={{ member: info.member }} className="btn btn-sm btn-outline">
                      Sang quầy Thu tiền / Gia hạn gói
                    </Link>
                  </div>
                )}
              </div>
            </div>

            {/* THÔNG TIN LỊCH HỌC ĐÃ ĐẶT HÔM NAY (CHỈ XEM ĐỂ HƯỚNG DẪN PHÒNG — HLV SẼ ĐIỂM DANH TẠI LỚP) */}
            {info.todayBookings.length > 0 && (
              <div className="field">
                <span className="label">
                  <Clock size={14} style={{ verticalAlign: -2, marginRight: 6 }} />
                  Lịch lớp hội viên đã đặt hôm nay <span className="muted small">(chỉ tra cứu phòng — HLV điểm danh tại lớp)</span>
                </span>
                <div className="stack" style={{ ['--gap' as string]: '8px' }}>
                  {info.todayBookings.map((b) => (
                    <div
                      key={b.bookingId}
                      className="row-between"
                      style={{
                        padding: '10px 14px',
                        borderRadius: 10,
                        border: '1px solid var(--line)',
                        background: 'var(--surface-2)',
                      }}
                    >
                      <div>
                        <div className="strong">{b.className} · {hm(b.startTime)} – {hm(b.endTime)}</div>
                        <div className="small muted">{b.roomName} · HLV {b.coachName}</div>
                      </div>
                      <StatusBadge map={bookingStatus} value={b.status} />
                    </div>
                  ))}
                </div>
              </div>
            )}

            <div className="field">
              <label className="label" htmlFor="checkin-note">Ghi chú quầy (không bắt buộc)</label>
              <input
                id="checkin-note"
                className="input"
                placeholder="VD: Mượn khăn tập, tủ đồ #12…"
                value={note}
                onChange={(e) => setNote(e.target.value)}
              />
            </div>

            <div className="row-between" style={{ padding: 16, borderRadius: 12, background: 'var(--forest)', color: '#f4f5f1' }}>
              <div>
                <div className="small" style={{ color: 'var(--forest-muted)' }}>Trạng thái kiểm tra thẻ</div>
                <div style={{ fontSize: 18, fontWeight: 700, color: info.canCheckin ? 'var(--lime)' : '#ffb4a9' }}>
                  {info.canCheckin ? 'Đủ điều kiện vào trung tâm' : 'Bị chặn Check-in'}
                </div>
              </div>
              <button
                type="button"
                className="btn btn-lime btn-lg"
                disabled={!info.canCheckin || doCheckin.isPending}
                onClick={() => doCheckin.mutate()}
              >
                {doCheckin.isPending && <Spinner />} Xác nhận vào cổng
              </button>
            </div>
          </>
        )}
      </section>

      {/* CỘT PHẢI: DANH SÁCH ĐÃ VÀO CỔNG TRONG NGÀY */}
      <aside className="side card stack" style={{ ['--gap' as string]: '16px' }} aria-labelledby="today-checkin-title">
        <div className="row-between">
          <h2 id="today-checkin-title" className="card-title">Lượt vào cổng hôm nay</h2>
          <span className="small muted">{todayList.data ? dmy(todayList.data.date) : '—'}</span>
        </div>

        <div style={{ position: 'relative' }}>
          <Search size={16} aria-hidden="true" style={{ position: 'absolute', left: 12, top: 14, color: 'var(--muted)' }} />
          <input
            className="input"
            style={{ paddingLeft: 32 }}
            placeholder="Lọc tên / SĐT / mã HV…"
            value={todayFilter}
            onChange={(e) => setTodayFilter(e.target.value)}
          />
        </div>

        {todayList.isLoading ? <SkeletonRows rows={4} />
          : todayList.isError ? <ErrorBox error={todayList.error} onRetry={() => todayList.refetch()} />
          : !todayList.data?.checkins.items.length ? (
            <Empty title="Chưa có lượt check-in cổng nào hôm nay" />
          ) : (
            <div className="stack" style={{ ['--gap' as string]: '12px', maxHeight: 560, overflowY: 'auto' }}>
              {todayList.data.checkins.items.map((c) => (
                <div
                  key={c.checkinId}
                  className="stack"
                  style={{ padding: 12, borderRadius: 12, border: '1px solid var(--line-soft)', ['--gap' as string]: '8px' }}
                >
                  <div className="row-between" style={{ flexWrap: 'nowrap' }}>
                    <div style={{ minWidth: 0 }}>
                      <span className="strong">{c.memberName}</span>
                      {c.memberCode && <span className="mono muted small" style={{ marginLeft: 8 }}>#{c.memberCode}</span>}
                    </div>
                    <span className="mono small strong">{hm(c.checkedInAt)}</span>
                  </div>
                  <div className="small muted">
                    {c.memberPhone}
                    {c.planName ? ` · ${c.planName}` : ''}
                  </div>
                  {c.warningMessage && (
                    <div className="small" style={{ color: 'var(--warn)', fontWeight: 700 }}>{c.warningMessage}</div>
                  )}
                  <div className="row-between">
                    <span className="small muted">
                      {c.checkedOutAt ? `Ra về lúc ${hm(c.checkedOutAt)}` : `Lễ tân: ${c.checkedInByName}`}
                    </span>
                    {!c.checkedOutAt && (
                      <button
                        type="button"
                        className="btn btn-sm btn-ghost"
                        disabled={doCheckout.isPending}
                        onClick={() => doCheckout.mutate(c.checkinId)}
                      >
                        <LogOut size={14} /> Ra về
                      </button>
                    )}
                  </div>
                </div>
              ))}
            </div>
          )}
      </aside>
    </div>
  );
}