import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { RotateCcw, Search } from 'lucide-react';
import { paymentsApi, type PaymentQuery } from '../../api/endpoints';
import { errorMessage } from '../../api/client';
import type { Payment } from '../../api/types';
import { useAuth } from '../../auth/authStore';
import { dmyhm, methodLabel, paymentStatus, vnd } from '../../lib/format';
import { invoicePath } from '../../lib/paths';
import { Dialog, Empty, ErrorBox, SkeletonRows, Spinner, StatusBadge, useToast } from '../../components/ui';
import { Pager } from '../../components/Pager';

const STATUS_TABS: [PaymentQuery['status'], string][] = [['', 'Tất cả'], ['PENDING', 'Chờ TT'], ['PAID', 'Đã TT'], ['REFUNDED', 'Hoàn tiền'], ['FAILED', 'Huỷ']];

export default function PaymentsPage() {
  const auth = useAuth()!;
  const isManager = auth.user.roleCode === 'CENTER_MANAGER';
  const [filter, setFilter] = useState<PaymentQuery>({ status: '', paymentMethod: '', from: '', to: '' });
  const [page, setPage] = useState(1);
  const [refunding, setRefunding] = useState<Payment>();

  const q = useQuery({
    queryKey: ['payments', filter, page],
    queryFn: () => paymentsApi.list({ ...filter, page, pageSize: 15 }),
    placeholderData: (p) => p,
  });
  const update = (patch: Partial<PaymentQuery>) => { setFilter((f) => ({ ...f, ...patch })); setPage(1); };

  return (
    <main className="page">
      <div className="page-head">
        <div>
          <h1 className="page-title">{isManager ? 'Giao dịch & hoàn tiền' : 'Giao dịch'}</h1>
          <p className="page-sub">Tra cứu theo trạng thái, phương thức và khoảng ngày.</p>
        </div>
      </div>

      <div className="row">
        <div className="segmented" role="group" aria-label="Trạng thái">
          {STATUS_TABS.map(([v, l]) => (
            <button key={l} type="button" aria-pressed={filter.status === v} onClick={() => update({ status: v })}>{l}</button>
          ))}
        </div>
        <label className="sr-only" htmlFor="pm">Phương thức</label>
        <select id="pm" className="select" style={{ width: 'auto' }} value={filter.paymentMethod} onChange={(e) => update({ paymentMethod: e.target.value as PaymentQuery['paymentMethod'] })}>
          <option value="">Mọi phương thức</option>
          {Object.entries(methodLabel).map(([k, l]) => <option key={k} value={k}>{l}</option>)}
        </select>
        <label className="row small strong" style={{ ['--gap' as string]: '6px' }}>Từ
          <input type="date" className="input" style={{ width: 'auto' }} value={filter.from} onChange={(e) => update({ from: e.target.value })} />
        </label>
        <label className="row small strong" style={{ ['--gap' as string]: '6px' }}>Đến
          <input type="date" className="input" style={{ width: 'auto' }} value={filter.to} onChange={(e) => update({ to: e.target.value })} />
        </label>
        {(filter.status || filter.paymentMethod || filter.from || filter.to) && (
          <button type="button" className="btn btn-sm btn-ghost" onClick={() => update({ status: '', paymentMethod: '', from: '', to: '' })}>Xoá lọc</button>
        )}
      </div>

      <section className="card card-tight" aria-busy={q.isFetching}>
        {q.isLoading ? <div style={{ padding: 14 }}><SkeletonRows rows={6} /></div>
          : q.isError ? <div style={{ padding: 14 }}><ErrorBox error={q.error} onRetry={() => q.refetch()} /></div>
          : !q.data?.items.length ? <Empty title="Không có giao dịch phù hợp" icon={<Search size={36} aria-hidden="true" />} />
          : (
            <>
              <div className="table-wrap">
                <table className="table" style={{ minWidth: 900 }}>
                  <thead><tr><th>Thời gian</th><th>Mã</th><th>Hội viên</th><th>Gói</th><th>Phương thức</th><th className="num">Số tiền</th><th>Trạng thái</th><th><span className="sr-only">Thao tác</span></th></tr></thead>
                  <tbody>
                    {q.data.items.map((p) => (
                      <tr key={p.paymentId}>
                        <td className="nowrap">{dmyhm(p.paidAt ?? p.createdAt)}</td>
                        <td className="strong nowrap">{p.paymentCode}</td>
                        <td>{p.memberName}</td>
                        <td>{p.planName}</td>
                        <td className="nowrap">{methodLabel[p.paymentMethod]}{p.gatewayRef && <div className="small muted">{p.gatewayRef}</div>}</td>
                        <td className="num strong">{vnd(p.amount)}</td>
                        <td><StatusBadge map={paymentStatus} value={p.status} /></td>
                        <td className="right nowrap">
                          <div className="row" style={{ justifyContent: 'flex-end', ['--gap' as string]: '8px', flexWrap: 'nowrap' }}>
                            {p.invoiceId && <Link className="btn btn-sm btn-ghost" to={invoicePath(auth.user.roleCode, p.paymentId)}>Hoá đơn</Link>}
                            {isManager && p.status === 'PAID' && (
                              <button type="button" className="btn btn-sm btn-danger" onClick={() => setRefunding(p)}><RotateCcw size={14} aria-hidden="true" /> Hoàn tiền</button>
                            )}
                          </div>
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

      {isManager && <RefundDialog payment={refunding} onClose={() => setRefunding(undefined)} />}
    </main>
  );
}

function RefundDialog({ payment, onClose }: { payment?: Payment; onClose: () => void }) {
  const qc = useQueryClient();
  const toast = useToast();
  const [reason, setReason] = useState('');
  const m = useMutation({
    mutationFn: () => paymentsApi.refund(payment!.paymentId, reason.trim()),
    onSuccess: () => {
      toast(`Đã hoàn tiền ${payment!.paymentCode}. Gói của hội viên đã bị huỷ.`);
      qc.invalidateQueries({ queryKey: ['payments'] });
      qc.invalidateQueries({ queryKey: ['reports'] });
      setReason('');
      onClose();
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });
  const valid = reason.trim().length >= 5;
  return (
    <Dialog open={!!payment} onClose={onClose} title="Hoàn tiền giao dịch"
      actions={<>
        <button type="button" className="btn btn-ghost" onClick={onClose}>Không, giữ lại</button>
        <button type="button" className="btn btn-primary" style={{ background: 'var(--danger)' }} disabled={!valid || m.isPending} onClick={() => m.mutate()}>
          {m.isPending && <Spinner />} Xác nhận hoàn {vnd(payment?.amount)}
        </button>
      </>}>
      {payment && (
        <>
          <div className="alert alert-warn">
            Giao dịch <strong>{payment.paymentCode}</strong> của {payment.memberName} ({payment.planName}) sẽ chuyển sang
            “Đã hoàn tiền” và gói tập bị huỷ. Thao tác này không thể hoàn tác.
          </div>
          <div className="field">
            <label className="label" htmlFor="reason">Lý do hoàn tiền</label>
            <textarea id="reason" className="input" style={{ height: 90, padding: 12 }} value={reason} autoFocus
              onChange={(e) => setReason(e.target.value)} placeholder="VD: Khách chuyển công tác, xin huỷ gói" />
            <span className="hint">Bắt buộc, ít nhất 5 ký tự. Lý do được lưu vào nhật ký hệ thống.</span>
          </div>
        </>
      )}
    </Dialog>
  );
}
