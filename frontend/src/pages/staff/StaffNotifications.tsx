import { useMemo, useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CheckCheck, Plus, Send, UserSearch, Users } from 'lucide-react';
import { notificationsApi, staffNotificationsApi } from '../../api/endpoints';
import { errorMessage } from '../../api/client';
import { dmy, hm } from '../../lib/format';
import { MEMBER_SCHEDULE_PATH, relatedUrlForType } from '../../lib/paths';
import type { NotificationAudience, NotificationResponse } from '../../api/types';
import { useAuth } from '../../auth/authStore';
import { Dialog, Empty, ErrorBox, Spinner, useDebounced, useToast } from '../../components/ui';
import { PageHeader } from '../../components/kit';

const typeLabel: Record<string, string> = {
  GENERAL: 'Thông báo',
  REMINDER: 'Lời nhắc',
  SCHEDULE_CHANGE: 'Lịch thay đổi',
};

const roleLabel: Record<string, string> = {
  MEMBER: 'Học viên',
  COACH: 'HLV',
  RECEPTIONIST: 'Lễ tân',
  CENTER_MANAGER: 'Quản lý',
};

interface AudienceOption { id: NotificationAudience; label: string; hint: string }

const MANAGER_AUDIENCES: AudienceOption[] = [
  { id: 'MEMBERS', label: 'Học viên', hint: 'Tất cả hội viên đang hoạt động.' },
  { id: 'COACHES', label: 'Huấn luyện viên', hint: 'Tất cả HLV đang hoạt động.' },
  { id: 'STAFF', label: 'Nhân viên', hint: 'Lễ tân và quản lý.' },
  { id: 'EVERYONE', label: 'Tất cả mọi người', hint: 'Học viên + HLV + nhân viên.' },
];

const RECEPTIONIST_AUDIENCES: AudienceOption[] = [
  { id: 'MEMBERS', label: 'Học viên', hint: 'Tất cả hội viên đang hoạt động.' },
  { id: 'COACHES', label: 'Huấn luyện viên', hint: 'Tất cả HLV đang hoạt động.' },
  { id: 'EVERYONE', label: 'Học viên + Huấn luyện viên', hint: 'Gửi cho cả học viên và HLV.' },
];

