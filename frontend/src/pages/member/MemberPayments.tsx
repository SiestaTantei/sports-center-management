import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  CalendarClock, CheckCircle2, Clock, History, LayoutGrid, Package,
  Receipt, RotateCcw, Search, Wallet, X, XCircle,
} from 'lucide-react';
import { membershipApi, paymentsApi, type PaymentQuery } from '../../api/endpoints';
import { ApiError, errorMessage } from '../../api/client';
import type { Payment, PaymentStatus, SubscriptionStatus } from '../../api/types';
import {
  daysBetween, dmy, dmyhm, methodLabel, parseDateOnly, subscriptionStatus, vnd,
} from '../../lib/format';
import { invoicePath } from '../../lib/paths';
import {
  Dialog, ErrorBox, Skeleton, SkeletonRows, Spinner, StatusBadge, useDebounced, useToast,
} from '../../components/ui';
import { Pager } from '../../components/Pager';
import { packageStack } from '../../lib/packageStack';
import { CopyText, EmptyState, PageHeader, StatCard, StateBadge, paymentState } from '../../components/kit';

type Tab = 'orders' | 'subscriptions';

const ORDER_STATUS_TABS: [PaymentStatus | '', string][] = [
  ['', 'Tất cả'],
  ['PAID', 'Đã mua'],
  ['PENDING', 'Chờ TT'],
  ['REFUNDED', 'Hoàn tiền'],
  ['FAILED', 'Đã huỷ'],
];

const SUB_STATUS_TABS: [SubscriptionStatus | '', string][] = [
  ['', 'Tất cả'],
  ['ACTIVE', 'Đang hoạt động'],
  ['FROZEN', 'Bảo lưu'],
  ['EXPIRED', 'Đã hết hạn'],
  ['PENDING_PAYMENT', 'Chờ thanh toán'],
  ['CANCELLED', 'Đã huỷ'],
];

const EVENT_ACTION_LABEL: Record<string, string> = {
  CREATED: 'Khởi tạo đơn mua gói',
  PAID: 'Thanh toán thành công & kích hoạt gói',
  ONLINE_PAYMENT_CONFIRMED: 'Cổng thanh toán xác nhận thành công',
  COUNTER_PAYMENT_CONFIRMED: 'Thanh toán tại quầy lễ tân thành công',
  PAYMENT_CANCELLED: 'Đơn hàng đã được huỷ',
  ONLINE_PAYMENT_REPLACED: 'Đơn hàng được thay thế bởi đơn mới',
  ONLINE_PAYMENT_EXPIRED: 'Đơn hàng quá hạn thanh toán',
  ONLINE_PAYMENT_FAILED: 'Thanh toán trực tuyến không thành công',
  REFUNDED: 'Đã hoàn tiền & huỷ gói tương ứng',
};

