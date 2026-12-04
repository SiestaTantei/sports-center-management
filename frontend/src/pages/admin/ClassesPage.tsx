import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Ban, Search, Users } from 'lucide-react';
import { catalogApi } from '../../api/endpoints';
import { errorMessage } from '../../api/client';
import type { ClassSession } from '../../api/types';
import { addDays, dmy, dow, hm, levelLabel, sessionStatus, startOfWeek, toDateOnly } from '../../lib/format';
import { Dialog, Empty, ErrorBox, SkeletonRows, Spinner, StatusBadge, useDebounced, useToast } from '../../components/ui';
import { AttendanceRoster } from '../../components/AttendanceRoster';

export default function ClassesPage() {
  const [keyword, setKeyword] = useState('');
  const [sportId, setSportId] = useState<number>();
  const [status, setStatus] = useState('ACTIVE');
  const kw = useDebounced(keyword.trim(), 300);
  const [cancelling, setCancelling] = useState<ClassSession>();
  const [roster, setRoster] = useState<ClassSession>();

  const sports = useQuery({ queryKey: ['sports'], queryFn: catalogApi.sports, staleTime: 10 * 60_000 });
  const classes = useQuery({
    queryKey: ['classes', kw, sportId, status],
    queryFn: () => catalogApi.classes({ keyword: kw || undefined, sportId, status: status || undefined }),
    placeholderData: (p) => p,
  });
  const weekStart = startOfWeek(new Date());
  const sessions = useQuery({
    queryKey: ['sessions', 'admin', toDateOnly(weekStart)],
    queryFn: () => catalogApi.sessions({ fromDate: weekStart.toISOString(), toDate: addDays(weekStart, 7).toISOString() }),
  });

  return (
    <main className="page">
      <div className="page-head">
        <div>
          <h1 className="page-title">Lớp học &amp; lịch</h1>
          <p className="page-sub">{classes.data ? `${classes.data.pagination.totalCount} lớp` : '…'} · hệ thống tự chặn trùng phòng và trùng HLV khi xếp buổi.</p>
        </div>
      </div>

      <div className="row">
        <div style={{ position: 'relative', flex: '1 1 260px' }}>
          <Search size={18} aria-hidden="true" style={{ position: 'absolute', left: 14, top: 14, color: 'var(--muted)' }} />
          <label htmlFor="kw" className="sr-only">Tìm lớp</label>
          <input id="kw" className="input" style={{ paddingLeft: 42 }} placeholder="Tìm theo tên hoặc mã lớp" value={keyword} onChange={(e) => setKeyword(e.target.value)} />
        </div>
        <label htmlFor="sp" className="sr-only">Bộ môn</label>
        <select id="sp" className="select" style={{ width: 'auto' }} value={sportId ?? ''} onChange={(e) => setSportId(e.target.value ? Number(e.target.value) : undefined)}>
          <option value="">Tất cả bộ môn</option>
          {sports.data?.map((s) => <option key={s.sportId} value={s.sportId}>{s.name}</option>)}
        </select>
        <div className="segmented" role="group" aria-label="Trạng thái lớp">
          {[['ACTIVE', 'Đang mở'], ['INACTIVE', 'Tạm dừng'], ['', 'Tất cả']].map(([v, l]) => (
            <button key={l} type="button" aria-pressed={status === v} onClick={() => setStatus(v)}>{l}</button>
          ))}
        </div>
      </div>

      <section className="card card-tight" aria-label="Danh sách lớp">
        {classes.isLoading ? <div style={{ padding: 14 }}><SkeletonRows /></div>
          : classes.isError ? <div style={{ padding: 14 }}><ErrorBox error={classes.error} onRetry={() => classes.refetch()} /></div>
          : !classes.data?.items.length ? <Empty title="Không có lớp phù hợp" />
          : (
            <div className="table-wrap">
              <table className="table" style={{ minWidth: 880 }}>
                <thead><tr><th>Lớp</th><th>Bộ môn</th><th>HLV mặc định</th><th>Phòng</th><th>Trình độ</th><th>Lịch</th><th className="num">Sĩ số</th><th>Trạng thái</th></tr></thead>
                <tbody>
                  {classes.data.items.map((c) => (
                    <tr key={c.classId}>
                      <td><div className="strong">{c.name}</div><div className="small muted">{c.code} · {c.durationMinutes} phút</div></td>
                      <td>{c.sportName}</td>
                      <td>{c.defaultCoachName ?? '—'}</td>
                      <td>{c.defaultRoomName ?? '—'}</td>
                      <td><span className="badge badge-neutral">{levelLabel[c.level] ?? c.level}</span></td>
                      <td className="nowrap">{c.schedulePattern ?? '—'}</td>
                      <td className="num">{c.defaultCapacity}</td>
                      <td>{c.status === 'ACTIVE' ? <span className="badge badge-success">Đang mở</span> : <span className="badge badge-neutral">Tạm dừng</span>}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
      </section>

      <section className="card card-tight" aria-labelledby="buoi">
        <div className="row-between" style={{ padding: '14px 14px 4px' }}>
          <h2 id="buoi" className="card-title">Buổi học tuần này</h2>
          <span className="small muted">{dmy(weekStart)} – {dmy(addDays(weekStart, 6))}</span>
        </div>
        {sessions.isLoading ? <div style={{ padding: 14 }}><SkeletonRows /></div>
          : sessions.isError ? <div style={{ padding: 14 }}><ErrorBox error={sessions.error} /></div>
          : !sessions.data?.items.length ? <Empty title="Chưa có buổi học nào tuần này" />
          : (
            <div className="table-wrap">
              <table className="table" style={{ minWidth: 860 }}>
                <thead><tr><th>Thời gian</th><th>Lớp</th><th>HLV</th><th>Phòng</th><th className="num">Đã đặt</th><th>Trạng thái</th><th>Ghi chú</th><th /></tr></thead>
                <tbody>
                  {[...sessions.data.items].sort((a, b) => a.startTime.localeCompare(b.startTime)).map((s) => (
                    <tr key={s.sessionId}>
                      <td className="strong nowrap">{dow(s.startTime)} {dmy(s.startTime).slice(0, 5)} · {hm(s.startTime)}</td>
                      <td>{s.className}</td>
                      <td>{s.coachName}</td>
                      <td>{s.roomName}</td>
                      <td className="num">{s.enrolledCount}/{s.maxCapacity}</td>
                      <td><StatusBadge map={sessionStatus} value={s.status} /></td>
                      <td className="muted">{s.notes}</td>
                      <td className="right nowrap">
                        <button type="button" className="btn btn-sm btn-ghost" style={{ marginRight: 6 }} onClick={() => setRoster(s)}>
                          <Users size={14} aria-hidden="true" /> Học viên
                        </button>
                        {s.status === 'SCHEDULED' && (
                          <button type="button" className="btn btn-sm btn-danger" onClick={() => setCancelling(s)}><Ban size={14} aria-hidden="true" /> Huỷ buổi</button>
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
      </section>

      <CancelSessionDialog session={cancelling} onClose={() => setCancelling(undefined)} />
      <AttendanceRoster session={roster} canCancel onClose={() => setRoster(undefined)} />
    </main>
  );
}

function CancelSessionDialog({ session, onClose }: { session?: ClassSession; onClose: () => void }) {
  const qc = useQueryClient();
  const toast = useToast();
  const [reason, setReason] = useState('');
  const m = useMutation({
    mutationFn: () => catalogApi.cancelSession(session!.sessionId, reason.trim()),
    onSuccess: () => {
      toast('Đã huỷ buổi học và hoàn lượt cho học viên đã đặt.');
      qc.invalidateQueries({ queryKey: ['sessions'] });
      setReason('');
      onClose();
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });
  return (
    <Dialog open={!!session} onClose={onClose} title="Huỷ buổi học"
      actions={<>
        <button type="button" className="btn btn-ghost" onClick={onClose}>Không huỷ</button>
        <button type="button" className="btn btn-primary" style={{ background: 'var(--danger)' }} disabled={!reason.trim() || m.isPending} onClick={() => m.mutate()}>
          {m.isPending && <Spinner />} Xác nhận huỷ buổi
        </button>
      </>}>
      {session && (
        <>
          <div className="alert alert-warn">
            {session.className} · {dow(session.startTime)} {dmy(session.startTime)} {hm(session.startTime)}.
            {session.enrolledCount > 0 ? ` ${session.enrolledCount} học viên đã đặt sẽ được hoàn lượt.` : ' Chưa có học viên đặt chỗ.'}
          </div>
          <div className="field">
            <label className="label" htmlFor="cancel-reason">Lý do (hiển thị cho học viên)</label>
            <input id="cancel-reason" className="input" autoFocus value={reason} onChange={(e) => setReason(e.target.value)} placeholder="VD: Bảo trì phòng tập" />
          </div>
        </>
      )}
    </Dialog>
  );
}
