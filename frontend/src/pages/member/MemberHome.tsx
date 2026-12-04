import { Link } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { ArrowRight, CalendarDays, Clock, MapPin, Sparkles } from 'lucide-react';
import { bookingsApi, catalogApi, membershipApi, paymentsApi } from '../../api/endpoints';
import { ApiError } from '../../api/client';
import { useAuth } from '../../auth/authStore';
import { addDays, daysBetween, dmy, dow, dowLong, firstName, hm, parseDateOnly, paymentStatus, vnd } from '../../lib/format';
import { invoicePath } from '../../lib/paths';
import { Empty, ErrorBox, Skeleton, SkeletonRows, StatusBadge } from '../../components/ui';

export default function MemberHome() {
  const auth = useAuth()!;
  const sub = useQuery({ queryKey: ['my-subscription'], queryFn: membershipApi.mySubscription });
  const payments = useQuery({ queryKey: ['my-payments'], queryFn: () => paymentsApi.mine(1, 5) });
  const now = new Date();
  const upcoming = useQuery({
    queryKey: ['upcoming-sessions'],
    queryFn: () => catalogApi.sessions({ fromDate: now.toISOString(), toDate: addDays(now, 7).toISOString(), status: 'SCHEDULED', pageSize: 6 }),
  });

  const mine = useQuery({ queryKey: ['my-bookings'], queryFn: () => bookingsApi.mine() });
  const bookedIds = new Set((mine.data?.items ?? []).filter((b) => b.status === 'BOOKED').map((b) => b.sessionId));

  const pending = payments.data?.items.find((p) => p.status === 'PENDING');
  // Backend trả 400 NO_ACTIVE_SUBSCRIPTION khi chưa có gói ⇒ hiển thị lời mời mua gói, không phải lỗi.
  const noSub = sub.error instanceof ApiError && (sub.error.code === 'NO_ACTIVE_SUBSCRIPTION' || sub.error.status === 404);

  return (
    <main className="page">
      <div className="page-head">
        <div>
          <p className="page-sub" style={{ margin: '0 0 4px' }}>{dowLong(now)}, {dmy(now)}</p>
          <h1 className="page-title">Chào {firstName(auth.user.fullName)}, hôm nay tập gì?</h1>
        </div>
        <Link to="/app/schedule" className="btn btn-primary"><CalendarDays size={18} aria-hidden="true" /> Xem lịch lớp</Link>
      </div>

      {pending && (
        <div className="alert alert-warn" role="status">
          <span className="pulse-dot" aria-hidden="true" style={{ marginTop: 5 }} />
          <span style={{ flex: 1 }}>Bạn có đơn <strong>{pending.planName}</strong> ({vnd(pending.amount)}) đang chờ thanh toán.</span>
          <Link to="/app/plans" className="btn btn-sm btn-ghost">Tiếp tục thanh toán</Link>
        </div>
      )}

      <div className="grid-auto" style={{ ['--min' as string]: '320px' }}>
        {/* Gói hiện tại */}
        <section className="card card-dark stack" aria-labelledby="goi">
          {sub.isLoading ? <><Skeleton h={20} w="40%" /><Skeleton h={30} /><Skeleton h={60} /></>
            : noSub ? (
              <>
                <p id="goi" className="eyebrow">Gói hiện tại</p>
                <h2 style={{ fontSize: 22, fontWeight: 800 }}>Bạn chưa có gói đang hoạt động</h2>
                <p className="muted" style={{ margin: 0 }}>Chọn một gói để bắt đầu đặt lớp. Thanh toán QR mất chưa tới 1 phút.</p>
                <Link to="/app/plans" className="btn btn-lime" style={{ alignSelf: 'flex-start' }}><Sparkles size={18} aria-hidden="true" /> Chọn gói tập</Link>
              </>
            ) : sub.isError ? <ErrorBox error={sub.error} onRetry={() => sub.refetch()} />
            : sub.data && <CurrentPlan sub={sub.data} />}
        </section>

        {/* Buổi sắp tới */}
        <section className="card stack" aria-labelledby="sap-toi" style={{ ['--gap' as string]: '12px' }}>
          <div className="row-between">
            <p id="sap-toi" className="eyebrow">Lớp sắp diễn ra (7 ngày)</p>
            <Link to="/app/schedule" className="small strong">Xem tất cả</Link>
          </div>
          {upcoming.isLoading ? <SkeletonRows rows={3} />
            : upcoming.isError ? <ErrorBox error={upcoming.error} onRetry={() => upcoming.refetch()} />
            : !upcoming.data?.items.length ? <Empty title="Chưa có buổi học nào sắp tới" />
            : upcoming.data.items.slice(0, 4).map((s) => (
              <div key={s.sessionId} className="row" style={{ ['--gap' as string]: '14px', flexWrap: 'nowrap' }}>
                <div style={{ width: 56, flex: 'none', borderRadius: 12, background: 'var(--primary-soft)', padding: '8px 0', textAlign: 'center' }}>
                  <div className="small strong" style={{ color: 'var(--primary)' }}>{dow(s.startTime)}</div>
                  <div style={{ fontSize: 22, fontWeight: 800, lineHeight: 1.1 }}>{new Date(s.startTime).getDate()}</div>
                </div>
                <div style={{ minWidth: 0, flex: 1 }}>
                  <div className="strong" style={{ overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>{s.className}</div>
                  <div className="small muted">
                    <Clock size={12} aria-hidden="true" style={{ verticalAlign: -1 }} /> {hm(s.startTime)} · <MapPin size={12} aria-hidden="true" style={{ verticalAlign: -1 }} /> {s.roomName}
                  </div>
                </div>
                {bookedIds.has(s.sessionId) ? <span className="badge badge-info">Đã đặt</span> : (
                  <span className="small nowrap" style={{ color: s.availableSlots <= 2 ? 'var(--warn)' : 'var(--muted)', fontWeight: 600 }}>
                    {s.availableSlots > 0 ? `Còn ${s.availableSlots}` : 'Hết chỗ'}
                  </span>
                )}
              </div>
            ))}
        </section>
      </div>

      {/* Giao dịch gần đây */}
      <section className="card card-tight" aria-labelledby="gd">
        <div className="row-between" style={{ padding: '12px 14px 4px' }}>
          <h2 id="gd" className="card-title">Giao dịch gần đây</h2>
          <Link to="/app/payments" className="small strong">Xem tất cả <ArrowRight size={14} aria-hidden="true" style={{ verticalAlign: -2 }} /></Link>
        </div>
        {payments.isLoading ? <div style={{ padding: 14 }}><SkeletonRows rows={3} /></div>
          : payments.isError ? <div style={{ padding: 14 }}><ErrorBox error={payments.error} /></div>
          : !payments.data?.items.length ? <Empty title="Chưa có giao dịch nào" />
          : (
            <div className="table-wrap">
              <table className="table">
                <thead><tr><th>Mã giao dịch</th><th>Gói</th><th className="num">Số tiền</th><th>Trạng thái</th><th><span className="sr-only">Hoá đơn</span></th></tr></thead>
                <tbody>
                  {payments.data.items.map((p) => (
                    <tr key={p.paymentId}>
                      <td className="strong nowrap">{p.paymentCode}</td>
                      <td>{p.planName}</td>
                      <td className="num strong">{vnd(p.amount)}</td>
                      <td><StatusBadge map={paymentStatus} value={p.status} /></td>
                      <td className="right">{p.invoiceId && <Link to={invoicePath('MEMBER', p.paymentId)} className="strong small">Hoá đơn</Link>}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
      </section>
    </main>
  );
}

function CurrentPlan({ sub }: { sub: import('../../api/types').Subscription }) {
  const start = parseDateOnly(sub.startDate);
  const end = parseDateOnly(sub.endDate);
  const total = Math.max(1, daysBetween(start, end) + 1);
  const left = Math.max(0, daysBetween(new Date(), end) + 1);
  const notStarted = daysBetween(new Date(), start) > 0;
  const usedPct = notStarted ? 0 : Math.min(100, Math.round(((total - left) / total) * 100));
  const expiringSoon = left <= 7;
  return (
    <>
      <div className="row-between" style={{ alignItems: 'flex-start' }}>
        <div>
          <p id="goi" className="eyebrow">Gói hiện tại</p>
          <h2 style={{ fontSize: 22, fontWeight: 800, marginTop: 4 }}>{sub.planName}</h2>
        </div>
        <span className="badge badge-lime">ĐANG HOẠT ĐỘNG</span>
      </div>
      <div className="stack" style={{ ['--gap' as string]: '8px' }}>
        <div className="row-between small" style={{ color: 'var(--forest-text)' }}><span>{dmy(start)}</span><span>{dmy(end)}</span></div>
        <div className="bar bar-dark" role="img" aria-label={`Đã dùng ${usedPct}% thời hạn gói`}><span style={{ width: `${usedPct}%` }} /></div>
        <p style={{ margin: 0 }}>
          <strong style={{ fontSize: 22 }}>{left} ngày</strong> còn lại
          {' · '}{sub.remainingClasses == null ? 'không giới hạn buổi' : `còn ${sub.remainingClasses} buổi`}
        </p>
      </div>
      <div className="row">
        <Link to="/app/plans" className="btn btn-lime">{expiringSoon ? 'Gia hạn ngay' : 'Gia hạn sớm'}</Link>
      </div>
      <p className="small muted" style={{ margin: 0 }}>Gia hạn sớm không mất ngày: gói mới bắt đầu ngay sau {dmy(end)}.</p>
    </>
  );
}
