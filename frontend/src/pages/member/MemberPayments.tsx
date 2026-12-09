import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { CalendarClock, LayoutGrid, Receipt, Wallet } from 'lucide-react';
import { membershipApi, paymentsApi } from '../../api/endpoints';
import { ApiError } from '../../api/client';
import { daysBetween, dmy, dmyhm, methodLabel, parseDateOnly, vnd } from '../../lib/format';
import { invoicePath } from '../../lib/paths';
import { ErrorBox, Skeleton, SkeletonRows } from '../../components/ui';
import { Pager } from '../../components/Pager';
import { CopyText, EmptyState, PageHeader, StatCard, StateBadge, paymentState } from '../../components/kit';

export default function MemberPayments() {
  const [page, setPage] = useState(1);
  const q = useQuery({ queryKey: ['my-payments-page', page], queryFn: () => paymentsApi.mine(page, 10), placeholderData: (p) => p });
  const sub = useQuery({ queryKey: ['my-subscription'], queryFn: membershipApi.mySubscription, retry: false });
  // Tổng đã chi: cộng các giao dịch đã thanh toán (lấy tối đa 100 giao dịch gần nhất).
  const all = useQuery({ queryKey: ['my-payments-all'], queryFn: () => paymentsApi.mine(1, 100) });

  const noSub = sub.error instanceof ApiError && (sub.error.code === 'NO_ACTIVE_SUBSCRIPTION' || sub.error.status === 404);
  const s = sub.data;
  const daysLeft = s ? Math.max(0, daysBetween(new Date(), parseDateOnly(s.endDate)) + 1) : 0;
  const paid = (all.data?.items ?? []).filter((p) => p.status === 'PAID');
  const spent = paid.reduce((a, p) => a + p.amount, 0);
  const truncated = (all.data?.pagination.totalCount ?? 0) > (all.data?.items.length ?? 0);

  return (
    <main className="page">
      <PageHeader title="Thanh toán" description="Gói đang dùng và toàn bộ giao dịch mua, gia hạn gói của bạn."
        actions={<Link to="/app/plans" className="btn btn-primary">{s ? 'Gia hạn gói' : 'Chọn gói tập'}</Link>} />

      <div className="stat-grid">
        {sub.isLoading ? <><Skeleton h={108} /><Skeleton h={108} /></> : <>
          <StatCard icon={LayoutGrid} label="Gói hiện tại" value={<span className="sc-text">{s?.planName ?? (noSub ? 'Chưa có gói' : '—')}</span>}
            hint={s ? (s.remainingClasses == null ? 'Không giới hạn buổi' : `Còn ${s.remainingClasses} buổi`) : 'Chọn gói để bắt đầu đặt lớp'} />
          <StatCard icon={CalendarClock} tone={s && daysLeft <= 7 ? 'warn' : 'primary'} label="Hết hạn"
            value={<span className="sc-text">{s ? dmy(s.endDate) : '—'}</span>} hint={s ? `Còn ${daysLeft} ngày` : undefined} />
        </>}
        {all.isLoading ? <Skeleton h={108} />
          : <StatCard icon={Wallet} tone="success" label="Tổng đã chi" value={vnd(spent)}
              hint={`${paid.length} giao dịch thành công${truncated ? ' (100 gần nhất)' : ''}`} />}
      </div>

      <section className="card card-tight" aria-labelledby="pay-hist">
        <h2 id="pay-hist" className="card-title pay-hist-title">Lịch sử giao dịch</h2>
        {q.isLoading ? <div style={{ padding: 16 }}><SkeletonRows /></div>
          : q.isError ? <div style={{ padding: 16 }}><ErrorBox error={q.error} onRetry={() => q.refetch()} /></div>
          : !q.data?.items.length ? <EmptyState icon={Receipt} title="Bạn chưa có giao dịch nào" text="Giao dịch và hoá đơn sẽ xuất hiện ở đây sau khi bạn mua gói." />
          : (
            <>
              <div className="table-wrap">
                <table className="table pay-table no-stack">
                  <thead><tr><th>Mã giao dịch</th><th>Gói</th><th>Thời gian</th><th>Phương thức</th><th>Trạng thái</th><th className="num">Số tiền</th><th><span className="sr-only">Thao tác</span></th></tr></thead>
                  <tbody>
                    {q.data.items.map((p) => (
                      <tr key={p.paymentId}>
                        <td className="nowrap"><CopyText value={p.paymentCode} label="mã giao dịch" /></td>
                        <td className="strong">{p.planName}</td>
                        <td className="nowrap muted">{dmyhm(p.paidAt ?? p.createdAt)}</td>
                        <td className="muted">{methodLabel[p.paymentMethod]}</td>
                        <td><StateBadge state={paymentState(p.status)} /></td>
                        <td className="num pay-amt">{vnd(p.amount)}</td>
                        <td className="right nowrap">
                          {p.invoiceId ? <Link to={invoicePath('MEMBER', p.paymentId)} className="btn btn-text btn-sm"><Receipt size={16} aria-hidden="true" /> Hoá đơn</Link>
                            : p.status === 'PENDING' ? <Link to="/app/plans" className="btn btn-text btn-sm">Thanh toán tiếp</Link> : null}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
              <ul className="pay-list">
                {q.data.items.map((p) => (
                  <li key={p.paymentId}>
                    <div className="pl-top"><strong>{p.planName}</strong><span className="pay-amt">{vnd(p.amount)}</span></div>
                    <div className="pl-meta">{dmyhm(p.paidAt ?? p.createdAt)} · {methodLabel[p.paymentMethod]}</div>
                    <div className="pl-bottom">
                      <StateBadge state={paymentState(p.status)} />
                      <CopyText value={p.paymentCode} label="mã giao dịch" />
                    </div>
                    {(p.invoiceId || p.status === 'PENDING') && (
                      <div className="pl-act">
                        {p.invoiceId ? <Link to={invoicePath('MEMBER', p.paymentId)} className="btn btn-secondary btn-sm"><Receipt size={16} aria-hidden="true" /> Xem hoá đơn</Link>
                          : <Link to="/app/plans" className="btn btn-secondary btn-sm">Thanh toán tiếp</Link>}
                      </div>
                    )}
                  </li>
                ))}
              </ul>
              <Pager page={page} totalPages={q.data.pagination.totalPages} onPage={setPage} />
            </>
          )}
      </section>
    </main>
  );
}
