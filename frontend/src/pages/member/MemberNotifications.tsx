import { useMemo } from 'react';
import { Link } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Bell } from 'lucide-react';
import { notificationsApi } from '../../api/endpoints';
import { errorMessage } from '../../api/client';
import { dmy, hm } from '../../lib/format';
import type { NotificationResponse } from '../../api/types';
import { Empty, ErrorBox, Spinner, useToast } from '../../components/ui';

const typeLabel: Record<string, string> = {
  GENERAL: 'Thông báo',
  REMINDER: 'Lời nhắc',
  SCHEDULE_CHANGE: 'Lịch thay đổi',
};

export default function MemberNotifications() {
  const toast = useToast();
  const qc = useQueryClient();

  const q = useQuery({
    queryKey: ['member-notifs'],
    queryFn: () => notificationsApi.mine(1, 50),
    refetchInterval: 20000,
    refetchOnWindowFocus: true,
  });

  const unread = useMemo(() => (q.data ?? []).filter((n) => !n.isRead).length, [q.data]);

  const markRead = useMutation({
    mutationFn: (id: number) => notificationsApi.markRead(id),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['member-notifs'] });
      qc.invalidateQueries({ queryKey: ['unread-notifs'] });
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  return (
    <main className="page">
      <div className="page-head">
        <div>
          <h1 className="page-title">Thông báo</h1>
          <p className="page-sub">
            {unread > 0
              ? <span style={{ color: '#e41e3f', fontWeight: 700 }}>Bạn có {unread} thông báo chưa đọc</span>
              : 'Bạn không có thông báo mới'}
          </p>
        </div>
      </div>

      <section className="card stack" style={{ ['--gap' as string]: '12px' }}>
        <div className="row-between">
          <span className="strong"><Bell size={16} aria-hidden="true" style={{ verticalAlign: -3 }} /> Hộp thư của bạn</span>
          {q.isLoading ? <Spinner /> : null}
        </div>

        {q.isError ? <ErrorBox error={q.error} onRetry={() => q.refetch()} />
          : (q.data ?? []).length === 0 ? <Empty title="Chưa có thông báo nào" />
          : (
            <div className="stack" style={{ ['--gap' as string]: '8px' }}>
              {(q.data ?? []).map((n) => (
                <NotifItem key={n.notificationId} n={n} onRead={(id) => markRead.mutate(id)} />
              ))}
            </div>
          )}
      </section>
    </main>
  );
}

// Thông báo đặt/huỷ lớp tạo trước bản sửa backend lưu link "/app/progress" —
// chuyển sang Lịch lớp (nơi có "Buổi sắp tới của bạn") cho đúng ngữ cảnh.
const BOOKING_TITLES = new Set(['Đặt lớp thành công', 'Đã huỷ đặt lớp']);
function notifLink(n: NotificationResponse): string | null {
  // Chỉ mở link nội bộ khu hội viên (HLV có thể gửi link tuỳ ý, không phải trang nào cũng tồn tại).
  if (!n.relatedUrl?.startsWith('/app/')) return null;
  if (n.relatedUrl === '/app/progress' && BOOKING_TITLES.has(n.title)) return '/app/schedule';
  return n.relatedUrl;
}

function NotifItem({ n, onRead }: { n: NotificationResponse; onRead: (id: number) => void }) {
  const link = notifLink(n);
  return (
    <div className="row-between" style={{ padding: 12, borderRadius: 10, border: `1px solid ${n.isRead ? 'var(--line-soft)' : '#e41e3f'}`, background: n.isRead ? '#fff' : '#fff0f3', ['--gap' as string]: '12px', flexWrap: 'wrap' }}>
      <div style={{ minWidth: 0, flex: 1 }}>
        <div className="row" style={{ ['--gap' as string]: '8px', flexWrap: 'wrap' }}>
          {!n.isRead && <span aria-hidden="true" style={{ width: 8, height: 8, borderRadius: '50%', background: '#e41e3f', display: 'inline-block', flex: 'none' }} />}
          <span className="strong" style={{ fontSize: 16 }}>{n.title}</span>
          <span className="small" style={{ background: 'rgba(0,0,0,0.06)', padding: '2px 8px', borderRadius: 10, fontSize: 12 }}>{typeLabel[n.type] ?? n.type}</span>
        </div>
        <div className="small muted" style={{ marginTop: 4, whiteSpace: 'pre-line' }}>{n.message}</div>
        <div className="small muted" style={{ marginTop: 4 }}>{dmy(n.createdAt)} · {hm(n.createdAt)}</div>
      </div>
      <div className="row" style={{ ['--gap' as string]: '8px' }}>
        {link && (
          <Link
            to={link}
            className="btn btn-sm btn-outline"
            onClick={() => { if (!n.isRead) onRead(n.notificationId); }}
          >
            Xem
          </Link>
        )}
        {!n.isRead ? (
          <button type="button" className="btn btn-sm btn-primary" onClick={() => onRead(n.notificationId)}>
            Đã đọc
          </button>
        ) : (
          <span className="badge badge-neutral">Đã đọc</span>
        )}
      </div>
    </div>
  );
}
