import { useEffect, useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ArrowUpRight, CalendarDays, Check, CheckCircle2, Copy, ExternalLink, QrCode, RotateCcw, XCircle } from 'lucide-react';
import { membershipApi, paymentsApi } from '../../api/endpoints';
import { ApiError, errorMessage } from '../../api/client';
import type { Checkout, Plan, Subscription } from '../../api/types';
import { addDays, daysBetween, dmy, parseBenefits, parseDateOnly, vnd } from '../../lib/format';
import { invoicePath } from '../../lib/paths';
import { ErrorBox, Skeleton, Spinner, useCopy, useCountdown, useToast } from '../../components/ui';
import { PageHeader, SectionHead, Stepper } from '../../components/kit';

type Step = 'select' | 'pay' | 'paid' | 'failed';
const STEP_INDEX: Record<Step, number> = { select: 0, pay: 1, failed: 1, paid: 2 };

/** 30 ngày → "1 tháng", 90 → "3 tháng", 365 → "12 tháng"; còn lại giữ "N ngày". */
export function durationLabel(days: number) {
  const m = Math.round(days / 30);
  return m >= 1 && Math.abs(days - m * 30) <= Math.max(2, m) ? `${m} tháng` : `${days} ngày`;
}
const months = (p: Plan) => Math.max(1, Math.round(p.durationDays / 30));
const perMonth = (p: Plan) => p.price / months(p);

/**
 * % tiết kiệm so với gói 1 tháng CÙNG LOẠI (cùng giới hạn buổi/tháng hoặc cùng "không giới hạn").
 * Chỉ tính khi có gói 1 tháng cùng loại để so — không bịa ra con số.
 */
function savings(plans: Plan[]) {
  const kind = (p: Plan) => (p.maxClasses == null ? 'unl' : `c${Math.round(p.maxClasses / months(p))}`);
  const base = new Map<string, number>();
  plans.filter((p) => months(p) === 1).forEach((p) => base.set(kind(p), Math.max(base.get(kind(p)) ?? 0, p.price)));
  const out = new Map<number, number>();
  plans.forEach((p) => {
    const b = base.get(kind(p));
    if (!b || months(p) === 1) return;
    const pct = Math.round((1 - perMonth(p) / b) * 100);
    if (pct > 0) out.set(p.planId, pct);
  });
  return out;
}

