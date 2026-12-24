import { Fragment, useEffect, useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ArrowUpRight, CalendarDays, Check, CheckCircle2, Copy, ExternalLink, Info, LifeBuoy, QrCode, RotateCcw, XCircle } from 'lucide-react';
import { membershipApi, paymentsApi, supportApi } from '../../api/endpoints';
import { ApiError, errorMessage } from '../../api/client';
import type { Checkout, MemberPackageSummary, PackageState, Plan } from '../../api/types';
import { dmy, parseBenefits, parseDateOnly, startOfDay, vnd } from '../../lib/format';
import { invoicePath } from '../../lib/paths';
import { Dialog, ErrorBox, Skeleton, Spinner, useCopy, useCountdown, useToast } from '../../components/ui';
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
  const summary = useQuery({ queryKey: ['my-package-summary'], queryFn: membershipApi.myPackageSummary });
  // Danh sách đơn của tôi: backend hỏi cổng (payOS) các đơn đang chờ trước khi trả ⇒ đơn đã chuyển tiền không còn hiện "chờ".
  const mine = useQuery({ queryKey: ['my-payments'], queryFn: () => paymentsApi.mine(1, 5) });
  const latestPaidPaymentId = mine.data?.items.find((p) => p.status === 'PAID')?.paymentId;

  const [planId, setPlanId] = useState<number>();
  const [checkout, setCheckout] = useState<Checkout>();
  const [step, setStep] = useState<Step>('select');
  // Hình thức khi đang có gói: 'extend' = gia hạn (xếp sau các gói đã mua); 'upgrade' = nâng cấp thay gói đang dùng (trừ giá trị còn lại).
  const [mode, setMode] = useState<'extend' | 'upgrade'>('extend');

  const activePlans = useMemo(() => (plans.data ?? []).filter((p) => p.isActive)
    .sort((a, b) => a.durationDays - b.durationDays || a.price - b.price), [plans.data]);
  const save = useMemo(() => savings(activePlans), [activePlans]);
  const best = [...save.entries()].sort((a, b) => b[1] - a[1])[0]?.[0];
  const selected = activePlans.find((p) => p.planId === planId);
  const pendingOrder = mine.data?.items.find((p) => p.status === 'PENDING' && p.paymentMethod === 'ONLINE_GATEWAY');
  const packages = summary.data?.packages ?? [];
  const hasPackages = packages.length > 0;
  const inUse = packages.find((p) => p.state === 'IN_USE')?.subscription ?? packages[0]?.subscription;

  // Ngày & số tiền do backend báo giá (nguồn duy nhất, khớp lúc thanh toán thật).
  const preview = useQuery({
    queryKey: ['checkout-preview', planId],
    queryFn: () => paymentsApi.previewCheckout(planId!),
    enabled: !!planId && step === 'select',
    placeholderData: (prev) => (prev?.planId === planId ? prev : undefined),
  });
  const quote = preview.data?.planId === planId ? preview.data : undefined;

  // Mặc định chọn gói đang dùng (gia hạn), không có thì gói đầu.
  useEffect(() => {
    if (planId || !activePlans.length) return;
    setPlanId(pendingOrder?.planId ?? inUse?.planId ?? activePlans[0].planId);
  }, [activePlans, inUse, pendingOrder, planId]);

  // Chỉ được NÂNG CẤP khi backend cho phép (gói giá cao hơn gói đang dùng, gói đang dùng còn giá trị).
  const canUpgrade = !!quote?.upgrade.allowed;
  const isUpgrade = mode === 'upgrade' && canUpgrade;
  const effStart = isUpgrade ? quote?.upgrade.startDate : quote?.renew.startDate;
  const effEnd = isUpgrade ? quote?.upgrade.endDate : quote?.renew.endDate;
  const effAmount = isUpgrade ? quote?.upgrade.amountDue : (quote?.renew.amount ?? selected?.price);
  const isRenew = quote?.renew.purchaseType === 'RENEW';
  // Gói khác gói đang dùng mà không được nâng cấp (vd. gói thấp hơn) ⇒ giải thích vì sao chỉ gia hạn.
  const upgradeHint = hasPackages && selected && selected.planId !== inUse?.planId && !canUpgrade ? quote?.upgrade.reason : null;

  // Chọn gói không đủ điều kiện nâng cấp → quay lại chế độ gia hạn.
  useEffect(() => { if (!canUpgrade) setMode('extend'); }, [canUpgrade]);

  const refreshPackages = () => {
    qc.invalidateQueries({ queryKey: ['my-package-summary'] });
    qc.invalidateQueries({ queryKey: ['my-subscription'] });
    qc.invalidateQueries({ queryKey: ['checkout-preview'] });
    qc.invalidateQueries({ queryKey: ['my-payments'] });
  };

  const openCheckout = (c: Checkout) => {
    setCheckout(c);
    setStep('pay');
    if (c.isExistingOrder) toast('Đã mở lại đơn đang chờ của bạn.');
  };

  // Một API cho cả 2 hình thức: RENEW (mua mới / gia hạn) và UPGRADE (backend thu đúng phần chênh lệch;
  // gói cũ chỉ bị thay khi đã thanh toán). Đơn y hệt còn hạn ⇒ backend mở lại đơn cũ.
  const purchase = useMutation({
    mutationFn: ({ id, mode }: { id: number; mode: 'RENEW' | 'UPGRADE' }) => paymentsApi.checkout(id, mode),
    onSuccess: (c) => {
      refreshPackages();
      if (c.noPaymentRequired) {
        toast(`Đã nâng cấp lên ${c.planName}. Không cần trả thêm.`);
        setStep('select');
        return;
      }
      openCheckout(c);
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
    refreshPackages();
  }, [poll.data?.status, step]); // refreshPackages chỉ gọi invalidate — không cần là dependency

  const cancel = useMutation({
    mutationFn: () => paymentsApi.cancel(checkout!.paymentId),
    onSuccess: () => { toast('Đã huỷ đơn.'); setCheckout(undefined); setStep('select'); qc.invalidateQueries({ queryKey: ['my-payments'] }); },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const countdown = useCountdown(step === 'pay' ? checkout?.expiresAt : undefined);
  const locked = step !== 'select';
  const busy = purchase.isPending;
  const pay = () => {
    if (selected) purchase.mutate({ id: selected.planId, mode: isUpgrade ? 'UPGRADE' : 'RENEW' });
  };
  // Mở lại đơn đang chờ đúng hình thức của nó (đơn nâng cấp ⇒ mở lại đúng đơn chênh lệch).
  const reopen = () => {
    if (!pendingOrder) return;
    setPlanId(pendingOrder.planId);
    purchase.mutate({ id: pendingOrder.planId, mode: pendingOrder.purchaseType === 'UPGRADE' ? 'UPGRADE' : 'RENEW' });
  };

  const paidStart = poll.data?.subscriptionStartDate;
  const paidIsQueued = !!paidStart && parseDateOnly(paidStart) > startOfDay(new Date());

  return (
    <main className={`page plans-page${step === 'select' ? ' has-paybar' : ''}`}>
      <PageHeader title="Gói tập"
        description={hasPackages
          ? 'Gia hạn để xếp thêm gói nối tiếp (không mất ngày), hoặc nâng cấp lên gói cao hơn và chỉ trả phần chênh lệch.'
          : 'Chọn gói phù hợp, thanh toán bằng QR và gói được kích hoạt ngay.'}
        actions={<Stepper steps={['Chọn gói', 'Thanh toán', 'Hoàn tất']} current={STEP_INDEX[step]} error={step === 'failed'} />} />

      {pendingOrder && step === 'select' && (
        <div className="alert alert-warn" style={{ alignItems: 'center', flexWrap: 'wrap' }}>
          <span style={{ flex: 1, minWidth: 220 }}>
            Bạn còn đơn {pendingOrder.purchaseType === 'UPGRADE' ? 'nâng cấp lên' : ''} <strong>{pendingOrder.planName}</strong> chưa thanh toán ({vnd(pendingOrder.amount)}). Mở lại để quét mã, không tạo đơn mới.
          </span>
          <button type="button" className="btn btn-sm btn-secondary" disabled={busy} onClick={reopen}>Mở lại đơn</button>
        </div>
      )}

      {summary.data && hasPackages && <PackageOverview s={summary.data} />}
      {summary.data && hasPackages && (
        <SupportRequestCard summary={summary.data} latestPaidPaymentId={latestPaidPaymentId} />
      )}

      <div className="split plans-split">
        <section className="main" aria-labelledby="ds-goi">
          <SectionHead id="ds-goi" title={hasPackages ? 'Gia hạn hoặc nâng cấp' : 'Chọn gói'}
            description="Với gói giới hạn buổi, mỗi lần đặt lớp trừ 1 lượt." />
          {plans.isLoading ? <div className="plan-grid"><Skeleton h={300} /><Skeleton h={300} /><Skeleton h={300} /></div>
            : plans.isError ? <ErrorBox error={plans.error} onRetry={() => plans.refetch()} />
            : (
              <div className="plan-grid" role="radiogroup" aria-label="Gói tập">
                {activePlans.map((p) => (
                  <PlanOption key={p.planId} plan={p} checked={p.planId === planId} current={p.planId === inUse?.planId}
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
              <div className="segmented" role="group" aria-label="Hình thức mua">
                <button type="button" aria-pressed={mode === 'extend'} onClick={() => setMode('extend')}>
                  <CalendarDays size={15} aria-hidden="true" style={{ verticalAlign: -3 }} /> Gia hạn
                </button>
                <button type="button" aria-pressed={mode === 'upgrade'} onClick={() => setMode('upgrade')}>
                  <ArrowUpRight size={15} aria-hidden="true" style={{ verticalAlign: -3 }} /> Nâng cấp
                </button>
              </div>
            )}
            {selected && (quote || checkout) ? (
              <>
                <dl className="sum-dl">
                  <dt>Gói</dt><dd>{selected.name}</dd>
                  <dt>Thời hạn</dt><dd>{durationLabel(selected.durationDays)} · {selected.maxClasses ? `${selected.maxClasses} buổi` : 'không giới hạn buổi'}</dd>
                  <dt>Bắt đầu</dt><dd>{checkout ? dmy(checkout.expectedStartDate) : dmy(effStart)}</dd>
                  <dt>Kết thúc</dt><dd>{checkout ? dmy(checkout.expectedEndDate) : dmy(effEnd)}</dd>
                  {isUpgrade && quote && <>
                    <dt>Giá gói mới</dt><dd>{vnd(quote.price)}</dd>
                    <dt>Gói {quote.upgrade.currentPlanName} còn lại</dt>
                    <dd>−{vnd(quote.upgrade.creditAmount)}{quote.upgrade.currentMaxClasses
                      ? <small className="muted"> ({quote.upgrade.currentRemainingClasses}/{quote.upgrade.currentMaxClasses} buổi)</small> : null}</dd>
                    {(quote.upgrade.queuedPackages ?? []).map((q) => (
                      <Fragment key={q.subscriptionId}>
                        <dt>Gói đã gia hạn trước</dt>
                        <dd>
                          Giữ nguyên · {q.planName} {q.remainingClasses == null ? '(không giới hạn buổi)' : `${q.remainingClasses} buổi`}
                          <small className={`sum-sub${q.shifted ? ' shifted' : ''}`}>
                            {q.shifted
                              ? <>dời sang {dmy(q.newStartDate)} – {dmy(q.newEndDate)} <s>{dmy(q.startDate)} – {dmy(q.endDate)}</s></>
                              : <>giữ ngày {dmy(q.startDate)} – {dmy(q.endDate)}</>}
                          </small>
                        </dd>
                      </Fragment>
                    ))}
                  </>}
                </dl>
                {isUpgrade
                  ? <p className="sum-note"><ArrowUpRight size={15} aria-hidden="true" /> Nâng cấp — gói mới dùng từ hôm nay; gói {quote?.upgrade.currentPlanName} được thay khi bạn thanh toán xong.{quote?.upgrade.queuedPackages?.length ? ' Gói đã gia hạn trước không mất, chỉ nối tiếp ngay sau gói mới.' : ''}</p>
                  : isRenew
                    ? <p className="sum-note"><CalendarDays size={15} aria-hidden="true" /> Gia hạn — gói mới bắt đầu {dmy(effStart)}, ngay sau gói {quote?.renew.afterPlanName ?? 'hiện tại'}. Hết buổi sớm thì gói mới tự kích hoạt khi bạn đặt lớp.</p>
                    : null}
                {upgradeHint && step === 'select' && <p className="sum-note muted"><Info size={15} aria-hidden="true" /> {upgradeHint}</p>}
              </>
            ) : preview.isError ? <ErrorBox error={preview.error} onRetry={() => preview.refetch()} /> : <Skeleton h={100} />}
            <div className="sum-total">
              <span>{isUpgrade ? 'Cần trả thêm' : 'Tổng thanh toán'}</span>
              <b>{vnd(checkout?.amount ?? effAmount)}</b>
            </div>
            {step === 'select' && (
              <button type="button" className={`btn btn-lg sum-pay ${isUpgrade ? 'btn-upgrade' : 'btn-primary'}`} disabled={!selected || !quote || busy} aria-busy={busy || undefined} onClick={pay}>
                {busy ? <Spinner /> : isUpgrade ? <ArrowUpRight size={18} aria-hidden="true" /> : <QrCode size={18} aria-hidden="true" />} {isUpgrade ? 'Nâng cấp gói' : isRenew ? 'Gia hạn & thanh toán' : 'Thanh toán bằng QR'}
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
              <p className="muted">
                {(poll.data?.purchaseType ?? checkout.purchaseType) === 'UPGRADE'
                  ? <>Đã nâng cấp lên {poll.data?.planName}: {dmy(paidStart)} – {dmy(poll.data?.subscriptionEndDate)}.</>
                  : paidIsQueued
                    ? <>Đã gia hạn {poll.data?.planName}: bắt đầu {dmy(paidStart)} (sau gói hiện tại), đến {dmy(poll.data?.subscriptionEndDate)}.</>
                    : <>{poll.data?.planName} đã kích hoạt: {dmy(paidStart)} – {dmy(poll.data?.subscriptionEndDate)}.</>}
              </p>
              <Link to={invoicePath('MEMBER', checkout.paymentId)} className="btn btn-primary">Xem hoá đơn</Link>
              <Link to="/app" className="btn btn-secondary">Về Tổng quan</Link>
            </section>
          )}

          {step === 'failed' && (
            <section className="card result-card danger" role="alert">
              <XCircle size={40} aria-hidden="true" />
              <h2 className="section-title">Thanh toán chưa thành công</h2>
              <p className="muted">Đơn đã bị huỷ hoặc quá hạn. Bạn chưa bị trừ tiền cho đơn này{checkout?.purchaseType === 'UPGRADE' ? ', gói hiện tại vẫn giữ nguyên' : ''}.</p>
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
            <span>{vnd(effAmount)}{isUpgrade ? ' · nâng cấp' : isRenew && effStart ? ` · gia hạn từ ${dmy(effStart)}` : ''}</span>
          </div>
          <button type="button" className={`btn ${isUpgrade ? 'btn-upgrade' : 'btn-primary'}`} disabled={!quote || busy} aria-busy={busy || undefined} onClick={pay}>
            {busy ? <Spinner /> : isUpgrade ? <ArrowUpRight size={18} aria-hidden="true" /> : <QrCode size={18} aria-hidden="true" />} {isUpgrade ? 'Nâng cấp' : 'Thanh toán'}
          </button>
        </div>
      )}
    </main>
  );
}

const STATE_LABEL: Record<PackageState, { text: string; cls: string }> = {
  IN_USE:  { text: 'Đang dùng', cls: 'badge-success' },
  USED_UP: { text: 'Hết buổi', cls: 'badge-neutral' },
  FROZEN:  { text: 'Tạm dừng', cls: 'badge-info' },
  QUEUED:  { text: 'Kế tiếp', cls: 'badge-info' },
};

const PURCHASE_LABEL: Record<string, string> = { NEW: 'Mua mới', RENEW: 'Gia hạn', UPGRADE: 'Nâng cấp' };

/** Tổng quan mọi gói đã thanh toán còn hạn: số gói, tổng buổi, hạn cuối + danh sách theo thứ tự dùng. */
function PackageOverview({ s }: { s: MemberPackageSummary }) {
  const current = s.packages.find((p) => p.state === 'IN_USE')?.subscription;
  const nextPkg = s.packages.find((p) => p.state === 'QUEUED')?.subscription;
  // Gói đang dùng sắp hết buổi mà đã có gói kế tiếp ⇒ báo trước là sẽ tự chuyển.
  const nearlyOut = !!current && !!nextPkg && current.remainingClasses != null && current.remainingClasses <= 2;
  return (
    <section className="card pkg-overview" aria-labelledby="goi-cua-toi">
      <div className="current-plan pkg-head">
        <div className="cp-main">
          <span className="eyebrow">Gói của tôi</span>
          <h2 id="goi-cua-toi" className="card-title">{s.totalPackages} gói đã thanh toán</h2>
          <span className="muted small">{s.validUntil ? `Tập được đến hết ngày ${dmy(s.validUntil)}` : 'Các gói trong hạn đã dùng hết buổi'}</span>
        </div>
        <dl className="cp-facts">
          <div><dt>Tổng buổi còn lại</dt><dd>{s.hasUnlimited ? 'Không giới hạn' : <>{s.totalRemainingClasses ?? 0} <small>buổi</small></>}</dd></div>
          <div><dt>Số gói</dt><dd>{s.totalPackages} <small>gói</small></dd></div>
          <div><dt>Hiệu lực đến</dt><dd>{s.validUntil ? dmy(s.validUntil) : '—'}</dd></div>
        </dl>
      </div>
      {s.nextActivatesOnBooking && (
        <p className="alert alert-info pkg-alert">Gói đang dùng đã hết buổi — gói kế tiếp sẽ tự kích hoạt từ hôm nay khi bạn đặt lớp, không cần chờ gói cũ hết hạn.</p>
      )}
      {nearlyOut && (
        <p className="alert alert-info pkg-alert">Gói {current!.planName} còn {current!.remainingClasses} buổi — dùng hết thì gói {nextPkg!.planName} tự kích hoạt khi bạn đặt lớp tiếp theo.</p>
      )}
      <ol className="pkg-list">
        {s.packages.map(({ state, subscription: p }, i) => {
          const total = p.planMaxClasses ?? null;
          const left = p.remainingClasses ?? null;
          const used = total != null && left != null ? Math.max(0, total + (p.carriedOverClasses ?? 0) - left) : null;
          const label = STATE_LABEL[state];
          return (
            <li key={p.subscriptionId} className={`pkg-row pkg-${state.toLowerCase()}`}>
              <span className="pkg-idx" aria-hidden="true">{i + 1}</span>
              <div className="pkg-main">
                <div className="pkg-title">
                  <b>{p.planName}</b>
                  <span className={`badge ${label.cls}`}>{label.text}</span>
                  {p.purchaseType && <span className="badge badge-neutral">{PURCHASE_LABEL[p.purchaseType]}</span>}
                </div>
                <span className="muted small">{dmy(p.startDate)} – {dmy(p.endDate)}</span>
              </div>
              <div className="pkg-classes">
                {left == null ? <b>Không giới hạn</b> : <><b>{left}</b> <small className="muted">buổi còn lại</small></>}
                {total != null && left != null && (
                  <div className="bar" role="img" aria-label={`Đã dùng ${used} buổi, còn ${left} buổi`}>
                    <span style={{ width: `${Math.min(100, (left / Math.max(1, total + (p.carriedOverClasses ?? 0))) * 100)}%` }} />
                  </div>
                )}
                {!!p.carriedOverClasses && <small className="muted">gồm {p.carriedOverClasses} buổi chuyển từ gói trước</small>}
              </div>
            </li>
          );
        })}
      </ol>
    </section>
  );
}

/**
 * Hội viên gửi yêu cầu bảo lưu / huỷ gói / hoàn tiền — tạo SupportRequest để lễ tân/quản lý xử lý
 * (không tự thay đổi quyền lợi, tránh lạm dụng hoàn tiền).
 */
const REQUEST_COPY = {
  FREEZE: { label: 'Bảo lưu gói', category: 'MEMBERSHIP' as const, hint: 'Tạm dừng gói (tối đa 60 ngày/gói) khi chấn thương, du lịch…' },
  CANCEL: { label: 'Huỷ gói', category: 'MEMBERSHIP' as const, hint: 'Yêu cầu huỷ gói còn hiệu lực. Gói sẽ ngừng sử dụng sau khi được duyệt.' },
  REFUND: { label: 'Yêu cầu hoàn tiền', category: 'PAYMENT' as const, hint: 'Gửi yêu cầu hoàn tiền giao dịch đã thanh toán gần nhất để quản lý xem xét.' },
};
type RequestAction = keyof typeof REQUEST_COPY;

function SupportRequestCard({ summary, latestPaidPaymentId }: { summary: MemberPackageSummary; latestPaidPaymentId?: number }) {
  const toast = useToast();
  const [open, setOpen] = useState(false);
  const [action, setAction] = useState<RequestAction>('FREEZE');
  const [reason, setReason] = useState('');
  const inUse = summary.packages.find((p) => p.state === 'IN_USE')?.subscription;

  const m = useMutation({
    mutationFn: () => {
      if (!inUse) throw new Error('Bạn chưa có gói đang dùng để gửi yêu cầu này.');
      if (action === 'REFUND' && !latestPaidPaymentId) throw new Error('Chưa tìm thấy giao dịch đã thanh toán để yêu cầu hoàn tiền.');
      const copy = REQUEST_COPY[action];
      return supportApi.createMine({
        category: copy.category,
        priority: 'NORMAL',
        subject: `${copy.label}: gói ${inUse.planName}`,
        description: reason.trim() || copy.hint,
        subscriptionId: inUse.subscriptionId,
        paymentId: action === 'REFUND' ? latestPaidPaymentId : undefined,
      });
    },
    onSuccess: (t) => {
      toast(`Đã gửi yêu cầu ${t.ticketCode}. Lễ tân sẽ xử lý và phản hồi cho bạn.`);
      setOpen(false);
      setReason('');
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const pick = (a: RequestAction) => { setAction(a); setOpen(true); };

  return (
    <section className="card stack" aria-labelledby="yeu-cau-ho-tro" style={{ ['--gap' as string]: '10px' }}>
      <div className="row-between" style={{ flexWrap: 'wrap', gap: 8 }}>
        <h2 id="yeu-cau-ho-tro" className="card-title" style={{ margin: 0 }}>
          <LifeBuoy size={17} aria-hidden="true" style={{ verticalAlign: -3, marginRight: 6 }} />Cần hỗ trợ về gói tập?
        </h2>
        <span className="small muted">Gửi yêu cầu — lễ tân/quản lý sẽ xử lý, không đổi quyền lợi ngay.</span>
      </div>
      <div className="row" style={{ gap: 8, flexWrap: 'wrap' }}>
        <button type="button" className="btn btn-sm btn-outline" disabled={!inUse} onClick={() => pick('FREEZE')}>Yêu cầu bảo lưu</button>
        <button type="button" className="btn btn-sm btn-outline" disabled={!inUse} onClick={() => pick('CANCEL')}>Yêu cầu huỷ gói</button>
        <button type="button" className="btn btn-sm btn-outline" disabled={!latestPaidPaymentId} onClick={() => pick('REFUND')}>Yêu cầu hoàn tiền</button>
      </div>

      <Dialog open={open} onClose={() => setOpen(false)} title={REQUEST_COPY[action].label}
        actions={
          <>
            <button type="button" className="btn btn-ghost" onClick={() => setOpen(false)}>Đóng</button>
            <button type="button" className="btn btn-primary" disabled={m.isPending} onClick={() => m.mutate()}>
              {m.isPending && <Spinner />} Gửi yêu cầu
            </button>
          </>
        }>
        <div className="stack" style={{ ['--gap' as string]: '10px' }}>
          <p className="small muted" style={{ margin: 0 }}>{REQUEST_COPY[action].hint}</p>
          {inUse && <p className="small" style={{ margin: 0 }}>Gói: <strong>{inUse.planName}</strong> ({dmy(inUse.startDate)} – {dmy(inUse.endDate)})</p>}
          <label className="label" htmlFor="support-reason">Lý do / ghi chú (tuỳ chọn)</label>
          <textarea id="support-reason" className="input" rows={3} maxLength={1000}
            placeholder="Ví dụ: bị chấn thương cần bảo lưu 2 tuần…"
            value={reason} onChange={(e) => setReason(e.target.value)} />
        </div>
      </Dialog>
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
