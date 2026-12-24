import { useEffect, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { RotateCcw, Search, Printer, X } from 'lucide-react';
import { paymentsApi, type PaymentQuery } from '../../api/endpoints';
import { errorMessage } from '../../api/client';
import type { Payment, UserResponse } from '../../api/types';
import { useAuth } from '../../auth/authStore';
import { dmy, dmyhm, initials, methodLabel, paymentStatus, vnd } from '../../lib/format';
import { invoicePath } from '../../lib/paths';
import { MemberAutocomplete } from '../../components/MemberAutocomplete';
import { Dialog, Empty, ErrorBox, SkeletonRows, Spinner, StatusBadge, useToast } from '../../components/ui';
import { PageHeader } from '../../components/kit';
import { Pager } from '../../components/Pager';

const STATUS_TABS: [PaymentQuery['status'], string][] = [['', 'Tất cả'], ['PENDING', 'Chờ TT'], ['PAID', 'Đã TT'], ['REFUNDED', 'Hoàn tiền'], ['FAILED', 'Huỷ']];

export default function PaymentsPage() {
  const auth = useAuth()!;
  const qc = useQueryClient();
  const toast = useToast();
  const isManager = auth.user.roleCode === 'CENTER_MANAGER';
  const [searchParams] = useSearchParams();
  const initialCode = searchParams.get('code') ?? '';
  const [filter, setFilter] = useState<PaymentQuery>({ status: '', paymentMethod: '', from: '', to: '', code: initialCode });
  const [codeInput, setCodeInput] = useState(initialCode);
  const [memberFilter, setMemberFilter] = useState<UserResponse>();
  const [page, setPage] = useState(1);
  const [refunding, setRefunding] = useState<Payment>();

  useEffect(() => {
    const timer = window.setTimeout(() => {
      const code = codeInput.trim();
      setFilter((f) => (f.code === code ? f : { ...f, code }));
      setPage(1);
    }, 350);
    return () => window.clearTimeout(timer);
  }, [codeInput]);

  const q = useQuery({
    queryKey: ['payments', filter, memberFilter?.userId, page],
    queryFn: () => paymentsApi.list({ ...filter, code: filter.code?.trim() || undefined, memberId: memberFilter?.userId, page, pageSize: 15 }),
    placeholderData: (p) => p,
  });
  const update = (patch: Partial<PaymentQuery>) => { setFilter((f) => ({ ...f, ...patch })); setPage(1); };

  const cancelPending = useMutation({
    mutationFn: (paymentId: number) => paymentsApi.cancel(paymentId),
    onSuccess: (p) => {
      toast(`Đã huỷ giao dịch chờ ${p.paymentCode}.`);
      qc.invalidateQueries({ queryKey: ['payments'] });
      qc.invalidateQueries({ queryKey: ['member-subs'] });
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  return (
    <main className="page">
      <PageHeader
        title={isManager ? 'Giao dịch & hoàn tiền' : 'Giao dịch'}
        description="Tra cứu theo mã đơn, trạng thái, phương thức và khoảng ngày."
      />

      <div className="stack" style={{ ['--gap' as string]: '12px' }}>
        <div className="row">
          <div style={{ position: 'relative', flex: '1 1 240px', maxWidth: 320 }}>
            <Search size={16} aria-hidden="true" style={{ position: 'absolute', left: 11, top: '50%', transform: 'translateY(-50%)', color: 'var(--muted)' }} />
            <input
              className="input"
              style={{ paddingLeft: 34, paddingRight: codeInput ? 34 : undefined }}
              placeholder="Tìm mã đơn (VD: PAY2026120019)"
              aria-label="Tìm theo mã đơn thanh toán"
              value={codeInput}
              onChange={(e) => setCodeInput(e.target.value)}
            />
            {codeInput && (
              <button type="button" className="icon-btn" aria-label="Xoá mã đơn" onClick={() => setCodeInput('')}
                style={{ position: 'absolute', right: 4, top: '50%', transform: 'translateY(-50%)' }}>
                <X size={16} />
              </button>
            )}
          </div>
          <div style={{ flex: '1 1 260px', maxWidth: 420 }}>
            {!memberFilter ? (
              <MemberAutocomplete
                placeholder="Lọc giao dịch & hoá đơn theo hội viên (tên, SĐT, mã MEM…)"
                onPick={(u) => { setMemberFilter(u); setPage(1); }}
              />
            ) : (
              <div className="row" style={{ padding: '8px 12px', borderRadius: 10, border: '1px solid var(--line)', background: 'var(--surface-2)', ['--gap' as string]: '12px', flexWrap: 'nowrap' }}>
                <span className="avatar avatar-soft" style={{ width: 28, height: 28, fontSize: 12 }}>{initials(memberFilter.fullName)}</span>
                <div style={{ flex: 1, minWidth: 0 }}>
                  <span className="strong">{memberFilter.fullName}</span>
                  <span className="small muted"> · {memberFilter.phone}</span>
                </div>
                <button type="button" className="icon-btn" aria-label="Bỏ lọc hội viên" onClick={() => { setMemberFilter(undefined); setPage(1); }}>
                  <X size={16} />
                </button>
              </div>
            )}
          </div>
          <div className="segmented" role="group" aria-label="Trạng thái">
            {STATUS_TABS.map(([v, l]) => (
              <button key={l} type="button" aria-pressed={filter.status === v} onClick={() => update({ status: v })}>{l}</button>
            ))}
          </div>
        </div>
        <div className="row">
          <label className="sr-only" htmlFor="pm">Phương thức</label>
          <select id="pm" className="select" style={{ width: 'auto' }} value={filter.paymentMethod} onChange={(e) => update({ paymentMethod: e.target.value as PaymentQuery['paymentMethod'] })}>
            <option value="">Mọi phương thức</option>
            {Object.entries(methodLabel).map(([k, l]) => <option key={k} value={k}>{l}</option>)}
          </select>
          <label className="row small strong" style={{ ['--gap' as string]: '8px' }}>Từ
            <input type="date" className="input" style={{ width: 'auto' }} value={filter.from} onChange={(e) => update({ from: e.target.value })} />
          </label>
          <label className="row small strong" style={{ ['--gap' as string]: '8px' }}>Đến
            <input type="date" className="input" style={{ width: 'auto' }} value={filter.to} onChange={(e) => update({ to: e.target.value })} />
          </label>
          {(filter.status || filter.paymentMethod || filter.from || filter.to || filter.code || memberFilter) && (
            <button type="button" className="btn btn-sm btn-ghost" onClick={() => { setCodeInput(''); setMemberFilter(undefined); update({ status: '', paymentMethod: '', from: '', to: '', code: '' }); }}>Xoá lọc</button>
          )}
        </div>
      </div>

      <section className="card card-tight" aria-busy={q.isFetching}>
        {q.isLoading ? <div style={{ padding: 16 }}><SkeletonRows rows={6} /></div>
          : q.isError ? <div style={{ padding: 16 }}><ErrorBox error={q.error} onRetry={() => q.refetch()} /></div>
          : !q.data?.items.length ? <Empty title="Không có giao dịch phù hợp" icon={<Search size={36} aria-hidden="true" />} />
          : (
            <>
              <div className="table-wrap">
                <table className="table payments-table">
                  <thead><tr><th>Thời gian</th><th>Mã</th><th>Hội viên</th><th>Gói</th><th>Phương thức</th><th>Người thu tại quầy</th><th className="num">Số tiền</th><th>Trạng thái</th><th><span className="sr-only">Thao tác</span></th></tr></thead>
                  <tbody>
                    {q.data.items.map((p) => (
                      <tr key={p.paymentId}>
                        <td className="nowrap">{dmyhm(p.paidAt ?? p.createdAt)}</td>
                        <td className="strong nowrap">{p.paymentCode}</td>
                        <td>{p.memberName}</td>
                        <td>{p.planName}</td>
                        <td className="nowrap">{methodLabel[p.paymentMethod]}{p.gatewayRef && <div className="small muted">{p.gatewayRef}</div>}</td>
                        <td>{p.recordedByName ?? '—'}</td>
                        <td className="payment-amount-status">
                          <div className="payment-summary">
                            <div>
                              <span className="payment-summary-label">Số tiền</span>
                              <strong>{vnd(p.amount)}</strong>
                              {p.status === 'REFUNDED' && p.refundedAmount != null && (
                                <div className="small muted">Đã hoàn {vnd(p.refundedAmount)}</div>
                              )}
                            </div>
                            <div>
                              <span className="payment-summary-label">Trạng thái</span>
                              <StatusBadge map={paymentStatus} value={p.status} />
                            </div>
                          </div>
                        </td>
                        <td className="payment-status-column"><StatusBadge map={paymentStatus} value={p.status} /></td>
                        <td className="right nowrap">
                          <div className="row" style={{ justifyContent: 'flex-end', ['--gap' as string]: '8px', flexWrap: 'nowrap' }}>
                            {p.invoiceId && (
                              <Link className="btn btn-sm btn-outline" to={invoicePath(auth.user.roleCode, p.paymentId)}>
                                <Printer size={14} aria-hidden="true" /> Hoá đơn
                              </Link>
                            )}
                            {p.status === 'PENDING' && (
                              <button
                                type="button"
                                className="btn btn-sm btn-ghost"
                                disabled={cancelPending.isPending}
                                onClick={() => cancelPending.mutate(p.paymentId)}
                              >
                                Huỷ đơn
                              </button>
                            )}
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
  const [amount, setAmount] = useState('');
  const preview = useQuery({
    queryKey: ['payments', 'refund-preview', payment?.paymentId],
    queryFn: () => paymentsApi.refundPreview(payment!.paymentId),
    enabled: !!payment,
  });
  const p = preview.data;
  const blocked = !!p?.blockedReason;
  // Điền sẵn số tiền đề xuất mỗi khi mở giao dịch khác.
  useEffect(() => {
    setAmount(p ? String(p.suggestedRefundAmount) : '');
  }, [p]);
  const amountNum = Number(amount);
  const amountValid = amount.trim() !== '' && Number.isFinite(amountNum) && amountNum >= 0 && amountNum <= (p?.amount ?? 0);
  const m = useMutation({
    mutationFn: () => paymentsApi.refund(payment!.paymentId, reason.trim(), Math.round(amountNum)),
    onSuccess: () => {
      toast(`Đã hoàn ${vnd(Math.round(amountNum))} cho ${payment!.paymentCode}.`);
      qc.invalidateQueries({ queryKey: ['payments'] });
      qc.invalidateQueries({ queryKey: ['reports'] });
      qc.invalidateQueries({ queryKey: ['sessions'] });
      setReason('');
      onClose();
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });
  const valid = reason.trim().length >= 5 && amountValid;
  return (
    <Dialog open={!!payment} onClose={onClose} title="Hoàn tiền giao dịch"
      actions={<>
        <button type="button" className="btn btn-ghost" onClick={onClose}>Không, giữ lại</button>
        <button type="button" className="btn btn-primary" style={{ background: 'var(--danger)' }} disabled={!valid || blocked || !p || m.isPending} onClick={() => m.mutate()}>
          {m.isPending && <Spinner />} Xác nhận hoàn {amountValid ? vnd(Math.round(amountNum)) : ''}
        </button>
      </>}>
      {payment && (
        <>
          <div className="alert alert-warn">
            Giao dịch <strong>{payment.paymentCode}</strong> của {payment.memberName} ({payment.planName}) sẽ chuyển sang
            “Đã hoàn tiền”. Thao tác này không thể hoàn tác.
          </div>
          {preview.isLoading ? <Spinner />
            : preview.error ? <div className="alert alert-danger">{errorMessage(preview.error)}</div>
            : p && (p.blockedReason ? <div className="alert alert-danger">{p.blockedReason}</div> : (
              <ul className="stack small" style={{ ['--gap' as string]: '4px', margin: 0, paddingLeft: 18 }}>
                {p.willCancelSubscription && <li>Gói <strong>{p.planName}</strong> sẽ bị huỷ.</li>}
                {p.cancelledBookings.length > 0
                  ? <li>Huỷ <strong>{p.cancelledBookings.length} buổi đã đặt</strong> chưa diễn ra: {p.cancelledBookings.slice(0, 4).map((b) => `${b.className} ${dmyhm(b.startTime)}`).join(', ')}{p.cancelledBookings.length > 4 ? '…' : ''}</li>
                  : <li>Không có buổi đã đặt nào cần huỷ.</li>}
                {p.restoredPlanName && (
                  <li>Khôi phục gói cũ <strong>{p.restoredPlanName}</strong>{' '}
                    ({p.restoredRemainingClasses != null && `còn ${p.restoredRemainingClasses} buổi, `}hết hạn {dmy(p.restoredEndDate)})
                    {p.restoredStatus === 'EXPIRED' && ' — đã quá hạn nên chuyển sang Hết hạn'}.</li>
                )}
                <li>Hội viên sẽ nhận thông báo về việc hoàn tiền.</li>
              </ul>
            ))}
          {p && !blocked && (
            <div className="stack" style={{ ['--gap' as string]: '8px' }}>
              <table className="table small" aria-label="Tính số tiền hoàn">
                <tbody>
                  <tr><td>Đã thanh toán</td><td className="right">{vnd(p.amount)}</td></tr>
                  <tr>
                    <td>
                      Phần gói chưa dùng
                      <div className="muted">
                        {p.maxClasses != null
                          ? `${p.unusedClasses ?? 0}/${p.maxClasses} buổi × ${vnd(p.planPrice)}`
                          : `${p.remainingDays ?? 0}/${p.durationDays} ngày × ${vnd(p.planPrice)}`}
                      </div>
                    </td>
                    <td className="right">{vnd(p.unusedValue)}</td>
                  </tr>
                  {p.restoredCredit > 0 && (
                    <tr>
                      <td>Trừ phần gói cũ được khôi phục<div className="muted">Đã trừ vào đơn nâng cấp, trả lại bằng gói cũ</div></td>
                      <td className="right">− {vnd(p.restoredCredit)}</td>
                    </tr>
                  )}
                  <tr><td><strong>Đề xuất hoàn</strong></td><td className="right"><strong>{vnd(p.suggestedRefundAmount)}</strong></td></tr>
                </tbody>
              </table>
              <div className="field">
                <label className="label" htmlFor="refund-amount">Số tiền hoàn (VNĐ)</label>
                <input id="refund-amount" className="input" type="number" min={0} max={p.amount} step={1000}
                  value={amount} onChange={(e) => setAmount(e.target.value)} />
                {!amountValid
                  ? <span className="field-error">Số tiền hoàn từ 0 đến {vnd(p.amount)}.</span>
                  : <span className="hint">Mặc định theo phần gói chưa dùng. Có thể chỉnh (VD trừ phí huỷ), tối đa bằng số đã thanh toán.</span>}
              </div>
            </div>
          )}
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