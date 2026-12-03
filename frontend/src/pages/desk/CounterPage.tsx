import { useEffect, useMemo, useRef, useState, type KeyboardEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Banknote, CheckCircle2, CreditCard, Landmark, Search, UserRound, X } from 'lucide-react';
import { membershipApi, paymentsApi, usersApi } from '../../api/endpoints';
import { errorMessage } from '../../api/client';
import type { CounterPaymentResult, Subscription, UserResponse } from '../../api/types';
import { useAuth } from '../../auth/authStore';
import { dmy, initials, vnd } from '../../lib/format';
import { invoicePath } from '../../lib/paths';
import { Dialog, Empty, ErrorBox, SkeletonRows, Spinner, useDebounced, useToast } from '../../components/ui';
import { PendingTransfers } from './PendingTransfers';

type Method = 'CASH' | 'CARD_POS' | 'BANK_TRANSFER';
const METHODS: { v: Method; label: string; icon: typeof Banknote }[] = [
  { v: 'CASH', label: 'Tiền mặt', icon: Banknote },
  { v: 'CARD_POS', label: 'Thẻ POS', icon: CreditCard },
  { v: 'BANK_TRANSFER', label: 'Chuyển khoản', icon: Landmark },
];

/** Gợi ý mệnh giá khách hay đưa: đúng số tiền, làm tròn 100k/500k/1tr. */
function quickAmounts(due: number) {
  const up = (step: number) => Math.ceil(due / step) * step;
  return [...new Set([due, up(100_000), up(500_000), up(1_000_000)])].filter((n) => n >= due).slice(0, 4);
}

