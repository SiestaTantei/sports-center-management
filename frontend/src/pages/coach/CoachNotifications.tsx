import { useMemo, useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { BellRing, CheckCheck, Plus, UserSearch, Users } from 'lucide-react';
import { coachApi } from '../../api/endpoints';
import { errorMessage } from '../../api/client';
import { dmy, hm } from '../../lib/format';
import { MEMBER_SCHEDULE_PATH, relatedUrlForType } from '../../lib/paths';
import type { NotificationResponse } from '../../api/types';
import { Dialog, Empty, ErrorBox, Spinner, useToast } from '../../components/ui';
import { PageHeader } from '../../components/kit';

const typeLabel: Record<string, string> = {
  GENERAL: 'Thông báo',
  REMINDER: 'Lời nhắc',
  SCHEDULE_CHANGE: 'Lịch thay đổi',
};

export default function CoachNotifications() {
  const toast = useToast();
  const qc = useQueryClient();

  const [open, setOpen] = useState(false);

  const sentQ = useQuery({
    queryKey: ['coach-notifs-sent'],
    queryFn: () => coachApi.notifications.sent(1, 50),
  });

  const mineQ = useQuery({
    queryKey: ['coach-notifs-mine'],
    queryFn: () => coachApi.notifications.mine(1, 50),
  });

  const unreadQ = useQuery({ queryKey: ['coach-notifs-unread'], queryFn: coachApi.notifications.unreadCount, retry: false });

  const unreadCount = useMemo(() => unreadQ.data ?? 0, [unreadQ.data]);
  const hasUnread = unreadCount > 0 || (mineQ.data ?? []).some((n) => !n.isRead);

  const markRead = useMutation({
    mutationFn: (id: number) => coachApi.notifications.markRead(id),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['coach-notifs-mine'] });
      qc.invalidateQueries({ queryKey: ['coach-notifs-unread'] });
      qc.invalidateQueries({ queryKey: ['unread-notifs'] });
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const markAllRead = useMutation({
    mutationFn: () => coachApi.notifications.markAllRead(),
    onSuccess: (n) => {
      toast(n > 0 ? `Đã đánh dấu ${n} thông báo là đã đọc.` : 'Không có thông báo chưa đọc.');
      qc.invalidateQueries({ queryKey: ['coach-notifs-mine'] });
      qc.invalidateQueries({ queryKey: ['coach-notifs-unread'] });
      qc.invalidateQueries({ queryKey: ['unread-notifs'] });
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  return (
    <main className="page">
      <PageHeader
        title="Thông báo"
        description="Gửi lời nhắc và thông báo đến học viên."
        actions={
          <div className="row" style={{ ['--gap' as string]: '8px', flexWrap: 'wrap', justifyContent: 'flex-end' }}>
            <span style={{ fontWeight: 700 }}>{hasUnread ? (unreadCount > 0 ? `Bạn có ${unreadCount} thông báo chưa đọc` : 'Bạn có thông báo chưa đọc') : 'Không thông báo mới'}</span>
            {hasUnread && (
              <button type="button" className="btn btn-sm btn-ghost" disabled={markAllRead.isPending} onClick={() => markAllRead.mutate()}>
                {markAllRead.isPending ? <Spinner /> : <CheckCheck size={16} aria-hidden="true" />} Đánh dấu tất cả đã đọc
              </button>
            )}
            <button type="button" className="btn btn-primary" onClick={() => setOpen(true)}>
              <Plus size={18} aria-hidden="true" /> Gửi mới
            </button>
          </div>
        }
      />

      {open && <SendNotificationDialog onClose={() => setOpen(false)} />}

      <div className="stack" style={{ ['--gap' as string]: '12px' }}>
        <section className="card stack" style={{ ['--gap' as string]: '12px' }}>
          <div className="row-between">
            <span className="strong">Đã gửi (của bạn)</span>
            {sentQ.isLoading ? <Spinner /> : null}
          </div>
          {sentQ.isError ? <ErrorBox error={sentQ.error} onRetry={() => sentQ.refetch()} />
            : (sentQ.data ?? []).length === 0 ? <Empty title="Chưa gửi thông báo nào" />
            : (
              <div className="stack" style={{ ['--gap' as string]: '8px' }}>
                {(sentQ.data ?? []).map((n) => <NotifItem key={n.notificationId} n={n} sent />)}
              </div>
            )}
        </section>

        <section className="card stack" style={{ ['--gap' as string]: '12px' }}>
          <div className="row-between">
            <span className="strong">Hộp thư của bạn</span>
            {mineQ.isLoading ? <Spinner /> : null}
          </div>
          {mineQ.isError ? <ErrorBox error={mineQ.error} onRetry={() => mineQ.refetch()} />
            : (mineQ.data ?? []).length === 0 ? <Empty title="Không có thông báo nào" />
            : (
              <div className="stack" style={{ ['--gap' as string]: '8px' }}>
                {(mineQ.data ?? []).map((n) => (
                  <NotifItem key={n.notificationId} n={n} markRead={(id) => markRead.mutate(id)} />
                ))}
              </div>
            )}
        </section>
      </div>
    </main>
  );
}

function NotifItem({ n, markRead, sent }: { n: NotificationResponse; markRead?: (id: number) => void; sent?: boolean }) {
  // Với thông báo đã gửi, isRead là trạng thái của NGƯỜI NHẬN — không tô đỏ như hộp thư của HLV.
  const unread = !sent && !n.isRead;

  return (
    <div className="row-between" style={{ padding: 12, borderRadius: 10, border: `1px solid ${unread ? 'var(--primary)' : 'var(--line-soft)'}`, background: unread ? 'var(--primary-soft)' : '#fff', ['--gap' as string]: '12px', flexWrap: 'wrap' }}>
      <div style={{ minWidth: 0, flex: 1 }}>
        <div className="row" style={{ ['--gap' as string]: '8px', flexWrap: 'wrap' }}>
          {unread && <span aria-hidden="true" style={{ width: 8, height: 8, borderRadius: '50%', background: '#e41e3f', display: 'inline-block', flex: 'none', alignSelf: 'center' }} />}
          <span className="strong" style={{ fontSize: 16 }}>{n.title}</span>
          <span className="small" style={{ background: 'rgba(0,0,0,0.06)', padding: '2px 8px', borderRadius: 10, fontSize: 12 }}>{typeLabel[n.type] ?? n.type}</span>
        </div>
        <div className="small muted" style={{ marginTop: 4 }}>{n.message}</div>
        <div className="small muted" style={{ marginTop: 4 }}>{dmy(n.createdAt)} · {hm(n.createdAt)}</div>
      </div>
      {sent ? (
        <span className={`badge badge-${n.isRead ? 'success' : 'neutral'}`}>{n.isRead ? 'Người nhận đã đọc' : 'Người nhận chưa đọc'}</span>
      ) : !n.isRead ? (
        <button type="button" className="btn btn-sm btn-primary" onClick={() => markRead?.(n.notificationId)}>
          Đã đọc
        </button>
      ) : (
        <span className="badge badge-neutral">Đã đọc</span>
      )}
    </div>
  );
}

function SendNotificationDialog({ onClose }: { onClose: () => void }) {
  const toast = useToast();
  const qc = useQueryClient();
  const [title, setTitle] = useState('');
  const [message, setMessage] = useState('');
  const [type, setType] = useState('REMINDER');
  const [relatedUrl, setRelatedUrl] = useState('');

  const [search, setSearch] = useState('');
  const [filterClassId, setFilterClassId] = useState('');
  const [selectedIds, setSelectedIds] = useState<number[]>([]);

  const membersQ = useQuery({
    queryKey: ['coach-my-members-all'],
    queryFn: () => coachApi.myMembers(),
    enabled: filterClassId === '',
  });
  const classesQ = useQuery({
    queryKey: ['coach-my-classes'],
    queryFn: () => coachApi.myClasses(),
  });
  const classMembersQ = useQuery({
    queryKey: ['coach-class-members', filterClassId],
    queryFn: () => coachApi.classMembers(Number(filterClassId)),
    enabled: filterClassId !== '',
  });

  const members = filterClassId !== '' ? (classMembersQ.data ?? []) : (membersQ.data ?? []);
  const classes = classesQ.data ?? [];

  const filtered = useMemo(() => {
    const kw = search.trim().toLowerCase();
    if (!kw) return members;
    return members.filter((u) =>
      u.fullName.toLowerCase().includes(kw) ||
      u.phone.includes(kw) ||
      (u.email ?? '').toLowerCase().includes(kw));
  }, [members, search]);

  function toggle(id: number) {
    setSelectedIds((prev) => prev.includes(id) ? prev.filter((x) => x !== id) : [...prev, id]);
  }
  function selectAll() {
    setSelectedIds((prev) => {
      const set = new Set(prev);
      filtered.forEach((u) => set.add(u.userId));
      return Array.from(set);
    });
  }
  function clearAll() { setSelectedIds([]); }

  function reset() {
    setSelectedIds([]); setTitle(''); setMessage(''); setType('REMINDER'); setRelatedUrl(''); setSearch(''); setFilterClassId('');
  }

  function invalidate() {
    qc.invalidateQueries({ queryKey: ['coach-notifs-sent'] });
    qc.invalidateQueries({ queryKey: ['coach-notifs-mine'] });
    qc.invalidateQueries({ queryKey: ['coach-notifs-unread'] });
  }

  const send = useMutation({
    mutationFn: (body: { title: string; message: string; type?: string; relatedUrl?: string | null }) =>
      coachApi.notifications.bulk({ ...body, recipientUserIds: selectedIds }),
    onSuccess: (count) => { toast(`Đã gửi thông báo tới ${count} học viên.`); invalidate(); reset(); onClose(); },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const pending = send.isPending;

  function submit(e: FormEvent) {
    e.preventDefault();
    if (!title.trim() || !message.trim()) {
      toast('Nhập tiêu đề và nội dung.', 'error');
      return;
    }
    if (selectedIds.length === 0) {
      toast('Chọn ít nhất một người nhận.', 'error');
      return;
    }
    send.mutate({ title: title.trim(), message: message.trim(), type, relatedUrl: relatedUrl.trim() || null });
  }

  return (
    <Dialog open onClose={onClose} title="Gửi thông báo"
      actions={<>
        <button type="button" className="btn btn-ghost" onClick={onClose}>Huỷ</button>
        <button type="submit" form="notif-form" className="btn btn-primary" disabled={pending}>
          {pending ? <Spinner /> : <BellRing size={16} aria-hidden="true" />} Gửi
        </button>
      </>}>
      <form id="notif-form" className="stack" onSubmit={submit} noValidate style={{ ['--gap' as string]: '12px' }}>
        <div className="stack" style={{ ['--gap' as string]: '8px' }}>
          <div className="row-between">
            <label className="label">Người nhận *</label>
            <span className="small muted">Đã chọn {selectedIds.length} · đang hiện {filtered.length}</span>
          </div>

          <div className="row" style={{ ['--gap' as string]: '8px', flexWrap: 'wrap' }}>
            <select className="select" style={{ maxWidth: 240 }} value={filterClassId} onChange={(e) => setFilterClassId(e.target.value)}>
              <option value="">Tất cả lớp tôi dạy</option>
              {classes.map((c) => (
                <option key={c.classId} value={c.classId}>{c.className} ({c.memberCount})</option>
              ))}
            </select>
            <button type="button" className="btn btn-sm btn-ghost" onClick={selectAll} disabled={filtered.length === 0}>
              <Users size={16} aria-hidden="true" /> Chọn tất cả đang hiện
            </button>
            {selectedIds.length > 0 && (
              <button type="button" className="btn btn-sm btn-ghost" onClick={clearAll}>Bỏ chọn ({selectedIds.length})</button>
            )}
          </div>

          <div className="row" style={{ ['--gap' as string]: '8px', flexWrap: 'nowrap' }}>
            <UserSearch size={16} aria-hidden="true" style={{ flex: 'none' }} />
            <input className="input" placeholder="Tìm học viên theo tên/SĐT trong lớp đã chọn" value={search} onChange={(e) => setSearch(e.target.value)} />
          </div>

          {(membersQ.isLoading || classMembersQ.isLoading) && <span className="small muted">Đang tải…</span>}
          {!membersQ.isLoading && !classMembersQ.isLoading && members.length === 0 && (
            <span className="small muted">Không có học viên nào{filterClassId ? ' trong lớp đã chọn' : ''}.</span>
          )}

          {members.length > 0 && (
            <div className="stack" style={{ ['--gap' as string]: '2px', maxHeight: 220, overflowY: 'auto', border: '1px solid var(--line-soft)', borderRadius: 10, padding: 8 }}>
              {filtered.length === 0 && <span className="small muted">Không tìm thấy học viên phù hợp.</span>}
              {filtered.map((m) => {
                const checked = selectedIds.includes(m.userId);
                return (
                  <label key={m.userId} className="row" style={{ ['--gap' as string]: '8px', padding: '8px 8px', borderRadius: 8, cursor: 'pointer', background: checked ? 'var(--primary-soft)' : 'transparent' }}>
                    <input type="checkbox" checked={checked} onChange={() => toggle(m.userId)} />
                    <span className="strong" style={{ fontSize: 14 }}>{m.fullName}</span>
                    <span className="small muted">{m.phone}</span>
                  </label>
                );
              })}
            </div>
          )}
        </div>

        <div className="grid-auto" style={{ ['--min' as string]: '200px' }}>
          <div className="field">
            <label className="label" htmlFor="nt-title">Tiêu đề *</label>
            <input id="nt-title" className="input" value={title} onChange={(e) => setTitle(e.target.value)} />
          </div>
          <div className="field">
            <label className="label" htmlFor="nt-type">Loại</label>
            <select id="nt-type" className="select" value={type} onChange={(e) => {
              setType(e.target.value);
              setRelatedUrl((cur) => relatedUrlForType(e.target.value, cur));
            }}>
              <option value="GENERAL">Thông báo chung</option>
              <option value="REMINDER">Lời nhắc</option>
              <option value="SCHEDULE_CHANGE">Lịch thay đổi</option>
            </select>
          </div>
        </div>

        <div className="field">
          <label className="label" htmlFor="nt-message">Nội dung *</label>
          <textarea id="nt-message" className="input" style={{ height: 'auto', minHeight: 90, paddingTop: 12, paddingBottom: 12 }}
            value={message} onChange={(e) => setMessage(e.target.value)} placeholder="Ví dụ: Lịch tập ngày mai đã chuyển sang 7h…" />
        </div>

        <div className="field">
          <label className="label" htmlFor="nt-url">Liên kết (tùy chọn)</label>
          <input id="nt-url" className="input" placeholder={MEMBER_SCHEDULE_PATH} value={relatedUrl} onChange={(e) => setRelatedUrl(e.target.value)} aria-describedby="nt-url-hint" />
          <span id="nt-url-hint" className="hint">Trang trong khu hội viên, bắt đầu bằng /app/ (vd. {MEMBER_SCHEDULE_PATH}, /app/progress). Chọn loại “Lịch thay đổi” sẽ tự điền trang lịch học.</span>
        </div>
      </form>
    </Dialog>
  );
}