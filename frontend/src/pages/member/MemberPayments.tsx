import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { paymentsApi } from '../../api/endpoints';
import { dmyhm, methodLabel, paymentStatus, vnd } from '../../lib/format';
import { invoicePath } from '../../lib/paths';
import { Empty, ErrorBox, SkeletonRows, StatusBadge } from '../../components/ui';
import { Pager } from '../../components/Pager';

export default function MemberPayments() {
  const [page, setPage] = useState(1);
  const q = useQuery({ queryKey: ['my-payments-page', page], queryFn: () => paymentsApi.mine(page, 10), placeholderData: (p) => p });

  return (
    <main className="page">
      <div className="page-head">
        <div>
          <h1 className="page-title">Lịch sử thanh toán</h1>
          <p className="page-sub">Tất cả giao dịch mua và gia hạn gói của bạn.</p>
        </div>
        <Link to="/app/plans" className="btn btn-primary">Mua / gia hạn gói</Link>
      </div>

      <section className="card card-tight">
        {q.isLoading ? <div style={{ padding: 14 }}><SkeletonRows /></div>
          : q.isError ? <div style={{ padding: 14 }}><ErrorBox error={q.error} onRetry={() => q.refetch()} /></div>
          : !q.data?.items.length ? <Empty title="Bạn chưa có giao dịch nào"><Link to="/app/plans" className="strong">Chọn gói tập đầu tiên</Link></Empty>
          : (
            <>
              <div className="table-wrap">
                <table className="table" style={{ minWidth: 680 }}>
                  <thead><tr><th>Thời gian</th><th>Mã giao dịch</th><th>Gói</th><th>Phương thức</th><th className="num">Số tiền</th><th>Trạng thái</th><th /></tr></thead>
                  <tbody>
                    {q.data.items.map((p) => (
                      <tr key={p.paymentId}>
                        <td className="nowrap">{dmyhm(p.paidAt ?? p.createdAt)}</td>
                        <td className="strong nowrap">{p.paymentCode}</td>
                        <td>{p.planName}</td>
                        <td>{methodLabel[p.paymentMethod]}</td>
                        <td className="num strong">{vnd(p.amount)}</td>
                        <td><StatusBadge map={paymentStatus} value={p.status} /></td>
                        <td className="right nowrap">
                          {p.invoiceId ? <Link to={invoicePath('MEMBER', p.paymentId)} className="strong small">Hoá đơn</Link>
                            : p.status === 'PENDING' ? <Link to="/app/plans" className="strong small">Thanh toán tiếp</Link> : null}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
              <Pager page={page} totalPages={q.data.pagination.totalPages} onPage={setPage} />
            </>
          )}
      </section>
    </main>
  );
}