export default function MemberPlans() {
  const qc = useQueryClient();
  const toast = useToast();
  const plans = useQuery({ queryKey: ['plans'], queryFn: membershipApi.plans, staleTime: 5 * 60_000 });
  const sub = useQuery({ queryKey: ['my-subscription'], queryFn: membershipApi.mySubscription, retry: false });
  const mine = useQuery({ queryKey: ['my-payments'], queryFn: () => paymentsApi.mine(1, 5) });

  const [planId, setPlanId] = useState<number>();
  const [checkout, setCheckout] = useState<Checkout>();
  const [step, setStep] = useState<Step>('select');
  // Hình thức khi đang có gói: 'extend' = nối tiếp sau gói hiện tại; 'upgrade' = nâng cấp thay thế ngay (trừ credit).
  const [mode, setMode] = useState<'extend' | 'upgrade'>('extend');

  const activePlans = useMemo(() => (plans.data ?? []).filter((p) => p.isActive)
    .sort((a, b) => a.durationDays - b.durationDays || a.price - b.price), [plans.data]);
  const save = useMemo(() => savings(activePlans), [activePlans]);
  const best = [...save.entries()].sort((a, b) => b[1] - a[1])[0]?.[0];
  const selected = activePlans.find((p) => p.planId === planId);
  const pendingOrder = mine.data?.items.find((p) => p.status === 'PENDING' && p.paymentMethod === 'ONLINE_GATEWAY');
  const current = sub.data;

  // Gói hiện tại (để tính credit khi nâng cấp) — tra trong danh sách gói đang bán.
  const currentPlan = useMemo(
    () => activePlans.find((p) => p.planId === current?.planId),
    [activePlans, current],
  );
  // Nâng cấp = chọn gói có giá cao hơn gói đang dùng.
  const upgrade = useMemo(() => {
    if (!current || !currentPlan || !selected) return null;
    if (selected.planId === current.planId) return null;
    if (selected.price <= currentPlan.price) return null;

    const oldMax = currentPlan.maxClasses ?? null;
    const rem = current.remainingClasses ?? null;
    let credit = 0;
    if (oldMax && oldMax > 0 && rem != null && rem > 0) {
      // Gói giới hạn buổi: theo số buổi còn lại.
      credit = (currentPlan.price / oldMax) * rem;
    } else if (currentPlan.durationDays > 0) {
      // Gói không giới hạn buổi: quy đổi theo số ngày còn lại (khớp backend).
      const now = new Date();
      now.setHours(0, 0, 0, 0);
      const end = parseDateOnly(current.endDate);
      const totalDays = currentPlan.durationDays;
      let remainingDays = Math.floor((end.getTime() - now.getTime()) / 86_400_000) + 1;
      if (remainingDays < 0) remainingDays = 0;
      if (remainingDays > totalDays) remainingDays = totalDays;
      credit = (currentPlan.price * remainingDays) / totalDays;
    }
    credit = Math.min(Math.max(credit, 0), currentPlan.price);
    const amountDue = Math.max(0, selected.price - credit);
    return { credit, amountDue };
  }, [current, currentPlan, selected]);

  // Mặc định chọn gói đang dùng (gia hạn), không có thì gói đầu.
  useEffect(() => {
    if (planId || !activePlans.length) return;
    setPlanId(pendingOrder?.planId ?? current?.planId ?? activePlans[0].planId);
  }, [activePlans, current, pendingOrder, planId]);

  // Ngày dự kiến: nối tiếp gói đang chạy (giống logic backend).
  const today = new Date();
  const startDate = current ? addDays(parseDateOnly(current.endDate), 1) : new Date();

  // Chỉ được NÂNG CẤP khi chọn gói giá cao hơn gói đang dùng (khớp điều kiện backend).
  const canUpgrade = !!upgrade;
  const isUpgrade = mode === 'upgrade' && canUpgrade;
  // Ngày & số tiền hiệu lực theo hình thức đang chọn.
  const effStart = isUpgrade ? today : startDate;
  const effEnd = selected ? addDays(effStart, selected.durationDays - 1) : undefined;
  const effAmount = isUpgrade ? upgrade!.amountDue : selected?.price;

  // Chọn gói không đủ điều kiện nâng cấp → quay lại chế độ nối gói.
  useEffect(() => { if (!canUpgrade) setMode('extend'); }, [canUpgrade]);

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

  // Nâng cấp gói: gọi API upgrade (tính credit + tạo gói mới), sau đó nếu còn chênh lệch thì mở QR thu phần chênh lệch.
  const upgradeNow = useMutation({
    mutationFn: () => membershipApi.upgradeMySubscription(selected!.planId),
    onSuccess: async (r) => {
      qc.invalidateQueries({ queryKey: ['my-subscription'] });
      qc.invalidateQueries({ queryKey: ['my-payments'] });
      if (r.amountDue <= 0) {
        toast(`Đã nâng cấp lên ${r.newPlanName}. Không cần trả thêm.`);
        setStep('select');
        return;
      }
      try {
        // Đơn chênh lệch đã được tạo sẵn với đúng số tiền → checkout sẽ tái sử dụng đơn này.
        const c = await paymentsApi.checkout(selected!.planId);
        setCheckout(c);
        setStep('pay');
      } catch (e) {
        toast(errorMessage(e), 'error');
      }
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
  const busy = start.isPending || upgradeNow.isPending;
  const pay = () => {
    if (!selected) return;
    if (isUpgrade) upgradeNow.mutate();
    else start.mutate(selected.planId);
  };

  return (
    <main className={`page plans-page${step === 'select' ? ' has-paybar' : ''}`}>
      <PageHeader title="Gói tập"
        description={current ? 'Gia hạn hoặc nâng cấp — gói mới nối tiếp gói hiện tại, không mất ngày.' : 'Chọn gói phù hợp, thanh toán bằng QR và gói được kích hoạt ngay.'}
        actions={<Stepper steps={['Chọn gói', 'Thanh toán', 'Hoàn tất']} current={STEP_INDEX[step]} error={step === 'failed'} />} />

      {pendingOrder && step === 'select' && (
        <div className="alert alert-warn" style={{ alignItems: 'center', flexWrap: 'wrap' }}>
          <span style={{ flex: 1, minWidth: 220 }}>Bạn còn đơn <strong>{pendingOrder.planName}</strong> chưa thanh toán. Mở lại để quét mã, không tạo đơn mới.</span>
          <button type="button" className="btn btn-sm btn-secondary" disabled={start.isPending}
            onClick={() => { setPlanId(pendingOrder.planId); start.mutate(pendingOrder.planId); }}>Mở lại đơn</button>
        </div>
      )}

      {current && <CurrentPlan s={current} />}

      <div className="split plans-split">
        <section className="main" aria-labelledby="ds-goi">
          <SectionHead id="ds-goi" title={current ? 'Gia hạn hoặc nâng cấp' : 'Chọn gói'}
            description="Với gói giới hạn buổi, mỗi lần đặt lớp trừ 1 lượt." />
          {plans.isLoading ? <div className="plan-grid"><Skeleton h={300} /><Skeleton h={300} /><Skeleton h={300} /></div>
            : plans.isError ? <ErrorBox error={plans.error} onRetry={() => plans.refetch()} />
            : (
              <div className="plan-grid" role="radiogroup" aria-label="Gói tập">
                {activePlans.map((p) => (
                  <PlanOption key={p.planId} plan={p} checked={p.planId === planId} current={p.planId === current?.planId}
                    saving={save.get(p.planId)} best={p.planId === best}
                    disabled={locked && p.planId !== planId} onPick={() => !locked && setPlanId(p.planId)} />
                ))}
              </div>
            )}
        </section>

        <aside className="side plans-side">
          <section className="card stack" aria-labelledby="tom-tat" style={{ ['--gap' as string]: '16px' }}>
            <h2 id="tom-tat" className="card-title">Tóm tắt đơn</h2>
            {canUpgrade && step === 'select' && (
              <div className="segmented" role="group" aria-label="Hình thức thanh toán">
                <button type="button" aria-pressed={mode === 'extend'} onClick={() => setMode('extend')}>
                  <CalendarDays size={15} aria-hidden="true" style={{ verticalAlign: -3 }} /> Nối gói
                </button>
                <button type="button" aria-pressed={mode === 'upgrade'} onClick={() => setMode('upgrade')}>
                  <ArrowUpRight size={15} aria-hidden="true" style={{ verticalAlign: -3 }} /> Nâng cấp
                </button>
              </div>
            )}
            {selected ? (
              <>
                <dl className="sum-dl">
                  <dt>Gói</dt><dd>{selected.name}</dd>
                  <dt>Thời hạn</dt><dd>{durationLabel(selected.durationDays)} · {selected.maxClasses ? `${selected.maxClasses} buổi` : 'không giới hạn buổi'}</dd>
                  <dt>Bắt đầu</dt><dd>{checkout ? dmy(checkout.expectedStartDate) : dmy(effStart)}</dd>
                  <dt>Kết thúc</dt><dd>{checkout ? dmy(checkout.expectedEndDate) : dmy(effEnd)}</dd>
                  {isUpgrade && <><dt>Gói cũ còn lại</dt><dd>−{vnd(upgrade!.credit)}</dd></>}
                </dl>
                {isUpgrade
                  ? <p className="sum-note"><ArrowUpRight size={15} aria-hidden="true" /> Nâng cấp — gói mới hiệu lực từ hôm nay, trừ phần còn lại của gói cũ.</p>
                  : current && <p className="sum-note"><CalendarDays size={15} aria-hidden="true" /> Nối gói — gói mới bắt đầu {dmy(startDate)}, sau khi gói hiện tại kết thúc.</p>}
              </>
            ) : <Skeleton h={100} />}
            <div className="sum-total">
              <span>{isUpgrade ? 'Cần trả thêm' : 'Tổng thanh toán'}</span>
              <b>{vnd(effAmount)}</b>
            </div>
            {step === 'select' && (
              <button type="button" className={`btn btn-lg sum-pay ${isUpgrade ? 'btn-upgrade' : 'btn-primary'}`} disabled={!selected || busy} aria-busy={busy || undefined} onClick={pay}>
                {busy ? <Spinner /> : isUpgrade ? <ArrowUpRight size={18} aria-hidden="true" /> : <QrCode size={18} aria-hidden="true" />} {isUpgrade ? 'Nâng cấp gói' : current ? 'Gia hạn & thanh toán' : 'Thanh toán bằng QR'}
              </button>
            )}
          </section>

          {step === 'pay' && checkout && (
            <PayPanel checkout={checkout} countdownLeft={countdown.left} countdownText={countdown.text}
              cancelling={cancel.isPending} onCancel={() => cancel.mutate()} />
          )}

          {step === 'paid' && checkout && (
            <section className="card result-card success" role="status">
              <CheckCircle2 size={40} aria-hidden="true" />
              <h2 className="section-title">Thanh toán thành công</h2>
              <p className="muted">{poll.data?.planName} đã kích hoạt: {dmy(poll.data?.subscriptionStartDate)} – {dmy(poll.data?.subscriptionEndDate)}.</p>
              <Link to={invoicePath('MEMBER', checkout.paymentId)} className="btn btn-primary">Xem hoá đơn</Link>
              <Link to="/app" className="btn btn-secondary">Về Tổng quan</Link>
            </section>
          )}

          {step === 'failed' && (
            <section className="card result-card danger" role="alert">
              <XCircle size={40} aria-hidden="true" />
              <h2 className="section-title">Thanh toán chưa thành công</h2>
              <p className="muted">Đơn đã bị huỷ hoặc quá hạn. Bạn chưa bị trừ tiền cho đơn này.</p>
              <button type="button" className="btn btn-primary" onClick={() => { setCheckout(undefined); setStep('select'); }}>
                <RotateCcw size={18} aria-hidden="true" /> Thử lại
              </button>
            </section>
          )}

          {poll.error instanceof ApiError && step === 'pay' && <ErrorBox error={poll.error} />}
        </aside>
      </div>

      {/* Mobile: thanh thanh toán dính đáy, nằm trên thanh điều hướng */}
      {step === 'select' && selected && (
        <div className="paybar" aria-label="Thanh toán">
          <div className="pb-tx">
            <strong>{selected.name}</strong>
            <span>{vnd(effAmount)}{isUpgrade ? ' · nâng cấp' : current ? ` · nối gói từ ${startDate.getDate()}/${startDate.getMonth() + 1}` : ''}</span>
          </div>
          <button type="button" className={`btn ${isUpgrade ? 'btn-upgrade' : 'btn-primary'}`} disabled={busy} aria-busy={busy || undefined} onClick={pay}>
            {busy ? <Spinner /> : isUpgrade ? <ArrowUpRight size={18} aria-hidden="true" /> : <QrCode size={18} aria-hidden="true" />} {isUpgrade ? 'Nâng cấp' : 'Thanh toán'}
          </button>
        </div>
      )}
    </main>
  );
}

function CurrentPlan({ s }: { s: Subscription }) {
  const daysLeft = Math.max(0, daysBetween(new Date(), parseDateOnly(s.endDate)) + 1);
  const frozen = s.status === 'FROZEN';
  return (
    <section className="card current-plan" aria-labelledby="goi-hien-tai">
      <div className="cp-main">
        <span className="eyebrow">Gói hiện tại</span>
        <h2 id="goi-hien-tai" className="card-title">{s.planName}</h2>
        <span className="muted small">{dmy(s.startDate)} – {dmy(s.endDate)}</span>
      </div>
      <dl className="cp-facts">
        <div><dt>Còn lại</dt><dd>{daysLeft} <small>ngày</small></dd></div>
        <div><dt>Buổi còn lại</dt><dd>{s.remainingClasses == null ? 'Không giới hạn' : <>{s.remainingClasses} <small>buổi</small></>}</dd></div>
        <div><dt>Trạng thái</dt><dd>
          {frozen ? <span className="badge badge-info">Tạm dừng</span>
            : daysLeft <= 7 ? <span className="badge badge-warn">Sắp hết hạn</span>
            : <span className="badge badge-success">Đang hoạt động</span>}
        </dd></div>
      </dl>
    </section>
  );
}

/**
 * Quyền lợi trên thẻ gói: ưu tiên danh sách quản lý nhập; gói chưa nhập thì dùng phần Mô tả,
 * chưa có cả mô tả thì tự ghi từ dữ liệu thật của gói ⇒ thẻ không bao giờ trống.
 */
function planBenefits(plan: Plan): string[] {
  const listed = parseBenefits(plan.benefits).slice(0, 4);
  if (listed.length) return listed;
  if (plan.description?.trim()) return [plan.description.trim()];
  return [
    plan.maxClasses
      ? `Tối đa ${plan.maxClasses} buổi lớp nhóm trong ${plan.durationDays} ngày`
      : `Đặt lớp không giới hạn số buổi trong ${plan.durationDays} ngày`,
    'Tham gia tất cả bộ môn của trung tâm',
  ];
}

function PlanOption({ plan, checked, current, saving, best, disabled, onPick }: {
  plan: Plan; checked: boolean; current: boolean; saving?: number; best: boolean; disabled: boolean; onPick: () => void;
}) {
  const benefits = planBenefits(plan);
  const m = months(plan);
  return (
    <button type="button" role="radio" aria-checked={checked} disabled={disabled} onClick={onPick} className="plan-opt">
      <span className="po-top">
        <span className="po-badges">
          {current && <span className="badge badge-neutral">Gói hiện tại</span>}
          {best && <span className="badge badge-success">Tiết kiệm nhất</span>}
        </span>
        <span className="po-check" aria-hidden="true">{checked && <Check size={14} strokeWidth={3} />}</span>
      </span>
      <span className="po-name">{plan.name}</span>
      <span className="po-dur">{durationLabel(plan.durationDays)} · {plan.maxClasses ? `${plan.maxClasses} buổi` : 'Không giới hạn buổi'}</span>
      <span className="po-price">{vnd(plan.price)}</span>
      <span className="po-month">
        {m > 1 ? <>≈ {vnd(Math.round(perMonth(plan) / 1000) * 1000)}/tháng</> : <>&nbsp;</>}
        {saving ? <b> · tiết kiệm {saving}%</b> : null}
      </span>
      <ul className="po-benefits">
        {benefits.map((b) => <li key={b}><Check size={15} aria-hidden="true" />{b}</li>)}
      </ul>
    </button>
  );
}

function PayPanel({ checkout, countdownLeft, countdownText, cancelling, onCancel }: {
  checkout: Checkout; countdownLeft: number; countdownText: string; cancelling: boolean; onCancel: () => void;
}) {
  const copy = useCopy();
  return (
    <section className="card stack" aria-labelledby="qr-title" style={{ ['--gap' as string]: '16px' }}>
      <div className="row-between">
        <h2 id="qr-title" className="card-title">Quét mã để thanh toán</h2>
        {countdownLeft > 0
          ? <span className="badge badge-warn">Giữ đơn {countdownText}</span>
          : <span className="badge badge-danger">Đã quá hạn</span>}
      </div>
      <img className="qr-img" src={checkout.qrCodeDataUrl} alt={`Mã QR thanh toán ${vnd(checkout.amount)} cho đơn ${checkout.paymentCode}`} />

      {checkout.bankTransfer ? (
        <dl className="copy-list">
          <CopyRow label="Ngân hàng" value={checkout.bankTransfer.bankName} />
          <CopyRow label="Số tài khoản" value={checkout.bankTransfer.accountNo} onCopy={copy} />
          <CopyRow label="Chủ tài khoản" value={checkout.bankTransfer.accountName} />
          <CopyRow label="Số tiền" value={vnd(checkout.bankTransfer.amount)} copyValue={String(checkout.bankTransfer.amount)} onCopy={copy} />
          <CopyRow label="Nội dung CK" value={checkout.bankTransfer.transferContent} onCopy={copy} highlight />
        </dl>
      ) : checkout.payUrl && (
        <a href={checkout.payUrl} target="_blank" rel="noreferrer" className="btn btn-secondary">
          <ExternalLink size={18} aria-hidden="true" /> Mở trang thanh toán
        </a>
      )}

      <div className="alert alert-info" role="status">
        <span className="pulse-dot" aria-hidden="true" style={{ marginTop: 6 }} />
        <span>
          {checkout.bankTransfer
            ? 'Chuyển khoản đúng nội dung. Khi lễ tân xác nhận, trang sẽ tự cập nhật.'
            : 'Đang chờ thanh toán… trang tự cập nhật khi nhận được tiền.'}
        </span>
      </div>
      <button type="button" className="btn btn-text" disabled={cancelling} onClick={onCancel}>
        {cancelling && <Spinner />} Huỷ đơn và chọn gói khác
      </button>
    </section>
  );
}

function CopyRow({ label, value, copyValue, onCopy, highlight }: {
  label: string; value: string; copyValue?: string; onCopy?: (v: string, l?: string) => void; highlight?: boolean;
}) {
  return (
    <div className={`copy-row${highlight ? ' hl' : ''}`}>
      <div>
        <dt>{label}</dt>
        <dd>{value}</dd>
      </div>
      {onCopy && (
        <button type="button" className="icon-btn" aria-label={`Sao chép ${label}`} title="Sao chép" onClick={() => onCopy(copyValue ?? value, `Đã chép ${label.toLowerCase()}`)}>
          <Copy size={16} aria-hidden="true" />
        </button>
      )}
    </div>
  );
}