/** Trang thông báo cho lễ tân & quản lý: xem hộp thư, thông báo đã gửi và gửi thông báo mới. */
export default function StaffNotifications() {
  const auth = useAuth();
  const isManager = auth?.user.roleCode === 'CENTER_MANAGER';
  const toast = useToast();
  const qc = useQueryClient();
  const [open, setOpen] = useState(false);

  const mineQ = useQuery({
    queryKey: ['staff-notifs-mine'],
    queryFn: () => notificationsApi.mine(1, 50),
    refetchInterval: 20000,
    refetchOnWindowFocus: true,
  });
  const sentQ = useQuery({
    queryKey: ['staff-notifs-sent'],
    queryFn: () => staffNotificationsApi.sent(1, 50),
  });
  const unreadQ = useQuery({
    queryKey: ['unread-notifs'],
    queryFn: notificationsApi.unreadCount,
    refetchInterval: 20000,
    refetchOnWindowFocus: true,
    retry: false,
  });

  const unreadCount = unreadQ.data ?? 0;
  const hasUnread = unreadCount > 0 || (mineQ.data ?? []).some((n) => !n.isRead);

  const markRead = useMutation({
    mutationFn: (id: number) => notificationsApi.markRead(id),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['staff-notifs-mine'] });
      qc.invalidateQueries({ queryKey: ['unread-notifs'] });
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const markAllRead = useMutation({
    mutationFn: () => notificationsApi.markAllRead(),
    onSuccess: (n) => {
      toast(n > 0 ? `Đã đánh dấu ${n} thông báo là đã đọc.` : 'Không có thông báo chưa đọc.');
      qc.invalidateQueries({ queryKey: ['staff-notifs-mine'] });
      qc.invalidateQueries({ queryKey: ['unread-notifs'] });
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  return (
    <main className="page">
      <PageHeader
        title="Thông báo"
        description={
          isManager
            ? 'Quản lý gửi thông báo tới học viên, huấn luyện viên và nhân viên.'
            : 'Lễ tân gửi thông báo tới học viên và huấn luyện viên.'
        }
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

      {open && <SendStaffNotificationDialog isManager={isManager} onClose={() => setOpen(false)} />}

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

function SendStaffNotificationDialog({ isManager, onClose }: { isManager: boolean; onClose: () => void }) {
  const toast = useToast();
  const qc = useQueryClient();
  const audiences = isManager ? MANAGER_AUDIENCES : RECEPTIONIST_AUDIENCES;

  const [audience, setAudience] = useState<NotificationAudience>('MEMBERS');
  const [sendToAll, setSendToAll] = useState(false);
  const [search, setSearch] = useState('');
  const debounced = useDebounced(search, 300);
  const [selectedIds, setSelectedIds] = useState<number[]>([]);
  const [title, setTitle] = useState('');
  const [message, setMessage] = useState('');
  const [type, setType] = useState('REMINDER');
  const [relatedUrl, setRelatedUrl] = useState('');

  const recipientsQ = useQuery({
    queryKey: ['staff-notif-recipients', audience, debounced],
    queryFn: () => staffNotificationsApi.recipients(audience, debounced.trim() || undefined),
    enabled: !sendToAll,
  });
  const recipients = useMemo(() => recipientsQ.data ?? [], [recipientsQ.data]);
  const currentHint = audiences.find((a) => a.id === audience)?.hint;

  // Chỉ hộp thư hội viên hiện link ⇒ chỉ tự điền khi người nhận có học viên.
  const reachesMembers = (a: NotificationAudience) => a === 'MEMBERS' || a === 'EVERYONE';

  function switchAudience(next: NotificationAudience) {
    setAudience(next);
    if (type === 'SCHEDULE_CHANGE') {
      setRelatedUrl((cur) => reachesMembers(next)
        ? relatedUrlForType(type, cur)
        : relatedUrlForType('', cur));
    }
    setSelectedIds([]);
    setSearch('');
  }

  function toggle(id: number) {
    setSelectedIds((prev) => (prev.includes(id) ? prev.filter((x) => x !== id) : [...prev, id]));
  }

  function selectAllVisible() {
    setSelectedIds((prev) => {
      const set = new Set(prev);
      recipients.forEach((u) => set.add(u.userId));
      return Array.from(set);
    });
  }

  function reset() {
    setSelectedIds([]);
    setTitle('');
    setMessage('');
    setType('REMINDER');
    setRelatedUrl('');
    setSearch('');
    setAudience('MEMBERS');
    setSendToAll(false);
  }

  const send = useMutation({
    mutationFn: () => staffNotificationsApi.send({
      recipientUserIds: sendToAll ? [] : selectedIds,
      sendToAll,
      audience,
      title: title.trim(),
      message: message.trim(),
      type,
      relatedUrl: relatedUrl.trim() || null,
    }),
    onSuccess: (count) => {
      toast(`Đã gửi thông báo tới ${count} người.`);
      qc.invalidateQueries({ queryKey: ['staff-notifs-sent'] });
      qc.invalidateQueries({ queryKey: ['staff-notifs-mine'] });
      qc.invalidateQueries({ queryKey: ['unread-notifs'] });
      reset();
      onClose();
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const pending = send.isPending;

  function submit(e: FormEvent) {
    e.preventDefault();
    if (!title.trim() || !message.trim()) {
      toast('Nhập tiêu đề và nội dung.', 'error');
      return;
    }
    if (!sendToAll && selectedIds.length === 0) {
      toast('Chọn ít nhất một người nhận, hoặc bật "Gửi cho tất cả".', 'error');
      return;
    }
    send.mutate();
  }

  return (
    <Dialog open wide onClose={onClose} title="Gửi thông báo"
      actions={<>
        <button type="button" className="btn btn-ghost" onClick={onClose}>Huỷ</button>
        <button type="submit" form="staff-notif-form" className="btn btn-primary" disabled={pending}>
          {pending ? <Spinner /> : <Send size={16} aria-hidden="true" />} Gửi
        </button>
      </>}>
      <form id="staff-notif-form" className="stack" onSubmit={submit} noValidate style={{ ['--gap' as string]: '12px' }}>
        <div className="field">
          <label className="label" htmlFor="sn-audience">Gửi tới *</label>
          <select id="sn-audience" className="select" value={audience} onChange={(e) => switchAudience(e.target.value as NotificationAudience)}>
            {audiences.map((a) => <option key={a.id} value={a.id}>{a.label}</option>)}
          </select>
          {currentHint && <span className="small muted">{currentHint}</span>}
        </div>

        {!isManager && (
          <button type="button" className="btn btn-sm btn-outline" style={{ alignSelf: 'flex-start' }}
            onClick={() => { switchAudience('EVERYONE'); setSendToAll(true); }}>
            <Users size={16} aria-hidden="true" /> Gửi cho cả học viên &amp; HLV
          </button>
        )}

        <label className="row" style={{ ['--gap' as string]: '8px', padding: '8px 12px', border: '1px solid var(--line-soft)', borderRadius: 10, cursor: 'pointer', background: sendToAll ? 'var(--primary-soft)' : '#fff', alignItems: 'flex-start' }}>
          <input type="checkbox" checked={sendToAll} onChange={(e) => setSendToAll(e.target.checked)} style={{ marginTop: 4 }} />
          <span className="small">
            <strong>Gửi cho tất cả {audiences.find((a) => a.id === audience)?.label.toLowerCase()}</strong>
            <span className="muted"> — không cần chọn từng người.</span>
          </span>
        </label>

        {sendToAll && (
          <div className="small" style={{ padding: '8px 12px', border: '1px dashed var(--line-soft)', borderRadius: 10 }}>
            Sẽ gửi cho toàn bộ nhóm <strong>{audiences.find((a) => a.id === audience)?.label}</strong> đang hoạt động.
          </div>
        )}

        {!sendToAll && (
        <div className="stack" style={{ ['--gap' as string]: '8px' }}>
          <div className="row-between">
            <label className="label" style={{ margin: 0 }}>Người nhận *</label>
            <span className="small muted">Đã chọn {selectedIds.length} · đang hiện {recipients.length}</span>
          </div>

          <div className="row" style={{ ['--gap' as string]: '8px', flexWrap: 'wrap' }}>
            <div className="row" style={{ ['--gap' as string]: '8px', flexWrap: 'nowrap', flex: '1 1 220px' }}>
              <UserSearch size={16} aria-hidden="true" style={{ flex: 'none' }} />
              <input className="input" placeholder="Tìm theo tên / SĐT / email" value={search} onChange={(e) => setSearch(e.target.value)} />
            </div>
            <button type="button" className="btn btn-sm btn-ghost" onClick={selectAllVisible} disabled={recipients.length === 0}>
              <Users size={16} aria-hidden="true" /> Chọn tất cả đang hiện
            </button>
            {selectedIds.length > 0 && (
              <button type="button" className="btn btn-sm btn-ghost" onClick={() => setSelectedIds([])}>Bỏ chọn ({selectedIds.length})</button>
            )}
          </div>

          {recipientsQ.isLoading && <span className="small muted">Đang tải…</span>}
          {recipientsQ.isError && <ErrorBox error={recipientsQ.error} onRetry={() => recipientsQ.refetch()} />}
          {!recipientsQ.isLoading && !recipientsQ.isError && recipients.length === 0 && (
            <span className="small muted">Không có người nhận phù hợp{debounced.trim() ? ' với từ khoá' : ''}.</span>
          )}
          {!recipientsQ.isLoading && recipients.length >= 100 && (
            <span className="small muted">Đang hiển thị tối đa 100 người, dùng ô tìm kiếm để thu hẹp.</span>
          )}

          {recipients.length > 0 && (
            <div className="stack" style={{ ['--gap' as string]: '2px', maxHeight: 240, overflowY: 'auto', border: '1px solid var(--line-soft)', borderRadius: 10, padding: 8 }}>
              {recipients.map((m) => {
                const checked = selectedIds.includes(m.userId);
                return (
                  <label key={m.userId} className="row" style={{ ['--gap' as string]: '8px', padding: '8px 8px', borderRadius: 8, cursor: 'pointer', background: checked ? 'var(--primary-soft)' : 'transparent' }}>
                    <input type="checkbox" checked={checked} onChange={() => toggle(m.userId)} />
                    <span className="strong" style={{ fontSize: 14 }}>{m.fullName}</span>
                    <span className="small muted">{m.phone}</span>
                    <span className="badge badge-neutral" style={{ fontSize: 12 }}>{roleLabel[m.roleCode] ?? m.roleCode}</span>
                  </label>
                );
              })}
            </div>
          )}
        </div>
        )}

        <div className="grid-auto" style={{ ['--min' as string]: '200px' }}>
          <div className="field">
            <label className="label" htmlFor="sn-title">Tiêu đề *</label>
            <input id="sn-title" className="input" value={title} onChange={(e) => setTitle(e.target.value)} />
          </div>
          <div className="field">
            <label className="label" htmlFor="sn-type">Loại</label>
            <select id="sn-type" className="select" value={type} onChange={(e) => {
              setType(e.target.value);
              setRelatedUrl((cur) => relatedUrlForType(e.target.value, cur, reachesMembers(audience)));
            }}>
              <option value="GENERAL">Thông báo chung</option>
              <option value="REMINDER">Lời nhắc</option>
              <option value="SCHEDULE_CHANGE">Lịch thay đổi</option>
            </select>
          </div>
        </div>

        <div className="field">
          <label className="label" htmlFor="sn-message">Nội dung *</label>
          <textarea id="sn-message" className="input" style={{ height: 'auto', minHeight: 90, paddingTop: 12, paddingBottom: 12 }}
            value={message} onChange={(e) => setMessage(e.target.value)} placeholder="Ví dụ: Trung tâm nghỉ lễ ngày mai, lịch tập chuyển sang thứ 3…" />
        </div>

        <div className="field">
          <label className="label" htmlFor="sn-url">Liên kết (tùy chọn)</label>
          <input id="sn-url" className="input" placeholder={MEMBER_SCHEDULE_PATH} value={relatedUrl} onChange={(e) => setRelatedUrl(e.target.value)} aria-describedby="sn-url-hint" />
          <span id="sn-url-hint" className="hint">Chỉ học viên thấy liên kết. Dùng trang khu hội viên, bắt đầu bằng /app/ (vd. {MEMBER_SCHEDULE_PATH}). Chọn loại “Lịch thay đổi” sẽ tự điền trang lịch học.</span>
        </div>
      </form>
    </Dialog>
  );
}

function NotifItem({ n, markRead, sent }: { n: NotificationResponse; markRead?: (id: number) => void; sent?: boolean }) {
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