export default function MemberPayments() {
  const qc = useQueryClient();
  const toast = useToast();

  const [tab, setTab] = useState<Tab>('orders');

  // Bộ lọc tab Đơn hàng & Hoá đơn
  const [orderPage, setOrderPage] = useState(1);
  const [codeInput, setCodeInput] = useState('');
  const debouncedCode = useDebounced(codeInput.trim(), 300);
  const [orderStatus, setOrderStatus] = useState<PaymentStatus | ''>('');
  const [paymentMethod, setPaymentMethod] = useState<PaymentQuery['paymentMethod']>('');
  const [fromDate, setFromDate] = useState('');
  const [toDate, setToDate] = useState('');
  const [selectedOrder, setSelectedOrder] = useState<Payment>();

  // Bộ lọc tab Gói tập đã mua
  const [subPage, setSubPage] = useState(1);
  const [subStatus, setSubStatus] = useState<SubscriptionStatus | ''>('');

  const sub = useQuery({ queryKey: ['my-subscription'], queryFn: membershipApi.mySubscription, retry: false });
  const summary = useQuery({ queryKey: ['my-package-summary'], queryFn: membershipApi.myPackageSummary });
  // Tổng đã chi & thống kê tổng quát (tối đa 100 đơn gần nhất)
  const all = useQuery({ queryKey: ['my-payments-all'], queryFn: () => paymentsApi.mine(1, 100) });

  const ordersQ = useQuery({
    queryKey: ['my-payments-page', orderPage, debouncedCode, orderStatus, paymentMethod, fromDate, toDate],
    queryFn: () => paymentsApi.mine({
      page: orderPage,
      pageSize: 10,
      code: debouncedCode || undefined,
      status: orderStatus || undefined,
      paymentMethod: paymentMethod || undefined,
      from: fromDate || undefined,
      to: toDate || undefined,
    }),
    placeholderData: (p) => p,
  });

  const subsQ = useQuery({
    queryKey: ['my-subscriptions', subPage, subStatus],
    queryFn: () => membershipApi.mySubscriptions({
      page: subPage,
      pageSize: 10,
      status: subStatus || undefined,
    }),
    enabled: tab === 'subscriptions',
    placeholderData: (p) => p,
  });

  const cancelPending = useMutation({
    mutationFn: (paymentId: number) => paymentsApi.cancel(paymentId),
    onSuccess: (p) => {
      toast(`Đã huỷ đơn chờ thanh toán ${p.paymentCode}.`);
      qc.invalidateQueries({ queryKey: ['my-payments-page'] });
      qc.invalidateQueries({ queryKey: ['my-payments-all'] });
      qc.invalidateQueries({ queryKey: ['my-payments'] });
      qc.invalidateQueries({ queryKey: ['my-subscriptions'] });
      if (selectedOrder?.paymentId === p.paymentId) setSelectedOrder(p);
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const noSub = sub.error instanceof ApiError && (sub.error.code === 'NO_ACTIVE_SUBSCRIPTION' || sub.error.status === 404);
  const s = sub.data;
  // Đã mua nhiều gói ⇒ số cộng dồn (tổng buổi, hạn cuối), vẫn nhắc hạn của gói hiện tại.
  const stack = packageStack(summary.data);
  const daysLeft = stack ? stack.daysLeft : s ? Math.max(0, daysBetween(new Date(), parseDateOnly(s.endDate)) + 1) : 0;
  const paid = (all.data?.items ?? []).filter((p) => p.status === 'PAID');
  const spent = paid.reduce((a, p) => a + p.amount, 0);
  const truncated = (all.data?.pagination.totalCount ?? 0) > (all.data?.items.length ?? 0);
  const hasOrderFilter = !!(codeInput.trim() || orderStatus || paymentMethod || fromDate || toDate);

  const resetOrderFilters = () => {
    setCodeInput('');
    setOrderStatus('');
    setPaymentMethod('');
    setFromDate('');
    setToDate('');
    setOrderPage(1);
  };

  return (
    <main className="page">
      <PageHeader
        title="Lịch sử mua hàng"
        description="Theo dõi gói tập đang dùng, toàn bộ đơn mua / gia hạn gói, hoá đơn và hành trình thanh toán của bạn."
        actions={<Link to="/app/plans" className="btn btn-primary">{s ? 'Mua / Gia hạn gói' : 'Chọn gói tập'}</Link>}
      />

      <div className="stat-grid">
        {sub.isLoading ? <><Skeleton h={108} /><Skeleton h={108} /></> : <>
          <StatCard
            icon={LayoutGrid}
            label="Gói đang dùng"
            value={<span className="sc-text">{stack?.label ?? s?.planName ?? (noSub ? 'Chưa có gói' : '—')}</span>}
            hint={stack
              ? (stack.totalLeft == null ? `Không giới hạn buổi · ${stack.count} gói`
                : `Còn ${stack.totalLeft} buổi · ${stack.current.remainingClasses ?? 0} gói hiện tại + ${stack.totalLeft - (stack.current.remainingClasses ?? 0)} gói kế tiếp`)
              : s ? (s.remainingClasses == null ? 'Không giới hạn buổi' : `Còn ${s.remainingClasses} buổi`) : 'Chọn gói để bắt đầu đặt lớp'}
          />
          <StatCard
            icon={CalendarClock}
            tone={s && daysLeft <= 7 ? 'warn' : 'primary'}
            label="Hiệu lực đến"
            value={<span className="sc-text">{stack ? dmy(stack.validUntil) : s ? dmy(s.endDate) : '—'}</span>}
            hint={stack
              ? `Còn ${daysLeft} ngày · gói hiện tại hết hạn ${dmy(stack.current.endDate)}`
              : s ? `Còn ${daysLeft} ngày (${dmy(s.startDate)} – ${dmy(s.endDate)})` : undefined}
          />
        </>}
        {all.isLoading ? <Skeleton h={108} /> : (
          <StatCard
            icon={Wallet}
            tone="success"
            label="Tổng đã mua"
            value={vnd(spent)}
            hint={`${paid.length} đơn thành công${truncated ? ' (100 đơn gần nhất)' : ''}`}
          />
        )}
      </div>

      {/* Chuyển đổi giữa Đơn hàng & Hoá đơn / Gói tập đã mua */}
      <div className="row-between" style={{ ['--gap' as string]: '12px' }}>
        <div className="segmented" role="tablist" aria-label="Phân mục lịch sử mua hàng">
          <button
            type="button"
            role="tab"
            aria-selected={tab === 'orders'}
            aria-pressed={tab === 'orders'}
            onClick={() => setTab('orders')}
          >
            <Receipt size={16} aria-hidden="true" style={{ verticalAlign: -3, marginRight: 6 }} />
            Đơn hàng &amp; Hoá đơn
          </button>
          <button
            type="button"
            role="tab"
            aria-selected={tab === 'subscriptions'}
            aria-pressed={tab === 'subscriptions'}
            onClick={() => setTab('subscriptions')}
          >
            <Package size={16} aria-hidden="true" style={{ verticalAlign: -3, marginRight: 6 }} />
            Gói tập đã đăng ký
          </button>
        </div>
      </div>

      {tab === 'orders' ? (
        <>
          {/* Thanh tìm kiếm & lọc đơn mua hàng */}
          <div className="stack" style={{ ['--gap' as string]: '12px' }}>
            <div className="row" style={{ ['--gap' as string]: '10px' }}>
              <div style={{ position: 'relative', flex: '1 1 230px', maxWidth: 320 }}>
                <Search size={16} aria-hidden="true" style={{ position: 'absolute', left: 11, top: '50%', transform: 'translateY(-50%)', color: 'var(--muted)' }} />
                <input
                  className="input"
                  style={{ paddingLeft: 34, paddingRight: codeInput ? 34 : undefined }}
                  placeholder="Tìm mã đơn (VD: PAY-...)"
                  aria-label="Tìm theo mã đơn mua hàng"
                  value={codeInput}
                  onChange={(e) => { setCodeInput(e.target.value); setOrderPage(1); }}
                />
                {codeInput && (
                  <button
                    type="button"
                    className="icon-btn"
                    aria-label="Xoá mã đơn"
                    onClick={() => { setCodeInput(''); setOrderPage(1); }}
                    style={{ position: 'absolute', right: 4, top: '50%', transform: 'translateY(-50%)' }}
                  >
                    <X size={16} />
                  </button>
                )}
              </div>

              <div className="segmented" role="group" aria-label="Lọc trạng thái đơn hàng">
                {ORDER_STATUS_TABS.map(([v, l]) => (
                  <button
                    key={l}
                    type="button"
                    aria-pressed={orderStatus === v}
                    onClick={() => { setOrderStatus(v); setOrderPage(1); }}
                  >
                    {l}
                  </button>
                ))}
              </div>
            </div>

            <div className="row" style={{ ['--gap' as string]: '10px' }}>
              <label className="sr-only" htmlFor="member-pm">Phương thức thanh toán</label>
              <select
                id="member-pm"
                className="select"
                style={{ width: 'auto' }}
                value={paymentMethod}
                onChange={(e) => { setPaymentMethod(e.target.value as PaymentQuery['paymentMethod']); setOrderPage(1); }}
              >
                <option value="">Mọi phương thức</option>
                {Object.entries(methodLabel).map(([k, l]) => <option key={k} value={k}>{l}</option>)}
              </select>

              <label className="row small strong" style={{ ['--gap' as string]: '8px' }}>
                Từ
                <input
                  type="date"
                  className="input"
                  style={{ width: 'auto' }}
                  value={fromDate}
                  onChange={(e) => { setFromDate(e.target.value); setOrderPage(1); }}
                />
              </label>

              <label className="row small strong" style={{ ['--gap' as string]: '8px' }}>
                Đến
                <input
                  type="date"
                  className="input"
                  style={{ width: 'auto' }}
                  value={toDate}
                  onChange={(e) => { setToDate(e.target.value); setOrderPage(1); }}
                />
              </label>

              {hasOrderFilter && (
                <button type="button" className="btn btn-sm btn-ghost" onClick={resetOrderFilters}>
                  Xoá lọc
                </button>
              )}
            </div>
          </div>

          {/* Danh sách đơn hàng */}
          <section className="card card-tight" aria-labelledby="pay-hist" aria-busy={ordersQ.isFetching}>
            <h2 id="pay-hist" className="card-title pay-hist-title">Danh sách đơn mua hàng</h2>
            {ordersQ.isLoading ? (
              <div style={{ padding: 16 }}><SkeletonRows /></div>
            ) : ordersQ.isError ? (
              <div style={{ padding: 16 }}><ErrorBox error={ordersQ.error} onRetry={() => ordersQ.refetch()} /></div>
            ) : !ordersQ.data?.items.length ? (
              <EmptyState
                icon={Receipt}
                title={hasOrderFilter ? 'Không có đơn hàng khớp bộ lọc' : 'Bạn chưa có đơn mua gói nào'}
                text={hasOrderFilter ? 'Thử xoá bộ lọc hoặc đổi khoảng ngày tra cứu.' : 'Đơn hàng, chi tiết thanh toán và hoá đơn điện tử sẽ hiển thị tại đây sau khi bạn đăng ký gói tập.'}
                action={hasOrderFilter
                  ? <button type="button" className="btn btn-secondary btn-sm" onClick={resetOrderFilters}>Xoá bộ lọc</button>
                  : <Link to="/app/plans" className="btn btn-primary btn-sm">Khám phá gói tập</Link>}
              />
            ) : (
              <>
                <div className="table-wrap">
                  <table className="table pay-table no-stack">
                    <thead>
                      <tr>
                        <th>Mã đơn</th>
                        <th>Gói tập &amp; Kỳ hạn</th>
                        <th>Ngày mua</th>
                        <th>Phương thức</th>
                        <th>Trạng thái</th>
                        <th className="num">Số tiền</th>
                        <th className="right">Thao tác</th>
                      </tr>
                    </thead>
                    <tbody>
                      {ordersQ.data.items.map((p) => (
                        <tr key={p.paymentId}>
                          <td className="nowrap"><CopyText value={p.paymentCode} label="mã đơn" /></td>
                          <td>
                            <div className="strong">{p.planName}</div>
                            {p.subscriptionStartDate && p.subscriptionEndDate && (
                              <div className="small muted">
                                Hiệu lực: {dmy(p.subscriptionStartDate)} – {dmy(p.subscriptionEndDate)}
                              </div>
                            )}
                          </td>
                          <td className="nowrap muted">{dmyhm(p.paidAt ?? p.createdAt)}</td>
                          <td className="muted">{methodLabel[p.paymentMethod]}</td>
                          <td><StateBadge state={paymentState(p.status)} /></td>
                          <td className="num pay-amt">{vnd(p.amount)}</td>
                          <td className="right nowrap">
                            <div className="row" style={{ justifyContent: 'flex-end', ['--gap' as string]: '6px', flexWrap: 'nowrap' }}>
                              <button
                                type="button"
                                className="btn btn-ghost btn-sm"
                                onClick={() => setSelectedOrder(p)}
                              >
                                <History size={15} aria-hidden="true" /> Chi tiết
                              </button>
                              {p.invoiceId ? (
                                <Link to={invoicePath('MEMBER', p.paymentId)} className="btn btn-outline btn-sm">
                                  <Receipt size={15} aria-hidden="true" /> Hoá đơn
                                </Link>
                              ) : p.status === 'PENDING' ? (
                                <>
                                  <Link to="/app/plans" className="btn btn-primary btn-sm">Thanh toán</Link>
                                  <button
                                    type="button"
                                    className="btn btn-ghost btn-sm"
                                    disabled={cancelPending.isPending}
                                    onClick={() => cancelPending.mutate(p.paymentId)}
                                  >
                                    Huỷ
                                  </button>
                                </>
                              ) : null}
                            </div>
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>

                {/* Danh sách rút gọn trên mobile */}
                <ul className="pay-list">
                  {ordersQ.data.items.map((p) => (
                    <li key={p.paymentId}>
                      <div className="pl-top">
                        <strong>{p.planName}</strong>
                        <span className="pay-amt">{vnd(p.amount)}</span>
                      </div>
                      {p.subscriptionStartDate && p.subscriptionEndDate && (
                        <div className="pl-meta">Hiệu lực: {dmy(p.subscriptionStartDate)} – {dmy(p.subscriptionEndDate)}</div>
                      )}
                      <div className="pl-meta">{dmyhm(p.paidAt ?? p.createdAt)} · {methodLabel[p.paymentMethod]}</div>
                      <div className="pl-bottom">
                        <StateBadge state={paymentState(p.status)} />
                        <CopyText value={p.paymentCode} label="mã đơn" />
                      </div>
                      <div className="row" style={{ ['--gap' as string]: '8px', marginTop: 4 }}>
                        <button type="button" className="btn btn-secondary btn-sm" onClick={() => setSelectedOrder(p)}>
                          <History size={15} aria-hidden="true" /> Chi tiết đơn
                        </button>
                        {p.invoiceId ? (
                          <Link to={invoicePath('MEMBER', p.paymentId)} className="btn btn-outline btn-sm">
                            <Receipt size={15} aria-hidden="true" /> Xem hoá đơn
                          </Link>
                        ) : p.status === 'PENDING' ? (
                          <>
                            <Link to="/app/plans" className="btn btn-primary btn-sm">Thanh toán tiếp</Link>
                            <button
                              type="button"
                              className="btn btn-ghost btn-sm"
                              disabled={cancelPending.isPending}
                              onClick={() => cancelPending.mutate(p.paymentId)}
                            >
                              Huỷ đơn
                            </button>
                          </>
                        ) : null}
                      </div>
                    </li>
                  ))}
                </ul>

                <div style={{ padding: '8px 16px 16px' }}>
                  <Pager page={orderPage} totalPages={ordersQ.data.pagination.totalPages} onPage={setOrderPage} />
                </div>
              </>
            )}
          </section>
        </>
      ) : (
        /* TAB 2: LỊCH SỬ GÓI TẬP ĐÃ ĐĂNG KÝ */
        <>
          <div className="row">
            <div className="segmented" role="group" aria-label="Lọc trạng thái gói tập">
              {SUB_STATUS_TABS.map(([v, l]) => (
                <button
                  key={l}
                  type="button"
                  aria-pressed={subStatus === v}
                  onClick={() => { setSubStatus(v); setSubPage(1); }}
                >
                  {l}
                </button>
              ))}
            </div>
          </div>

          <section className="card card-tight" aria-labelledby="sub-hist" aria-busy={subsQ.isFetching}>
            <h2 id="sub-hist" className="card-title pay-hist-title">Lịch sử gói tập đã đăng ký</h2>
            {subsQ.isLoading ? (
              <div style={{ padding: 16 }}><SkeletonRows /></div>
            ) : subsQ.isError ? (
              <div style={{ padding: 16 }}><ErrorBox error={subsQ.error} onRetry={() => subsQ.refetch()} /></div>
            ) : !subsQ.data?.items.length ? (
              <EmptyState
                icon={Package}
                title={subStatus ? 'Không có gói tập nào ở trạng thái này' : 'Bạn chưa đăng ký gói tập nào'}
                text="Mọi gói tập bạn đã mua, gia hạn nối tiếp hoặc đã hết hạn đều được lưu tại đây."
                action={!subStatus ? <Link to="/app/plans" className="btn btn-primary btn-sm">Chọn gói tập ngay</Link> : undefined}
              />
            ) : (
              <>
                <div className="table-wrap">
                  <table className="table">
                    <thead>
                      <tr>
                        <th>Gói thành viên</th>
                        <th>Thời hạn hiệu lực</th>
                        <th>Số buổi còn lại</th>
                        <th>Trạng thái</th>
                        <th>Ghi chú</th>
                      </tr>
                    </thead>
                    <tbody>
                      {subsQ.data.items.map((item) => (
                        <tr key={item.subscriptionId}>
                          <td className="strong">{item.planName}</td>
                          <td className="nowrap">{dmy(item.startDate)} – {dmy(item.endDate)}</td>
                          <td>
                            {item.remainingClasses == null
                              ? 'Không giới hạn'
                              : <strong>{item.remainingClasses} buổi</strong>}
                          </td>
                          <td><StatusBadge map={subscriptionStatus} value={item.status} /></td>
                          <td className="small muted">
                            {item.status === 'FROZEN'
                              ? `Bảo lưu từ ${dmy(item.frozenAt)}${item.freezeReason ? ` · ${item.freezeReason}` : ''}`
                              : item.status === 'ACTIVE' && parseDateOnly(item.startDate) > new Date()
                                ? `Sẽ bắt đầu nối tiếp vào ${dmy(item.startDate)}`
                                : '—'}
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
                <div style={{ padding: '8px 16px 16px' }}>
                  <Pager page={subPage} totalPages={subsQ.data.pagination.totalPages} onPage={setSubPage} />
                </div>
              </>
            )}
          </section>
        </>
      )}

      <OrderTimelineDialog
        payment={selectedOrder}
        onClose={() => setSelectedOrder(undefined)}
        onCancelPending={(id) => cancelPending.mutate(id)}
        cancelling={cancelPending.isPending}
      />
    </main>
  );
}

function OrderTimelineDialog({
  payment,
  onClose,
  onCancelPending,
  cancelling,
}: {
  payment?: Payment;
  onClose: () => void;
  onCancelPending: (paymentId: number) => void;
  cancelling: boolean;
}) {
  const timelineQ = useQuery({
    queryKey: ['payment-timeline', payment?.paymentId],
    queryFn: () => paymentsApi.timeline(payment!.paymentId),
    enabled: !!payment,
  });

  return (
    <Dialog
      open={!!payment}
      wide
      onClose={onClose}
      title={payment ? `Chi tiết đơn mua hàng · ${payment.paymentCode}` : 'Chi tiết đơn mua hàng'}
      actions={payment && (
        <>
          {payment.status === 'PENDING' && (
            <>
              <button
                type="button"
                className="btn btn-ghost"
                disabled={cancelling}
                onClick={() => onCancelPending(payment.paymentId)}
              >
                {cancelling && <Spinner />} Huỷ đơn chờ
              </button>
              <Link to="/app/plans" className="btn btn-primary" onClick={onClose}>
                Tiếp tục thanh toán
              </Link>
            </>
          )}
          {payment.invoiceId && (
            <Link to={invoicePath('MEMBER', payment.paymentId)} className="btn btn-outline" onClick={onClose}>
              <Receipt size={16} aria-hidden="true" /> Xem &amp; In hoá đơn
            </Link>
          )}
          <button type="button" className="btn btn-primary" onClick={onClose}>Đóng</button>
        </>
      )}
    >
      {payment && (
        <div className="stack" style={{ ['--gap' as string]: '16px' }}>
          {/* Tóm tắt thông tin đơn */}
          <div style={{ padding: 16, borderRadius: 12, background: 'var(--surface-2)', border: '1px solid var(--line)' }}>
            <div className="row-between" style={{ marginBottom: 12 }}>
              <div>
                <div className="small muted">Gói thành viên đã chọn</div>
                <div style={{ fontSize: 18, fontWeight: 700 }}>{payment.planName}</div>
              </div>
              <StateBadge state={paymentState(payment.status)} />
            </div>

            <dl className="dl">
              <dt>Mã đơn hàng</dt>
              <dd><CopyText value={payment.paymentCode} label="mã đơn" /></dd>

              <dt>Số tiền</dt>
              <dd style={{ fontSize: 16, color: 'var(--forest)' }}>{vnd(payment.amount)}</dd>

              <dt>Phương thức</dt>
              <dd>{methodLabel[payment.paymentMethod]}{payment.gatewayRef ? ` (${payment.gatewayRef})` : ''}</dd>

              <dt>Thời gian tạo đơn</dt>
              <dd>{dmyhm(payment.createdAt)}</dd>

              {payment.paidAt && (
                <>
                  <dt>Thời gian thanh toán</dt>
                  <dd>{dmyhm(payment.paidAt)}</dd>
                </>
              )}

              {payment.subscriptionStartDate && payment.subscriptionEndDate && (
                <>
                  <dt>Kỳ hạn gói tập</dt>
                  <dd>{dmy(payment.subscriptionStartDate)} – {dmy(payment.subscriptionEndDate)}</dd>
                </>
              )}

              {payment.invoiceNumber && (
                <>
                  <dt>Số hoá đơn</dt>
                  <dd>{payment.invoiceNumber}</dd>
                </>
              )}

              {payment.recordedByName && (
                <>
                  <dt>Nhân viên thu tại quầy</dt>
                  <dd>{payment.recordedByName}</dd>
                </>
              )}

              {payment.note && (
                <>
                  <dt>Ghi chú</dt>
                  <dd style={{ fontWeight: 400 }}>{payment.note}</dd>
                </>
              )}
            </dl>
          </div>

          {/* Hành trình đơn hàng (Payment Events Timeline) */}
          <div className="stack" style={{ ['--gap' as string]: '10px' }}>
            <span className="label">Hành trình xử lý đơn hàng</span>
            {timelineQ.isLoading ? (
              <SkeletonRows rows={2} />
            ) : timelineQ.isError ? (
              <ErrorBox error={timelineQ.error} onRetry={() => timelineQ.refetch()} />
            ) : !timelineQ.data?.events.length ? (
              <div className="small muted">
                Đơn hàng được tạo lúc {dmyhm(payment.createdAt)}
                {payment.paidAt ? ` và hoàn tất thanh toán lúc ${dmyhm(payment.paidAt)}.` : '.'}
              </div>
            ) : (
              <ol className="stack" style={{ listStyle: 'none', margin: 0, padding: 0, ['--gap' as string]: '10px' }}>
                {timelineQ.data.events.map((ev) => {
                  const Icon = ev.status === 'PAID'
                    ? CheckCircle2
                    : ev.status === 'REFUNDED'
                      ? RotateCcw
                      : ev.status === 'FAILED'
                        ? XCircle
                        : Clock;
                  const color = ev.status === 'PAID'
                    ? 'var(--success)'
                    : ev.status === 'FAILED'
                      ? 'var(--danger)'
                      : ev.status === 'REFUNDED'
                        ? 'var(--muted)'
                        : 'var(--warn)';
                  return (
                    <li
                      key={ev.id}
                      className="row"
                      style={{
                        alignItems: 'flex-start',
                        padding: '10px 14px',
                        borderRadius: 10,
                        border: '1px solid var(--line-soft)',
                        ['--gap' as string]: '12px',
                        flexWrap: 'nowrap',
                      }}
                    >
                      <Icon size={18} aria-hidden="true" style={{ color, flex: 'none', marginTop: 2 }} />
                      <div style={{ flex: 1, minWidth: 0 }}>
                        <div className="row-between" style={{ ['--gap' as string]: '8px' }}>
                          <span className="strong">{EVENT_ACTION_LABEL[ev.action] ?? ev.action}</span>
                          <span className="small muted mono">{dmyhm(ev.createdAt)}</span>
                        </div>
                        {ev.note && <div className="small muted" style={{ marginTop: 2 }}>{ev.note}</div>}
                      </div>
                    </li>
                  );
                })}
              </ol>
            )}
          </div>
        </div>
      )}
    </Dialog>
  );
}
