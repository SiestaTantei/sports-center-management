import { useEffect, useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Check, CheckCircle2, Copy, ExternalLink, QrCode, RotateCcw, XCircle } from 'lucide-react';
import { membershipApi, paymentsApi } from '../../api/endpoints';
import { ApiError, errorMessage } from '../../api/client';
import type { Checkout, Plan } from '../../api/types';
import { addDays, dmy, parseBenefits, parseDateOnly, vnd } from '../../lib/format';
import { invoicePath } from '../../lib/paths';
import { ErrorBox, Skeleton, Spinner, useCopy, useCountdown, useToast } from '../../components/ui';

type Step = 'select' | 'pay' | 'paid' | 'failed';

export default function MemberPlans() {
  const qc = useQueryClient();
  const toast = useToast();
  const copy = useCopy();
  const plans = useQuery({ queryKey: ['plans'], queryFn: membershipApi.plans, staleTime: 5 * 60_000 });
  const sub = useQuery({ queryKey: ['my-subscription'], queryFn: membershipApi.mySubscription, retry: false });
  const mine = useQuery({ queryKey: ['my-payments'], queryFn: () => paymentsApi.mine(1, 5) });

  const [planId, setPlanId] = useState<number>();
  const [checkout, setCheckout] = useState<Checkout>();
  const [step, setStep] = useState<Step>('select');

  const activePlans = useMemo(() => (plans.data ?? []).filter((p) => p.isActive), [plans.data]);
  const selected = activePlans.find((p) => p.planId === planId);
  const pendingOrder = mine.data?.items.find((p) => p.status === 'PENDING' && p.paymentMethod === 'ONLINE_GATEWAY');

  // Mặc định chọn gói đang dùng (gia hạn), không có thì gói đầu.
  useEffect(() => {
    if (planId || !activePlans.length) return;
    setPlanId(pendingOrder?.planId ?? sub.data?.planId ?? activePlans[0].planId);
  }, [activePlans, sub.data, pendingOrder, planId]);

  // Ngày dự kiến: nối tiếp gói đang chạy (giống logic backend).
  const startDate = sub.data ? addDays(parseDateOnly(sub.data.endDate), 1) : new Date();
  const endDate = selected ? addDays(startDate, selected.durationDays - 1) : undefined;

  const start = useMutation({
    mutationFn: (id: number) => paymentsApi.checkout(id),
    onSuccess: (c) => {
      setCheckout(c);
      setStep('pay');
      qc.invalidateQueries({ queryKey: ['my-payments'] });
      if (c.isExistingOrder) toast('Đã mở lại đơn đang chờ của bạn.');
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  // Theo dõi trạng thái đơn mỗi 2 giây cho tới khi có kết quả.
  const poll = useQuery({
    queryKey: ['payment', checkout?.paymentId],
    queryFn: () => paymentsApi.get(checkout!.paymentId),
    enabled: step === 'pay' && !!checkout,
    refetchInterval: 2000,
    refetchIntervalInBackground: true,
  });
  useEffect(() => {
    const s = poll.data?.status;
    if (step !== 'pay' || !s || s === 'PENDING') return;
    setStep(s === 'PAID' ? 'paid' : 'failed');
    qc.invalidateQueries({ queryKey: ['my-subscription'] });
    qc.invalidateQueries({ queryKey: ['my-payments'] });
  }, [poll.data?.status, step, qc]);

  const cancel = useMutation({
    mutationFn: () => paymentsApi.cancel(checkout!.paymentId),
    onSuccess: () => { toast('Đã huỷ đơn.'); setCheckout(undefined); setStep('select'); qc.invalidateQueries({ queryKey: ['my-payments'] }); },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const countdown = useCountdown(step === 'pay' ? checkout?.expiresAt : undefined);
  const locked = step !== 'select';

  return (
    <main className="page">
      <div className="page-head">
        <div>
          <h1 className="page-title">{sub.data ? 'Gia hạn gói tập' : 'Chọn gói tập'}</h1>
          <p className="page-sub">
            {sub.data ? <>Gói hiện tại dùng đến <strong>{dmy(sub.data.endDate)}</strong>. Gói mới sẽ nối tiếp, không mất ngày.</>
              : 'Chọn gói phù hợp, thanh toán bằng QR và gói được kích hoạt ngay.'}
          </p>
        </div>
        <ol className="row no-print" aria-label="Các bước" style={{ listStyle: 'none', margin: 0, padding: 0, ['--gap' as string]: '6px' }}>
          {[['select', '1 · Chọn gói'], ['pay', '2 · Thanh toán'], ['paid', '3 · Hoàn tất']].map(([k, l]) => (
            <li key={k} className={`badge ${step === k || (k === 'pay' && step === 'failed') ? 'badge-lime' : 'badge-neutral'}`}
              aria-current={step === k ? 'step' : undefined} style={{ fontSize: 13, padding: '6px 12px' }}>{l}</li>
          ))}
        </ol>
      </div>

      {pendingOrder && step === 'select' && (
        <div className="alert alert-warn">
          <span className="pulse-dot" aria-hidden="true" style={{ marginTop: 5 }} />
          <span style={{ flex: 1 }}>Bạn còn đơn <strong>{pendingOrder.planName}</strong> chưa thanh toán. Mở lại để quét mã, không tạo đơn mới.</span>
          <button type="button" className="btn btn-sm btn-ghost" disabled={start.isPending}
            onClick={() => { setPlanId(pendingOrder.planId); start.mutate(pendingOrder.planId); }}>Mở lại đơn</button>
        </div>
      )}

      <div className="split">
        <section className="main stack" aria-labelledby="ds-goi">
          <h2 id="ds-goi" className="sr-only">Danh sách gói</h2>
          {plans.isLoading ? <div className="grid-auto"><Skeleton h={180} /><Skeleton h={180} /><Skeleton h={180} /></div>
            : plans.isError ? <ErrorBox error={plans.error} onRetry={() => plans.refetch()} />
            : (
              <div className="grid-auto" role="radiogroup" aria-label="Gói tập" style={{ ['--min' as string]: '240px' }}>
                {activePlans.map((p) => (
                  <PlanCard key={p.planId} plan={p} checked={p.planId === planId} current={p.planId === sub.data?.planId}
                    disabled={locked && p.planId !== planId} onPick={() => !locked && setPlanId(p.planId)} />
                ))}
              </div>
            )}
        </section>

        <aside className="side stack">
          <section className="card stack" aria-labelledby="tom-tat" style={{ ['--gap' as string]: '14px' }}>
            <h2 id="tom-tat" className="card-title">Tóm tắt đơn</h2>
            {selected ? (
              <dl style={{ margin: 0, display: 'grid', gridTemplateColumns: 'auto 1fr', gap: '10px 16px' }}>
                <dt className="muted">Gói</dt><dd className="right strong" style={{ margin: 0 }}>{selected.name}</dd>
                <dt className="muted">Bắt đầu</dt><dd className="right strong" style={{ margin: 0 }}>{checkout ? dmy(checkout.expectedStartDate) : dmy(startDate)}</dd>
                <dt className="muted">Kết thúc</dt><dd className="right strong" style={{ margin: 0 }}>{checkout ? dmy(checkout.expectedEndDate) : dmy(endDate)}</dd>
                <dt className="muted">Số buổi</dt><dd className="right strong" style={{ margin: 0 }}>{selected.maxClasses ? `${selected.maxClasses} buổi` : 'Không giới hạn'}</dd>
              </dl>
            ) : <Skeleton h={100} />}
            <div style={{ height: 1, background: 'var(--line-soft)' }} />
            <div className="row-between">
              <span className="strong">Tổng thanh toán</span>
              <span style={{ fontSize: 26, fontWeight: 800 }}>{vnd(selected?.price)}</span>
            </div>
            {step === 'select' && (
              <button type="button" className="btn btn-primary btn-lg" disabled={!selected || start.isPending} onClick={() => selected && start.mutate(selected.planId)}>
                {start.isPending ? <Spinner /> : <QrCode size={18} aria-hidden="true" />} Thanh toán bằng QR
              </button>
            )}
          </section>

          {step === 'pay' && checkout && (
            <section className="card stack" aria-labelledby="qr-title" style={{ ['--gap' as string]: '14px' }}>
              <div className="row-between">
                <h2 id="qr-title" className="card-title">Quét mã để thanh toán</h2>
                {countdown.left > 0
                  ? <span className="small strong" style={{ color: 'var(--warn)' }}>Giữ đơn {countdown.text}</span>
                  : <span className="badge badge-danger">Đã quá hạn</span>}
              </div>
              <img src={checkout.qrCodeDataUrl} alt={`Mã QR thanh toán ${vnd(checkout.amount)} cho đơn ${checkout.paymentCode}`}
                style={{ width: '100%', maxWidth: 260, alignSelf: 'center', border: '1px solid var(--line)', borderRadius: 12, padding: 8, background: '#fff' }} />

              {checkout.bankTransfer ? (
                <dl className="stack" style={{ margin: 0, ['--gap' as string]: '8px' }}>
                  <CopyRow label="Ngân hàng" value={checkout.bankTransfer.bankName} />
                  <CopyRow label="Số tài khoản" value={checkout.bankTransfer.accountNo} onCopy={copy} />
                  <CopyRow label="Chủ tài khoản" value={checkout.bankTransfer.accountName} />
                  <CopyRow label="Số tiền" value={vnd(checkout.bankTransfer.amount)} copyValue={String(checkout.bankTransfer.amount)} onCopy={copy} />
                  <CopyRow label="Nội dung CK" value={checkout.bankTransfer.transferContent} onCopy={copy} highlight />
                </dl>
              ) : checkout.payUrl && (
                <a href={checkout.payUrl} target="_blank" rel="noreferrer" className="btn btn-dark">
                  <ExternalLink size={18} aria-hidden="true" /> Mở trang thanh toán
                </a>
              )}

              <div className="alert alert-warn" role="status">
                <span className="pulse-dot" aria-hidden="true" style={{ marginTop: 5 }} />
                <span>
                  {checkout.bankTransfer
                    ? 'Chuyển khoản đúng nội dung. Lễ tân xác nhận xong, trang sẽ tự cập nhật.'
                    : 'Đang chờ thanh toán… trang tự cập nhật khi nhận được tiền.'}
                </span>
              </div>
              <button type="button" className="btn btn-ghost" disabled={cancel.isPending} onClick={() => cancel.mutate()}>
                {cancel.isPending && <Spinner />} Huỷ đơn & chọn gói khác
              </button>
            </section>
          )}

          {step === 'paid' && checkout && (
            <section className="card card-dark stack" role="status" style={{ ['--gap' as string]: '12px' }}>
              <CheckCircle2 size={44} color="var(--lime)" aria-hidden="true" />
              <h2 style={{ fontSize: 22, fontWeight: 800 }}>Thanh toán thành công!</h2>
              <p className="muted" style={{ margin: 0 }}>
                {poll.data?.planName} đã kích hoạt: {dmy(poll.data?.subscriptionStartDate)} – {dmy(poll.data?.subscriptionEndDate)}.
              </p>
              <Link to={invoicePath('MEMBER', checkout.paymentId)} className="btn btn-lime">Xem hoá đơn</Link>
              <Link to="/app" className="btn btn-on-dark">Về trang tổng quan</Link>
            </section>
          )}

          {step === 'failed' && (
            <section className="card stack" role="alert">
              <XCircle size={40} color="var(--danger)" aria-hidden="true" />
              <h2 className="card-title">Thanh toán chưa thành công</h2>
              <p className="muted" style={{ margin: 0 }}>Đơn đã bị huỷ hoặc quá hạn. Bạn chưa bị trừ tiền cho đơn này.</p>
              <button type="button" className="btn btn-primary" onClick={() => { setCheckout(undefined); setStep('select'); }}>
                <RotateCcw size={18} aria-hidden="true" /> Thử lại
              </button>
            </section>
          )}

          {poll.error instanceof ApiError && step === 'pay' && <ErrorBox error={poll.error} />}
        </aside>
      </div>
    </main>
  );
}

function PlanCard({ plan, checked, current, disabled, onPick }: {
  plan: Plan; checked: boolean; current: boolean; disabled: boolean; onPick: () => void;
}) {
  const benefits = parseBenefits(plan.benefits).slice(0, 3);
  return (
    <button type="button" role="radio" aria-checked={checked} disabled={disabled} onClick={onPick} className="choice"
      style={{ padding: 20, gap: 8, borderRadius: 14, boxShadow: checked ? '0 0 0 4px #dcede5' : undefined }}>
      <span className="row-between">
        <span className="small strong muted" style={{ letterSpacing: '0.05em' }}>{plan.code}</span>
        {current && <span className="badge badge-lime">Đang dùng</span>}
      </span>
      <span style={{ fontSize: 18, fontWeight: 800, lineHeight: 1.3 }}>{plan.name}</span>
      <span style={{ fontSize: 26, fontWeight: 800 }}>{vnd(plan.price)}</span>
      <span className="small muted">{plan.durationDays} ngày · {plan.maxClasses ? `${plan.maxClasses} buổi` : 'không giới hạn buổi'}</span>
      {benefits.length > 0 && (
        <ul style={{ margin: 0, padding: 0, listStyle: 'none', display: 'grid', gap: 4 }}>
          {benefits.map((b) => (
            <li key={b} className="small" style={{ display: 'flex', gap: 6 }}><Check size={15} color="var(--primary)" aria-hidden="true" style={{ flex: 'none', marginTop: 2 }} />{b}</li>
          ))}
        </ul>
      )}
    </button>
  );
}

function CopyRow({ label, value, copyValue, onCopy, highlight }: {
  label: string; value: string; copyValue?: string; onCopy?: (v: string, l?: string) => void; highlight?: boolean;
}) {
  return (
    <div className="row-between" style={{ flexWrap: 'nowrap', padding: highlight ? '10px 12px' : 0, borderRadius: 10, background: highlight ? 'var(--warn-soft)' : undefined }}>
      <div style={{ minWidth: 0 }}>
        <dt className="small muted">{label}</dt>
        <dd style={{ margin: 0, fontWeight: highlight ? 800 : 700, fontSize: highlight ? 17 : 15, letterSpacing: highlight ? '0.03em' : undefined, wordBreak: 'break-all' }}>{value}</dd>
      </div>
      {onCopy && (
        <button type="button" className="icon-btn" aria-label={`Sao chép ${label}`} title="Sao chép" onClick={() => onCopy(copyValue ?? value, `Đã chép ${label.toLowerCase()}`)}>
          <Copy size={16} />
        </button>
      )}
    </div>
  );
}