export default function CounterPage() {
  const auth = useAuth()!;
  const navigate = useNavigate();
  const qc = useQueryClient();
  const toast = useToast();
  const searchRef = useRef<HTMLInputElement>(null);

  const [member, setMember] = useState<UserResponse>();
  const [planId, setPlanId] = useState<number>();
  const [pendingSub, setPendingSub] = useState<Subscription>();
  const [method, setMethod] = useState<Method>('CASH');
  const [receivedText, setReceivedText] = useState('');
  const [gatewayRef, setGatewayRef] = useState('');
  const [result, setResult] = useState<CounterPaymentResult>();

  const plans = useQuery({ queryKey: ['plans'], queryFn: membershipApi.plans, staleTime: 5 * 60_000 });
  const activePlans = (plans.data ?? []).filter((p) => p.isActive);
  const subs = useQuery({
    queryKey: ['member-subs', member?.userId],
    queryFn: () => membershipApi.subscriptions({ memberId: member!.userId, pageSize: 10 }),
    enabled: !!member,
  });
  const activeSub = subs.data?.items.find((s) => s.status === 'ACTIVE');
  const waitingSub = subs.data?.items.find((s) => s.status === 'PENDING_PAYMENT');

  const plan = activePlans.find((p) => p.planId === (pendingSub?.planId ?? planId));
  const due = plan?.price ?? 0;
  const received = Number(receivedText.replace(/\D/g, '')) || 0;
  const change = received - due;
  const cashShort = method === 'CASH' && receivedText !== '' && change < 0;
  const canSubmit = !!member && !!plan && !cashShort;

  const reset = () => {
    setMember(undefined); setPlanId(undefined); setPendingSub(undefined); setMethod('CASH');
    setReceivedText(''); setGatewayRef(''); setResult(undefined);
    setTimeout(() => searchRef.current?.focus(), 50);
  };

  const pay = useMutation({
    mutationFn: () => paymentsApi.counter({
      ...(pendingSub ? { subscriptionId: pendingSub.subscriptionId } : { memberId: member!.userId, planId: plan!.planId }),
      paymentMethod: method,
      amountReceived: method === 'CASH' && receivedText ? received : undefined,
      gatewayRef: method !== 'CASH' && gatewayRef.trim() ? gatewayRef.trim() : undefined,
    }),
    onSuccess: (r) => {
      setResult(r);
      qc.invalidateQueries({ queryKey: ['payments'] });
      qc.invalidateQueries({ queryKey: ['member-subs'] });
      qc.invalidateQueries({ queryKey: ['reports'] });
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  return (
    <main className="page">
      <div className="page-head">
        <div>
          <h1 className="page-title">Thu tiền tại quầy</h1>
          <p className="page-sub">Chọn hội viên → chọn gói → nhận tiền. Hoá đơn được tạo ngay.</p>
        </div>
      </div>

      <div className="split">
        <section className="main card stack" aria-label="Biểu mẫu thu tiền" style={{ ['--gap' as string]: '22px' }}>
          {/* 1. Hội viên */}
          <div className="field">
            <span className="label" id="lbl-member">1. Hội viên</span>
            {member ? (
              <div className="row" style={{ padding: '12px 14px', borderRadius: 12, background: 'var(--surface-2)', ['--gap' as string]: '12px', flexWrap: 'nowrap' }}>
                <span className="avatar avatar-soft">{initials(member.fullName)}</span>
                <div style={{ flex: 1, minWidth: 0 }}>
                  <div className="strong">{member.fullName} <span className="muted small">· ID {member.userId}</span></div>
                  <div className="small muted">{member.phone}{member.email ? ` · ${member.email}` : ''}</div>
                </div>
                {subs.isLoading ? <Spinner label="Đang tải gói" />
                  : activeSub ? <span className="badge badge-success">Gói đến {dmy(activeSub.endDate)}</span>
                  : <span className="badge badge-danger">Chưa có gói hoạt động</span>}
                <button type="button" className="icon-btn" aria-label="Chọn hội viên khác" onClick={reset}><X size={18} /></button>
              </div>
            ) : (
              <MemberSearch inputRef={searchRef} onPick={(u) => { setMember(u); setPendingSub(undefined); }} />
            )}
          </div>

          {member && waitingSub && !pendingSub && (
            <div className="alert alert-warn">
              <span style={{ flex: 1 }}>Hội viên đang có đơn <strong>{waitingSub.planName}</strong> chờ thanh toán. Thu tiền cho đơn này để không tạo đơn trùng?</span>
              <button type="button" className="btn btn-sm btn-ghost" onClick={() => setPendingSub(waitingSub)}>Thu đơn này</button>
            </div>
          )}

          {/* 2. Gói */}
          <fieldset style={{ border: 0, margin: 0, padding: 0 }} disabled={!member}>
            <legend className="label" style={{ marginBottom: 8 }}>2. Gói tập</legend>
            {pendingSub ? (
              <div className="row-between" style={{ padding: '12px 14px', borderRadius: 12, border: '2px solid var(--primary)', background: 'var(--primary-soft)' }}>
                <span><strong>{pendingSub.planName}</strong> · đơn đang chờ #{pendingSub.subscriptionId}</span>
                <button type="button" className="btn btn-sm btn-ghost" onClick={() => setPendingSub(undefined)}>Chọn gói khác</button>
              </div>
            ) : plans.isLoading ? <SkeletonRows rows={2} /> : (
              <div className="grid-auto" style={{ ['--min' as string]: '180px', gap: 10 }}>
                {activePlans.map((p) => (
                  <button key={p.planId} type="button" className="choice" aria-pressed={p.planId === planId} onClick={() => setPlanId(p.planId)}>
                    <span className="strong">{p.name}</span>
                    <span className="small muted">{vnd(p.price)} · {p.durationDays} ngày</span>
                  </button>
                ))}
              </div>
            )}
            {member && activeSub && plan && !pendingSub && (
              <p className="hint" style={{ margin: '8px 0 0' }}>Gói mới sẽ nối tiếp sau {dmy(activeSub.endDate)}, hội viên không mất ngày.</p>
            )}
          </fieldset>

          {/* 3. Phương thức */}
          <fieldset style={{ border: 0, margin: 0, padding: 0 }} disabled={!plan}>
            <legend className="label" style={{ marginBottom: 8 }}>3. Phương thức</legend>
            <div className="row" style={{ ['--gap' as string]: '8px' }}>
              {METHODS.map((m) => (
                <button key={m.v} type="button" className="choice" aria-pressed={method === m.v} onClick={() => setMethod(m.v)}
                  style={{ flexDirection: 'row', alignItems: 'center', gap: 8, minHeight: 46, fontWeight: 600 }}>
                  <m.icon size={18} aria-hidden="true" /> {m.label}
                </button>
              ))}
            </div>
          </fieldset>

          {/* 4. Tiền khách đưa / mã tham chiếu */}
          {plan && (method === 'CASH' ? (
            <div className="field">
              <label className="label" htmlFor="received">4. Khách đưa <span className="muted small">(bỏ trống nếu đưa vừa đủ)</span></label>
              <div className="row" style={{ ['--gap' as string]: '8px' }}>
                <input id="received" className="input input-lg mono" inputMode="numeric" placeholder={new Intl.NumberFormat('vi-VN').format(due)}
                  value={receivedText} style={{ flex: '1 1 200px', width: 'auto' }}
                  onChange={(e) => { const n = e.target.value.replace(/\D/g, ''); setReceivedText(n ? new Intl.NumberFormat('vi-VN').format(Number(n)) : ''); }}
                  onKeyDown={(e) => { if (e.key === 'Enter' && canSubmit) pay.mutate(); }} />
                {quickAmounts(due).map((n) => (
                  <button key={n} type="button" className="btn btn-ghost" onClick={() => setReceivedText(new Intl.NumberFormat('vi-VN').format(n))}>{vnd(n)}</button>
                ))}
              </div>
            </div>
          ) : (
            <div className="field">
              <label className="label" htmlFor="ref">4. Mã tham chiếu <span className="muted small">(mã giao dịch POS / sao kê, không bắt buộc)</span></label>
              <input id="ref" className="input" value={gatewayRef} onChange={(e) => setGatewayRef(e.target.value)} placeholder="VD: POS-VCB-123 hoặc FT26336…" />
            </div>
          ))}

          {/* Tổng kết + xác nhận */}
          <div className="row-between" style={{ padding: 18, borderRadius: 12, background: 'var(--forest)', color: '#f4f5f1' }}>
            <div className="row" style={{ ['--gap' as string]: '28px' }}>
              <div><div className="small" style={{ color: 'var(--forest-muted)' }}>Cần thu</div><div style={{ fontSize: 26, fontWeight: 800 }}>{vnd(due)}</div></div>
              {method === 'CASH' && receivedText && (
                <div aria-live="polite">
                  <div className="small" style={{ color: 'var(--forest-muted)' }}>{cashShort ? 'Còn thiếu' : 'Tiền thối'}</div>
                  <div style={{ fontSize: 26, fontWeight: 800, color: cashShort ? '#ffb4a9' : 'var(--lime)' }}>{vnd(Math.abs(change))}</div>
                </div>
              )}
            </div>
            <button type="button" className="btn btn-lime btn-lg" disabled={!canSubmit || pay.isPending} onClick={() => pay.mutate()}>
              {pay.isPending && <Spinner />} Xác nhận thu tiền
            </button>
          </div>
        </section>

        <aside className="side">
          <PendingTransfers />
        </aside>
      </div>

      <Dialog open={!!result} onClose={reset} title="Thu tiền thành công"
        actions={<>
          <button type="button" className="btn btn-ghost" onClick={() => navigate(invoicePath(auth.user.roleCode, result!.payment.paymentId))}>In hoá đơn</button>
          <button type="button" className="btn btn-primary" onClick={reset} autoFocus>Thu đơn tiếp theo</button>
        </>}>
        {result && (
          <div className="stack" style={{ ['--gap' as string]: '10px' }}>
            <div className="row" style={{ ['--gap' as string]: '10px' }}>
              <CheckCircle2 size={28} color="var(--primary)" aria-hidden="true" />
              <span><strong>{result.invoice.invoiceNumber}</strong> · {result.payment.memberName}</span>
            </div>
            <dl style={{ margin: 0, display: 'grid', gridTemplateColumns: '1fr auto', gap: '6px 16px' }}>
              <dt className="muted">Gói</dt><dd className="right strong" style={{ margin: 0 }}>{result.payment.planName}</dd>
              <dt className="muted">Hiệu lực</dt><dd className="right strong" style={{ margin: 0 }}>{dmy(result.payment.subscriptionStartDate)} – {dmy(result.payment.subscriptionEndDate)}</dd>
              <dt className="muted">Đã thu</dt><dd className="right strong" style={{ margin: 0 }}>{vnd(result.payment.amount)}</dd>
              {result.changeAmount != null && <>
                <dt className="strong">Tiền thối</dt><dd className="right" style={{ margin: 0, fontSize: 22, fontWeight: 800, color: 'var(--primary)' }}>{vnd(result.changeAmount)}</dd>
              </>}
            </dl>
          </div>
        )}
      </Dialog>
    </main>
  );
}

/** Ô tìm hội viên: gõ tên/SĐT/email, ↑↓ để chọn, Enter để xác nhận. */
function MemberSearch({ onPick, inputRef }: { onPick: (u: UserResponse) => void; inputRef: React.RefObject<HTMLInputElement> }) {
  const [text, setText] = useState('');
  const [idx, setIdx] = useState(0);
  const kw = useDebounced(text.trim(), 250);
  const q = useQuery({ queryKey: ['member-search', kw], queryFn: () => usersApi.searchMembers(kw), enabled: kw.length >= 2 });
  const items = useMemo(() => q.data?.items ?? [], [q.data]);
  useEffect(() => setIdx(0), [kw]);

  const onKey = (e: KeyboardEvent<HTMLInputElement>) => {
    if (!items.length) return;
    if (e.key === 'ArrowDown') { e.preventDefault(); setIdx((i) => Math.min(items.length - 1, i + 1)); }
    if (e.key === 'ArrowUp') { e.preventDefault(); setIdx((i) => Math.max(0, i - 1)); }
    if (e.key === 'Enter') { e.preventDefault(); onPick(items[idx]); }
  };

  return (
    <div className="stack" style={{ ['--gap' as string]: '8px' }}>
      <div style={{ position: 'relative' }}>
        <Search size={18} aria-hidden="true" style={{ position: 'absolute', left: 14, top: 14, color: 'var(--muted)' }} />
        <input ref={inputRef} className="input" autoFocus aria-labelledby="lbl-member" role="combobox"
          aria-expanded={items.length > 0} aria-controls="member-results" aria-activedescendant={items[idx] ? `m-${items[idx].userId}` : undefined}
          placeholder="Gõ tên, SĐT, email hoặc mã hội viên (ít nhất 2 ký tự)" value={text}
          onChange={(e) => setText(e.target.value)} onKeyDown={onKey} style={{ paddingLeft: 42 }} />
      </div>
      {kw.length >= 2 && (
        <div id="member-results" role="listbox" aria-label="Kết quả tìm hội viên" style={{ border: '1px solid var(--line)', borderRadius: 12, overflow: 'hidden' }}>
          {q.isLoading ? <div style={{ padding: 12 }}><SkeletonRows rows={2} /></div>
            : q.isError ? <div style={{ padding: 12 }}><ErrorBox error={q.error} /></div>
            : !items.length ? <Empty title="Không tìm thấy hội viên" icon={<UserRound size={30} aria-hidden="true" />}><span className="small">Kiểm tra lại SĐT/email hoặc đăng ký hội viên mới.</span></Empty>
            : items.map((u, i) => (
              <div key={u.userId} id={`m-${u.userId}`} role="option" aria-selected={i === idx}
                onMouseEnter={() => setIdx(i)} onClick={() => onPick(u)}
                className="row" style={{ padding: '10px 14px', cursor: 'pointer', background: i === idx ? 'var(--primary-soft)' : undefined, ['--gap' as string]: '12px', flexWrap: 'nowrap' }}>
                <span className="avatar avatar-soft" style={{ width: 32, height: 32, fontSize: 12 }}>{initials(u.fullName)}</span>
                <div style={{ minWidth: 0 }}>
                  <div className="strong">{u.fullName}{u.memberProfile?.memberCode ? <span className="mono muted small" style={{ marginLeft: 8 }}>#{u.memberProfile.memberCode}</span> : null}</div>
                  <div className="small muted">{u.phone}{u.email ? ` · ${u.email}` : ''}</div>
                </div>
              </div>
            ))}
        </div>
      )}
    </div>
  );
}
