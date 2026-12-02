import { useParams, useNavigate } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { ArrowLeft, Printer } from 'lucide-react';
import { paymentsApi } from '../../api/endpoints';
import { BrandMark, ErrorBox, Skeleton } from '../../components/ui';
import { dmy, dmyhm, methodLabel, vnd } from '../../lib/format';
import type { Invoice } from '../../api/types';

export default function InvoicePage() {
  const { paymentId } = useParams();
  const navigate = useNavigate();
  const id = Number(paymentId);
  const inv = useQuery({ queryKey: ['invoice', id], queryFn: () => paymentsApi.invoice(id), enabled: id > 0 });

  return (
    <main className="page" style={{ maxWidth: 860 }}>
      <div className="row-between no-print">
        <button type="button" className="btn btn-ghost btn-sm" onClick={() => navigate(-1)}><ArrowLeft size={16} aria-hidden="true" /> Quay lại</button>
        <button type="button" className="btn btn-primary" onClick={() => window.print()} disabled={!inv.data}>
          <Printer size={18} aria-hidden="true" /> In / Lưu PDF
        </button>
      </div>
      {inv.isLoading ? <div className="card stack"><Skeleton h={40} w="50%" /><Skeleton h={120} /><Skeleton h={80} /></div>
        : inv.isError ? <ErrorBox error={inv.error} onRetry={() => inv.refetch()} />
        : inv.data && <InvoiceDocument inv={inv.data} />}
    </main>
  );
}

export function InvoiceDocument({ inv }: { inv: Invoice }) {
  return (
    <article className="card stack" aria-labelledby="inv-title" style={{ ['--gap' as string]: '24px', padding: 'clamp(20px, 4vw, 40px)' }}>
      <header className="row-between" style={{ alignItems: 'flex-start' }}>
        <div className="row" style={{ ['--gap' as string]: '10px' }}>
          <BrandMark dark size={36} />
          <div>
            <div style={{ fontWeight: 800, fontSize: 18 }}>Nexus Sports Center</div>
            <div className="small muted">Hoá đơn dịch vụ thể thao</div>
          </div>
        </div>
        <div className="right">
          <h1 id="inv-title" style={{ fontSize: 26, fontWeight: 800, letterSpacing: '0.04em' }}>HOÁ ĐƠN</h1>
          <div className="strong">{inv.invoiceNumber}</div>
          <div className="small muted">Ngày xuất: {dmyhm(inv.issuedAt)}</div>
        </div>
      </header>

      <div className="grid-auto" style={{ ['--min' as string]: '220px', padding: 18, borderRadius: 12, background: 'var(--surface-2)' }}>
        <div className="stack" style={{ ['--gap' as string]: '2px' }}>
          <span className="eyebrow">Khách hàng</span>
          <strong style={{ fontSize: 17 }}>{inv.customer.fullName}</strong>
          {inv.customer.phone && <span>{inv.customer.phone}</span>}
          {inv.customer.email && <span>{inv.customer.email}</span>}
          {inv.customer.memberCode && <span className="muted">Mã hội viên: {inv.customer.memberCode}</span>}
        </div>
        <div className="stack" style={{ ['--gap' as string]: '2px' }}>
          <span className="eyebrow">Thanh toán</span>
          <span>Mã giao dịch: <strong>{inv.paymentCode}</strong></span>
          <span>Phương thức: {methodLabel[inv.paymentMethod]}</span>
          <span className="badge badge-success" style={{ alignSelf: 'flex-start', marginTop: 4 }}>ĐÃ THANH TOÁN</span>
        </div>
      </div>

      <div className="table-wrap">
        <table className="table" style={{ minWidth: 560 }}>
          <thead><tr style={{ borderBottom: '2px solid var(--ink)' }}><th>Gói dịch vụ</th><th>Thời hạn</th><th className="num">SL</th><th className="num">Đơn giá</th><th className="num">Thành tiền</th></tr></thead>
          <tbody>
            {inv.lineItems.map((li, i) => (
              <tr key={i}>
                <td>
                  <div className="strong">{li.planName}</div>
                  <div className="small muted">{li.planCode} · {li.durationDays} ngày · {li.maxClasses ? `${li.maxClasses} buổi` : 'không giới hạn buổi'}</div>
                </td>
                <td className="nowrap">{dmy(li.startDate)} – {dmy(li.endDate)}</td>
                <td className="num">{li.qty}</td>
                <td className="num">{vnd(li.unitPrice)}</td>
                <td className="num strong">{vnd(li.unitPrice * li.qty)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      <dl style={{ margin: '0 0 0 auto', width: '100%', maxWidth: 320, display: 'grid', gridTemplateColumns: '1fr auto', gap: '8px 16px' }}>
        <dt className="muted">Tạm tính</dt><dd className="right" style={{ margin: 0 }}>{vnd(inv.subtotal)}</dd>
        <dt className="muted">Giảm giá</dt><dd className="right" style={{ margin: 0 }}>{vnd(inv.discountAmount)}</dd>
        <dt className="strong" style={{ fontSize: 17, paddingTop: 10, borderTop: '1px solid var(--line)' }}>Tổng cộng</dt>
        <dd className="right" style={{ margin: 0, fontSize: 22, fontWeight: 800, paddingTop: 10, borderTop: '1px solid var(--line)' }}>{vnd(inv.totalAmount)}</dd>
      </dl>

      <footer className="small muted" style={{ paddingTop: 16, borderTop: '1px dashed var(--field)' }}>
        Hoá đơn ghi nhận thông tin khách hàng và gói tại thời điểm thanh toán. Yêu cầu hoàn tiền vui lòng liên hệ quầy lễ tân kèm mã hoá đơn.
      </footer>
    </article>
  );
}
