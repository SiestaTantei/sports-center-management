import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Search } from 'lucide-react';
import { paymentsApi } from '../../api/endpoints';
import { errorMessage } from '../../api/client';
import type { Payment } from '../../api/types';
import { dmyhm, vnd } from '../../lib/format';
import { Empty, ErrorBox, SkeletonRows, Spinner, useToast } from '../../components/ui';

/** Nội dung CK mà hệ thống in trên QR: mã giao dịch bỏ dấu gạch. */
const transferContent = (code: string) => code.replace(/-/g, '');

/** Danh sách chuyển khoản chờ đối chiếu sao kê — tự làm mới 15 giây/lần. */
export function PendingTransfers() {
  const [filter, setFilter] = useState('');
  const q = useQuery({
    queryKey: ['payments', { status: 'PENDING' }],
    queryFn: () => paymentsApi.list({ status: 'PENDING', pageSize: 50 }),
    refetchInterval: 15_000,
  });
  const f = filter.replace(/[\s-]/g, '').toUpperCase();
  const items = (q.data?.items ?? []).filter((p) =>
    !f || transferContent(p.paymentCode).includes(f) || p.memberName.toUpperCase().includes(filter.trim().toUpperCase()));

  return (
    <section className="card stack" aria-labelledby="pending-title" style={{ ['--gap' as string]: '14px' }}>
      <div className="row-between">
        <h2 id="pending-title" className="card-title">Chờ đối chiếu chuyển khoản</h2>
        <span className="badge badge-warn">{q.data?.items.length ?? 0} đơn</span>
      </div>
      <p className="small muted" style={{ margin: 0 }}>Gõ nội dung CK trên sao kê để tìm đúng đơn, rồi bấm xác nhận.</p>
      <div style={{ position: 'relative' }}>
        <Search size={16} aria-hidden="true" style={{ position: 'absolute', left: 12, top: 15, color: 'var(--muted)' }} />
        <label htmlFor="pending-filter" className="sr-only">Lọc theo nội dung chuyển khoản hoặc tên</label>
        <input id="pending-filter" className="input" style={{ paddingLeft: 36 }} placeholder="VD: PAY2026120019" value={filter} onChange={(e) => setFilter(e.target.value)} />
      </div>
      {q.isLoading ? <SkeletonRows rows={3} />
        : q.isError ? <ErrorBox error={q.error} onRetry={() => q.refetch()} />
        : !items.length ? <Empty title={filter ? 'Không có đơn khớp' : 'Không có đơn nào đang chờ'} />
        : items.map((p) => <PendingItem key={p.paymentId} p={p} />)}
    </section>
  );
}

function PendingItem({ p }: { p: Payment }) {
  const qc = useQueryClient();
  const toast = useToast();
  const [open, setOpen] = useState(false);
  const [ref, setRef] = useState('');
  const m = useMutation({
    mutationFn: () => paymentsApi.counter({ subscriptionId: p.subscriptionId, paymentMethod: 'BANK_TRANSFER', gatewayRef: ref.trim() || undefined }),
    onSuccess: (r) => {
      toast(`Đã xác nhận ${p.paymentCode} · ${r.invoice.invoiceNumber}`);
      qc.invalidateQueries({ queryKey: ['payments'] });
      qc.invalidateQueries({ queryKey: ['reports'] });
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });
  return (
    <div className="stack" style={{ ['--gap' as string]: '8px', padding: 14, borderRadius: 12, border: '1px solid var(--line-soft)' }}>
      <div className="row-between" style={{ flexWrap: 'nowrap' }}>
        <span className="strong mono" style={{ letterSpacing: '0.02em' }}>{transferContent(p.paymentCode)}</span>
        <span className="strong">{vnd(p.amount)}</span>
      </div>
      <div className="small muted">{p.memberName} · {p.planName} · {dmyhm(p.createdAt)}</div>
      {!open ? (
        <button type="button" className="btn btn-sm btn-outline" style={{ alignSelf: 'flex-start' }} onClick={() => setOpen(true)}>Đã nhận tiền</button>
      ) : (
        <form className="row" style={{ ['--gap' as string]: '8px' }} onSubmit={(e) => { e.preventDefault(); m.mutate(); }}>
          <label htmlFor={`ref-${p.paymentId}`} className="sr-only">Mã giao dịch ngân hàng</label>
          <input id={`ref-${p.paymentId}`} className="input" autoFocus style={{ flex: '1 1 140px', width: 'auto', height: 40 }}
            placeholder="Mã GD ngân hàng (tuỳ chọn)" value={ref} onChange={(e) => setRef(e.target.value)} />
          <button type="submit" className="btn btn-sm btn-primary" disabled={m.isPending}>{m.isPending && <Spinner />} Xác nhận</button>
          <button type="button" className="btn btn-sm btn-ghost" onClick={() => setOpen(false)}>Huỷ</button>
        </form>
      )}
    </div>
  );
}
