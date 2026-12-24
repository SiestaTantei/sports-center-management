import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Ban, CalendarPlus, ChevronLeft, ChevronRight, Pencil, Plus, Search, Trash2, UserCog, Users } from 'lucide-react';
import { catalogApi } from '../../api/endpoints';
import { errorMessage } from '../../api/client';
import type { ClassItem, ClassSession } from '../../api/types';
import { addDays, dmy, dow, hm, levelLabel, sessionStatus, startOfWeek, toDateOnly } from '../../lib/format';
import { Dialog, Empty, ErrorBox, SkeletonRows, Spinner, StatusBadge, useDebounced, useToast } from '../../components/ui';
import { PageHeader } from '../../components/kit';
import { AttendanceRoster } from '../../components/AttendanceRoster';
import { ClassFormDialog } from './classes/ClassFormDialog';
import { ScheduleDialog } from './classes/ScheduleDialog';
import { ChangeCoachDialog } from './classes/ChangeCoachDialog';
import { EditSessionDialog } from './classes/EditSessionDialog';

export default function ClassesPage() {
  const [keyword, setKeyword] = useState('');
  const [sportId, setSportId] = useState<number>();
  const [status, setStatus] = useState('ACTIVE');
  const kw = useDebounced(keyword.trim(), 300);
  const [cancelling, setCancelling] = useState<ClassSession>();
  const [roster, setRoster] = useState<ClassSession>();
  const [changingCoach, setChangingCoach] = useState<ClassSession>();
  const [editing, setEditing] = useState<ClassSession>();
  const [classForm, setClassForm] = useState<{ editing?: ClassItem }>();
  const [schedule, setSchedule] = useState<{ classId?: number }>();
  const [deleting, setDeleting] = useState<ClassItem>();
  const [weekOffset, setWeekOffset] = useState(0);

  const sports = useQuery({ queryKey: ['sports'], queryFn: catalogApi.sports, staleTime: 10 * 60_000 });
  const classes = useQuery({
    queryKey: ['classes', kw, sportId, status],
    queryFn: () => catalogApi.classes({ keyword: kw || undefined, sportId, status: status || undefined }),
    placeholderData: (p) => p,
  });
  const weekStart = addDays(startOfWeek(new Date()), weekOffset * 7);
  const sessions = useQuery({
    queryKey: ['sessions', 'admin', toDateOnly(weekStart)],
    queryFn: () => catalogApi.sessions({ fromDate: weekStart.toISOString(), toDate: addDays(weekStart, 7).toISOString() }),
    placeholderData: (p) => p,
  });
  const weekLabel = weekOffset === 0 ? 'Tuần này' : weekOffset === 1 ? 'Tuần sau' : weekOffset === -1 ? 'Tuần trước' : `${dmy(weekStart).slice(0, 5)}`;

  return (
    <main className="page">
      <PageHeader
        title={<>Lớp học &amp; lịch</>}
        description={<>{classes.data ? `${classes.data.pagination.totalCount} lớp` : '…'} · hệ thống tự chặn trùng phòng và trùng HLV khi xếp buổi.</>}
        actions={<div className="row" style={{ ['--gap' as string]: '8px' }}>
          <button type="button" className="btn btn-outline" onClick={() => setSchedule({})}>
            <CalendarPlus size={18} aria-hidden="true" /> Xếp lịch
          </button>
          <button type="button" className="btn btn-primary" onClick={() => setClassForm({})}>
            <Plus size={18} aria-hidden="true" /> Tạo lớp
          </button>
        </div>}
      />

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
        {classes.isLoading ? <div style={{ padding: 16 }}><SkeletonRows /></div>
          : classes.isError ? <div style={{ padding: 16 }}><ErrorBox error={classes.error} onRetry={() => classes.refetch()} /></div>
          : !classes.data?.items.length ? (
            <Empty title={kw || sportId ? 'Không có lớp phù hợp'
              : status === 'INACTIVE' ? 'Không có lớp nào tạm dừng'
              : status === 'ACTIVE' ? 'Chưa có lớp nào đang mở'
              : 'Chưa có lớp học nào'}>
              {!kw && status !== 'INACTIVE' && <button type="button" className="btn btn-sm btn-primary" onClick={() => setClassForm({})}><Plus size={14} aria-hidden="true" /> Tạo lớp</button>}
            </Empty>
          ) : (
            <div className="table-wrap">
              <table className="table">
                <thead><tr><th>Lớp</th><th>Bộ môn</th><th>HLV mặc định</th><th>Phòng</th><th>Trình độ</th><th>Lịch</th><th className="num">Sĩ số</th><th>Trạng thái</th><th /></tr></thead>
                <tbody>
                  {classes.data.items.map((c) => (
                    <tr key={c.classId}>
                      <td><div className="strong">{c.name}</div><div className="small muted">{c.code} · {c.durationMinutes} phút</div></td>
                      <td>{c.sportName}</td>
                      <td>{c.defaultCoachName ?? (
                        <button type="button" className="btn btn-sm btn-ghost" onClick={() => setClassForm({ editing: c })}>Phân công</button>
                      )}</td>
                      <td>{c.defaultRoomName ?? '—'}</td>
                      <td><span className="badge badge-neutral">{levelLabel[c.level] ?? c.level}</span></td>
                      <td className="nowrap">{c.schedulePattern ?? '—'}</td>
                      <td className="num">{c.defaultCapacity}</td>
                      <td>{c.status === 'ACTIVE' ? <span className="badge badge-success">Đang mở</span> : <span className="badge badge-neutral">Tạm dừng</span>}</td>
                      <td className="right nowrap">
                        {c.status === 'ACTIVE' && (
                          <button type="button" className="btn btn-sm btn-outline" style={{ marginRight: 8 }} onClick={() => setSchedule({ classId: c.classId })}>
                            <CalendarPlus size={14} aria-hidden="true" /> Xếp lịch
                          </button>
                        )}
                        <button type="button" className="icon-btn" aria-label={`Sửa lớp ${c.name}`} title="Sửa lớp" onClick={() => setClassForm({ editing: c })}>
                          <Pencil size={16} />
                        </button>
                        {c.status === 'INACTIVE' && (
                          c.hasSessions ? (
                            <span title="Lớp đã có buổi học nên chỉ tạm dừng, không xoá hẳn được (giữ lịch sử đặt chỗ, điểm danh)." style={{ marginLeft: 8, display: 'inline-block' }}>
                              <button type="button" className="icon-btn" disabled aria-label={`Không thể xoá lớp ${c.name} vì đã có buổi học`} style={{ pointerEvents: 'none', opacity: 0.4 }}>
                                <Trash2 size={16} />
                              </button>
                            </span>
                          ) : (
                            <button type="button" className="icon-btn" style={{ marginLeft: 8, color: 'var(--danger)' }} aria-label={`Xoá hẳn lớp ${c.name}`} title="Xoá hẳn lớp" onClick={() => setDeleting(c)}>
                              <Trash2 size={16} />
                            </button>
                          )
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
      </section>

      <section className="card card-tight" aria-labelledby="buoi">
        <div className="row-between" style={{ padding: '16px 16px 4px' }}>
          <h2 id="buoi" className="card-title">Buổi học · {weekLabel}</h2>
          <div className="row" style={{ ['--gap' as string]: '8px' }}>
            <button type="button" className="icon-btn" aria-label="Tuần trước" onClick={() => setWeekOffset((w) => w - 1)}><ChevronLeft size={18} /></button>
            <span className="small muted nowrap">{dmy(weekStart)} – {dmy(addDays(weekStart, 6))}</span>
            <button type="button" className="icon-btn" aria-label="Tuần sau" onClick={() => setWeekOffset((w) => w + 1)}><ChevronRight size={18} /></button>
            {weekOffset !== 0 && <button type="button" className="btn btn-sm btn-ghost" onClick={() => setWeekOffset(0)}>Hôm nay</button>}
          </div>
        </div>
        {sessions.isLoading ? <div style={{ padding: 16 }}><SkeletonRows /></div>
          : sessions.isError ? <div style={{ padding: 16 }}><ErrorBox error={sessions.error} /></div>
          : !sessions.data?.items.length ? (
            <Empty title="Chưa có buổi học nào trong tuần">
              <button type="button" className="btn btn-sm btn-primary" onClick={() => setSchedule({})}><CalendarPlus size={14} aria-hidden="true" /> Xếp lịch</button>
            </Empty>
          ) : (
            <div className="table-wrap">
              <table className="table">
                <thead><tr><th>Thời gian</th><th>Lớp</th><th>HLV</th><th>Phòng</th><th className="num">Đã đặt</th><th>Trạng thái</th><th>Ghi chú</th><th /></tr></thead>
                <tbody>
                  {[...sessions.data.items].sort((a, b) => a.startTime.localeCompare(b.startTime)).map((s) => (
                    <tr key={s.sessionId}>
                      <td className="strong nowrap">{dow(s.startTime)} {dmy(s.startTime).slice(0, 5)} · {hm(s.startTime)}</td>
                      <td>{s.className}</td>
                      <td>
                        {s.status === 'SCHEDULED' ? (
                          <button type="button" className="btn btn-sm btn-ghost" title="Đổi huấn luyện viên" onClick={() => setChangingCoach(s)}>
                            {s.coachName} <UserCog size={14} aria-hidden="true" />
                          </button>
                        ) : s.coachName}
                      </td>
                      <td>{s.roomName}</td>
                      <td className="num">{s.enrolledCount}/{s.maxCapacity}</td>
                      <td><StatusBadge map={sessionStatus} value={s.status} /></td>
                      <td className="muted">{s.notes}</td>
                      <td className="right nowrap">
                        <button type="button" className="btn btn-sm btn-ghost" style={{ marginRight: 8 }} onClick={() => setRoster(s)}>
                          <Users size={14} aria-hidden="true" /> Học viên
                        </button>
                        {s.status === 'SCHEDULED' && (
                          <>
                            <button type="button" className="btn btn-sm btn-outline" style={{ marginRight: 8 }} onClick={() => setEditing(s)}>
                              <Pencil size={14} aria-hidden="true" /> Sửa
                            </button>
                            <button type="button" className="btn btn-sm btn-danger" onClick={() => setCancelling(s)}><Ban size={14} aria-hidden="true" /> Huỷ buổi</button>
                          </>
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
      </section>

      <ClassFormDialog open={!!classForm} editing={classForm?.editing} onClose={() => setClassForm(undefined)}
        onSaved={(cls, scheduleNow) => { setClassForm(undefined); if (scheduleNow) setSchedule({ classId: cls.classId }); }} />
      <ScheduleDialog open={!!schedule} initialClassId={schedule?.classId} onClose={() => setSchedule(undefined)} />
      <ChangeCoachDialog session={changingCoach} onClose={() => setChangingCoach(undefined)} />
      <EditSessionDialog session={editing} onClose={() => setEditing(undefined)} />
      <CancelSessionDialog session={cancelling} onClose={() => setCancelling(undefined)} />
      <DeleteClassDialog cls={deleting} onClose={() => setDeleting(undefined)} />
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
      toast(session!.enrolledCount > 0
        ? `Đã huỷ buổi học, hoàn lượt và gửi thông báo cho ${session!.enrolledCount} học viên.`
        : 'Đã huỷ buổi học.');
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
            {session.enrolledCount > 0 ? ` ${session.enrolledCount} học viên đã đặt sẽ được hoàn lượt và nhận thông báo kèm lý do.` : ' Chưa có học viên đặt chỗ.'}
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

function DeleteClassDialog({ cls, onClose }: { cls?: ClassItem; onClose: () => void }) {
  const qc = useQueryClient();
  const toast = useToast();
  const m = useMutation({
    mutationFn: () => catalogApi.deleteClassPermanently(cls!.classId),
    onSuccess: () => {
      toast(`Đã xoá hẳn lớp ${cls!.name}.`);
      qc.invalidateQueries({ queryKey: ['classes'] });
      onClose();
    },
    onError: (e) => {
      toast(errorMessage(e), 'error');
      qc.invalidateQueries({ queryKey: ['classes'] });
      onClose();
    },
  });
  return (
    <Dialog open={!!cls} onClose={onClose} title={`Xoá hẳn lớp ${cls?.code ?? ''}?`}
      actions={<>
        <button type="button" className="btn btn-ghost" onClick={onClose}>Không xoá</button>
        <button type="button" className="btn btn-danger" disabled={m.isPending} onClick={() => m.mutate()}>
          {m.isPending && <Spinner />} Xoá vĩnh viễn
        </button>
      </>}>
      {cls && (
        <div className="alert alert-warn">
          Lớp <strong>{cls.name}</strong> ({cls.code}) chưa có buổi học nào và sẽ bị xoá vĩnh viễn, không thể khôi phục.
          Nếu chỉ muốn ngừng tạm thời, hãy giữ lớp ở trạng thái Tạm dừng.
        </div>
      )}
    </Dialog>
  );
}