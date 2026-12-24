import { useMemo, useState } from 'react';
import { Banknote, Bell, Clock, CreditCard, Dumbbell, Package, QrCode, Ticket, Users } from 'lucide-react';
import { Link } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { reportsApi, paymentsApi } from '../../api/endpoints';
import type { ClassOccupancy, DailyRevenue } from '../../api/types';
import { addDays, dmy, dow, dowLong, hm, num, toDateOnly, vnd } from '../../lib/format';
import { Empty, ErrorBox, Skeleton, SkeletonRows } from '../../components/ui';

// Bảng màu phân loại đã kiểm tra mù màu (dataviz validator): xanh dương · cam · xanh ngọc.
const SERIES = [
  { key: 'cash', label: 'Tiền mặt', color: '#257DE0', methods: ['CASH'] },
  { key: 'pos', label: 'Thẻ POS', color: '#F47230', methods: ['CARD_POS'] },
  { key: 'transfer', label: 'Chuyển khoản / QR', color: '#00B894', methods: ['BANK_TRANSFER', 'ONLINE_GATEWAY'] },
] as const;

/** Khớp giới hạn của API báo cáo (to − from ≤ 366 ngày). */
const MAX_RANGE_DAYS = 366;

export default function Dashboard() {
  const [fromDate, setFromDate] = useState<string>(() => toDateOnly(addDays(new Date(), -6)));
  const [toDate, setToDate] = useState<string>(() => toDateOnly(new Date()));
  const [showTable, setShowTable] = useState(false);
  const [showAllOcc, setShowAllOcc] = useState(false);
  const today = new Date();
  const from = fromDate;
  const to = toDate;
  const rawDays = Math.round((new Date(`${to}T00:00:00`).getTime() - new Date(`${from}T00:00:00`).getTime()) / 86_400_000) + 1;
  const days = Number.isFinite(rawDays) && rawDays > 0 ? rawDays : 7;

  const setPreset = (n: number) => {
    const t0 = toDateOnly(today);
    setToDate(t0);
    setFromDate(toDateOnly(addDays(today, -(n - 1))));
  };
  const isPreset = (n: number) => {
    const t0 = toDateOnly(today);
    return toDate === t0 && fromDate === toDateOnly(addDays(today, -(n - 1)));
  };
  // Backend giới hạn khoảng ngày tối đa 366 ngày: đổi một đầu thì kéo đầu kia theo, không để vượt.
  const shift = (v: string, n: number) => toDateOnly(addDays(new Date(`${v}T00:00:00`), n));
  const onFromChange = (v: string) => {
    if (!v) return;
    setFromDate(v);
    if (v > toDate) setToDate(v);
    else if (toDate > shift(v, MAX_RANGE_DAYS)) setToDate(shift(v, MAX_RANGE_DAYS));
  };
  const onToChange = (v: string) => {
    if (!v) return;
    setToDate(v);
    if (v < fromDate) setFromDate(v);
    else if (fromDate < shift(v, -MAX_RANGE_DAYS)) setFromDate(shift(v, -MAX_RANGE_DAYS));
  };

  const summary = useQuery({ queryKey: ['reports', 'summary'], queryFn: reportsApi.summary, refetchInterval: 60_000 });
  const revenue = useQuery({ queryKey: ['reports', 'revenue', from, to], queryFn: () => reportsApi.dailyRevenue(from, to) });
  const occ = useQuery({
    queryKey: ['reports', 'occupancy'],
    queryFn: () => reportsApi.occupancy(toDateOnly(addDays(today, -7)), toDateOnly(addDays(today, 7))),
  });
  const overview = useQuery({ queryKey: ['reports', 'overview'], queryFn: reportsApi.membershipOverview });
  const recentPayments = useQuery({
    queryKey: ['payments', 'recent', 8],
    queryFn: () => paymentsApi.list({ page: 1, pageSize: 8 }).then((r) => r.items),
    refetchInterval: 120_000,
  });

  const s = summary.data;
  const kpis = s ? [
    { label: 'Thực thu hôm nay', value: vnd(s.netRevenueToday), icon: Banknote,
      note: s.refundsToday > 0 ? `Thu ${vnd(s.revenueToday)} − hoàn ${vnd(s.refundsToday)}` : s.revenueToday > 0 ? 'Đã thanh toán' : 'Chưa có giao dịch' },
    { label: `Thực thu tháng ${today.getMonth() + 1}`, value: vnd(s.netRevenueThisMonth), icon: Package,
      note: `${s.paidTransactionsThisMonth} giao dịch`
        + (s.refundedTransactionsThisMonth > 0 ? ` (${s.refundedTransactionsThisMonth} đã hoàn)` : '')
        + (s.refundsThisMonth > 0 ? ` · hoàn ${vnd(s.refundsThisMonth)}` : '') },
    { label: 'Gói đang hoạt động', value: num(s.activeSubscriptions), icon: Dumbbell, note: `trên ${num(s.totalMembers)} hội viên` },
    { label: 'Hội viên mới tháng này', value: num(s.newMembersThisMonth), icon: Users, note: `Tổng ${num(s.totalMembers)}` },
    { label: 'Sắp hết hạn (7 ngày)', value: num(s.expiringIn7Days), icon: Clock, note: s.expiringIn7Days ? 'Nên nhắc gia hạn' : 'Không có', warn: s.expiringIn7Days > 0 },
    { label: 'Đơn chờ thanh toán', value: num(s.pendingPayments), icon: Ticket, note: s.pendingPayments ? 'Chờ đối chiếu' : 'Đã xử lý hết', warn: s.pendingPayments > 0, to: '/desk' },
  ] : [];

  const topClasses = useMemo(() => {
    if (!occ.data) return [];
    const map = new Map<string, { name: string; enrolled: number; capacity: number; sessions: number }>();
    for (const o of occ.data) {
      const cur = map.get(o.className) ?? { name: o.className, enrolled: 0, capacity: 0, sessions: 0 };
      cur.enrolled += o.enrolledCount;
      cur.capacity += o.maxCapacity;
      cur.sessions += 1;
      map.set(o.className, cur);
    }
    return [...map.values()]
      .map((x) => ({ ...x, fill: x.capacity ? (x.enrolled / x.capacity) * 100 : 0 }))
      .sort((a, b) => b.fill - a.fill)
      .slice(0, 5);
  }, [occ.data]);

  // Thực thu theo phương thức = thu − hoàn (cùng phương thức), khớp với ô KPI "Thực thu".
  const methodTotals = useMemo(() => {
    const t: Record<string, { gross: number; refund: number }> = {};
    for (const r of revenue.data ?? []) {
      const cur = t[r.paymentMethod] ?? { gross: 0, refund: 0 };
      cur.gross += r.grossRevenue;
      cur.refund += r.refundAmount ?? 0;
      t[r.paymentMethod] = cur;
    }
    return t;
  }, [revenue.data]);
  const byMethod = SERIES.map((s) => {
    const gross = s.methods.reduce((a, m) => a + (methodTotals[m]?.gross ?? 0), 0);
    const refund = s.methods.reduce((a, m) => a + (methodTotals[m]?.refund ?? 0), 0);
    return { label: s.label, color: s.color, gross, refund, value: gross - refund };
  });
  const maxMethod = Math.max(1, ...byMethod.map((m) => m.value));
  const methodTotal = byMethod.reduce((a, m) => a + m.value, 0);
  const methodActivity = byMethod.some((m) => m.gross > 0 || m.refund > 0);

  return (
    <main className="page">
      {/* Hero banner */}
      <section className="hero">
        <div className="row-between">
          <div>
            <h1 style={{ margin: 0, fontSize: 26, fontWeight: 800, letterSpacing: '-0.03em' }}>Tổng quan</h1>
            <p style={{ margin: '10px 0 0', color: 'rgba(230,238,255,.82)', fontSize: 14, maxWidth: 560 }}>
              {dowLong(today)} {dmy(today)} · Dữ liệu tự cập nhật mỗi phút
            </p>
          </div>
          <div className="row" style={{ ['--gap' as string]: '10px' }}>
            <Link to="/desk/checkin" className="btn btn-primary">
              <QrCode size={17} aria-hidden="true" /> Điểm danh quầy
            </Link>
            <Link to="/desk/members" className="btn btn-outline">
              <Users size={17} aria-hidden="true" /> Quản lý hội viên
            </Link>
          </div>
        </div>
        <div className="hero-meta">
          <span className="badge badge-neutral">{s?.activeSubscriptions ?? 0} gói hoạt động</span>
          <span className="badge badge-neutral">{s?.totalMembers ?? 0} hội viên</span>
          <span className="badge badge-neutral">{s?.expiringIn7Days ?? 0} hết hạn sớm</span>
        </div>
      </section>

      {/* KPI */}
      {summary.isError ? (
        <ErrorBox error={summary.error} onRetry={() => summary.refetch()} />
      ) : (
        <div className="grid-auto" style={{ ['--min' as string]: '170px', gap: 12 }}>
          {summary.isLoading ? Array.from({ length: 6 }, (_, i) => <Skeleton key={i} h={112} />)
            : kpis.map((k) => {
              const body = (
                <div className="stack" style={{ gap: '6px' }}>
                  <div className="row-between small" style={{ alignItems: 'center' }}>
                    <span className="strong muted">{k.label}</span>
                    {k.icon && <k.icon size={16} style={{ color: k.warn ? 'var(--warn)' : 'var(--muted)' }} aria-hidden="true" />}
                  </div>
                  <span className="kpi-value" style={{ display: 'block', fontSize: 'clamp(18px, 10cqi, 26px)' }}>{k.value}</span>
                  {k.note && <span className="small" style={{ color: k.warn ? 'var(--warn)' : 'var(--muted)', fontWeight: k.warn ? 700 : 400 }}>{k.note}</span>}
                </div>
              );
              return k.to
                ? <Link key={k.label} to={k.to} className="card kpi" style={{ textDecoration: 'none', color: 'inherit' }}>{body}</Link>
                : <div key={k.label} className="card kpi">{body}</div>;
            })}
        </div>
      )}

      {/* Quick actions */}
      <section className="card stack" style={{ ['--gap' as string]: '14px' }}>
        <div className="row-between small" style={{ alignItems: 'center' }}>
          <span className="strong">Xử lý ngay</span>
          <span className="muted">Những tác vụ thường dùng nhất của quản lý</span>
        </div>
        <div className="grid-auto" style={{ ['--min' as string]: '160px', gap: 10 }}>
          <Link to="/desk/checkin" className="quick-link">
            <div className="ql-ico"><QrCode size={18} aria-hidden="true" /></div>
            <div>
              <div className="ql-title">Điểm danh Check-in</div>
              <div className="ql-sub">Quét mã hội viên · điểm danh buổi</div>
            </div>
          </Link>
          <Link to="/desk/members" className="quick-link">
            <div className="ql-ico"><Users size={18} aria-hidden="true" /></div>
            <div>
              <div className="ql-title">Hội viên &amp; gói tập</div>
              <div className="ql-sub">Xem danh sách · gia hạn gói</div>
            </div>
          </Link>
          <Link to="/desk/payments" className="quick-link">
            <div className="ql-ico"><CreditCard size={18} aria-hidden="true" /></div>
            <div>
              <div className="ql-title">Thu tiền &amp; hoá đơn</div>
              <div className="ql-sub">Thu tại quầy · đối chiếu giao dịch</div>
            </div>
          </Link>
          <Link to="/desk/support" className="quick-link">
            <div className="ql-ico"><Bell size={18} aria-hidden="true" /></div>
            <div>
              <div className="ql-title">Yêu cầu hỗ trợ</div>
              <div className="ql-sub">Xem và trả lời yêu cầu của hội viên</div>
            </div>
          </Link>
        </div>
      </section>

      {/* Charts */}
      <section className="card stack" aria-labelledby="dt" style={{ ['--gap' as string]: '16px' }}>
        <div className="row-between" style={{ alignItems: 'center', flexWrap: 'wrap', gap: 12 }}>
          <span className="strong">Doanh thu</span>
          <div className="row" style={{ alignItems: 'center', flexWrap: 'wrap', gap: 8 }}>
            <div className="segmented" role="group" aria-label="Mốc thời gian nhanh">
              {[7, 30, 90].map((r) => (
                <button key={r} type="button" aria-pressed={isPreset(r)} onClick={() => setPreset(r)}>{r} ngày</button>
              ))}
            </div>
            <div className="row" style={{ alignItems: 'center', gap: 6 }}>
              <input type="date" className="input" style={{ width: 150 }} value={fromDate} max={toDate}
                onChange={(e) => onFromChange(e.target.value)} aria-label="Từ ngày" />
              <span className="muted small">→</span>
              <input type="date" className="input" style={{ width: 150 }} value={toDate} min={fromDate}
                onChange={(e) => onToChange(e.target.value)} aria-label="Đến ngày" />
            </div>
            <span className="small muted" title={`Tối đa ${MAX_RANGE_DAYS + 1} ngày`}>{days} ngày</span>
          </div>
        </div>
        <RevenueChart rows={revenue.data} loading={revenue.isLoading} error={revenue.error} from={from} days={days} onRetry={() => revenue.refetch()} showTable={showTable} setShowTable={setShowTable} />
      </section>

      {/* Donut: gói theo trạng thái */}
      {overview.data ? (
        <section className="card stack" style={{ ['--gap' as string]: '14px' }} aria-label="Tổng quan gói theo trạng thái">
          <div className="row-between small" style={{ alignItems: 'center' }}>
            <span className="strong">Gói theo trạng thái</span>
            <span className="muted small">{overview.data.reduce((a, o) => a + o.activeSubscriptions + o.queuedSubscriptions + o.frozenSubscriptions + o.pendingSubscriptions + o.expiredSubscriptions, 0)} tổng đăng ký</span>
          </div>
          <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 16 }}>
            <div className="stack" style={{ gap: '10px', padding: '10px', borderRadius: 12, background: 'var(--surface-2)', border: '1px solid var(--line)' }}>
              <div className="row-between small">
                <span className="strong">Đang dùng</span><span className="badge badge-success">{overview.data.reduce((a, o) => a + o.activeSubscriptions, 0)}</span>
              </div>
              <div className="row-between small">
                <span className="strong">Chờ tới lượt</span><span className="badge badge-neutral">{overview.data.reduce((a, o) => a + o.queuedSubscriptions, 0)}</span>
              </div>
              <div className="row-between small">
                <span className="strong">Tạm ngưng</span><span className="badge badge-warn">{overview.data.reduce((a, o) => a + o.frozenSubscriptions, 0)}</span>
              </div>
              <div className="row-between small">
                <span className="strong">Chờ thanh toán</span><span className="badge badge-neutral">{overview.data.reduce((a, o) => a + o.pendingSubscriptions, 0)}</span>
              </div>
              <div className="row-between small">
                <span className="strong">Hết hạn</span><span className="badge badge-danger">{overview.data.reduce((a, o) => a + o.expiredSubscriptions, 0)}</span>
              </div>
            </div>
            <Donut values={[
              { label: 'Đang dùng', value: overview.data.reduce((a, o) => a + o.activeSubscriptions, 0), color: 'var(--success)' },
              { label: 'Chờ tới lượt', value: overview.data.reduce((a, o) => a + o.queuedSubscriptions, 0), color: 'var(--info)' },
              { label: 'Tạm ngưng', value: overview.data.reduce((a, o) => a + o.frozenSubscriptions, 0), color: 'var(--muted)' },
              { label: 'Chờ thanh toán', value: overview.data.reduce((a, o) => a + o.pendingSubscriptions, 0), color: 'var(--warn)' },
              { label: 'Hết hạn', value: overview.data.reduce((a, o) => a + o.expiredSubscriptions, 0), color: 'var(--danger)' },
            ]} />
          </div>
        </section>
      ) : null}

      {/* Hoạt động gần đây */}
      {recentPayments.data ? (
        <section className="card stack" style={{ ['--gap' as string]: '14px' }} aria-label="Hoạt động thanh toán gần đây">
          <div className="row-between small" style={{ alignItems: 'center' }}>
            <span className="strong">Hoạt động gần đây</span>
            <span className="muted small">Giao dịch thanh toán mới nhất</span>
          </div>
          {recentPayments.isLoading ? (
            <SkeletonRows rows={6} />
          ) : recentPayments.isError ? (
            <ErrorBox error={recentPayments.error} />
          ) : (
            <div className="stack" style={{ gap: 8 }}>
              {recentPayments.data.map((p) => (
                <div key={p.paymentId} className="row-between small" style={{ padding: '8px 12px', borderRadius: 10, background: 'var(--surface)', border: '1px solid var(--line)' }}>
                  <div style={{ minWidth: 0, display: 'flex', flexDirection: 'column', gap: 2 }}>
                    <span className="strong" style={{ fontSize: 13 }}>{p.memberName}</span>
                    <span className="muted" style={{ fontSize: 12.5 }}>{p.planName} · {dmy(p.paidAt ?? p.createdAt)} · {hm(p.paidAt ?? p.createdAt)}</span>
                  </div>
                  <div className="row" style={{ gap: 8, alignItems: 'center' }}>
                    <span className={`badge ${p.status === 'PAID' ? 'badge-success' : p.status === 'PENDING' ? 'badge-warn' : 'badge-danger'}`}>
                      {p.status === 'PAID' ? 'Đã thanh toán' : p.status === 'PENDING' ? 'Chờ thanh toán' : 'Thất bại'}
                    </span>
                    <span className="muted small mono">{vnd(p.amount)}</span>
                  </div>
                </div>
              ))}
            </div>
          )}
        </section>
      ) : null}

      {/* Top lớp + tỉ trọng phương thức */}
      <div className="split">
        <section className="main card stack" style={{ ['--gap' as string]: '14px' }} aria-label="Top lớp theo mức lấp đầy">
          <div className="row-between small" style={{ alignItems: 'center' }}>
            <span className="strong">Top lớp theo mức lấp đầy</span>
            <span className="muted small">±7 ngày</span>
          </div>
          {occ.isLoading ? <SkeletonRows rows={4} /> : (
            <div className="stack" style={{ ['--gap' as string]: '12px' }}>
              {topClasses.length ? topClasses.map((c) => (
                <div key={c.name} className="stack" style={{ ['--gap' as string]: '6px' }}>
                  <div className="row-between small">
                    <span><strong>{c.name}</strong> <span className="muted">· {c.sessions} buổi</span></span>
                    <span className="strong mono">{Math.round(c.fill)}%</span>
                  </div>
                  <div className="bar" style={{ height: 8 }} aria-label={`Mức lấp đầy ${Math.round(c.fill)}%`}><span style={{ width: `${Math.min(100, c.fill)}%` }} /></div>
                </div>
              )) : <Empty title="Chưa có dữ liệu lớp trong khoảng này" />}
            </div>
          )}
        </section>

        <section className="side card stack" style={{ ['--gap' as string]: '14px' }} aria-label="Tỉ trọng doanh thu theo phương thức">
          <div className="row-between small" style={{ alignItems: 'center' }}>
            <span className="strong">Thực thu theo phương thức</span>
            <span className="muted small">{days} ngày · {vnd(methodTotal)}</span>
          </div>
          {revenue.isLoading ? <SkeletonRows rows={3} /> : !methodActivity ? <Empty title="Chưa có doanh thu trong khoảng này" /> : (
            <div className="stack" style={{ ['--gap' as string]: '14px' }}>
              {byMethod.map((m) => (
                <div key={m.label} className="stack" style={{ ['--gap' as string]: '6px' }}>
                  <div className="row-between small">
                    <span className="row" style={{ ['--gap' as string]: '8px', alignItems: 'center' }}>
                      <span style={{ width: 10, height: 10, borderRadius: 3, background: m.color }} aria-hidden="true" />{m.label}
                    </span>
                    <span className="strong mono">
                      {vnd(m.value)}
                      {methodTotal > 0 && m.value > 0 && <span className="muted"> · {Math.round((m.value / methodTotal) * 100)}%</span>}
                    </span>
                  </div>
                  <div className="bar" style={{ height: 8 }} aria-label={`${m.label}: thực thu ${vnd(m.value)}`}>
                    <span style={{ width: `${Math.max(0, m.value / maxMethod) * 100}%`, background: m.color }} />
                  </div>
                  {m.refund > 0 && (
                    <span className="small muted">Thu {vnd(m.gross)} − hoàn {vnd(m.refund)}</span>
                  )}
                </div>
              ))}
            </div>
          )}
        </section>
      </div>

      <div className="split">
        <section className="main card stack" aria-labelledby="lap-day" style={{ ['--gap' as string]: '16px' }}>
          <div className="row-between small" style={{ alignItems: 'center' }}>
            <h2 id="lap-day" className="card-title">Lấp đầy theo đăng ký &amp; tham dự thực tế (±7 ngày)</h2>
            <button type="button" className="btn btn-sm btn-ghost" aria-expanded={showAllOcc} onClick={() => setShowAllOcc((v) => !v)}>
              {showAllOcc ? 'Thu gọn' : `Xem tất cả ${occ.data?.length ?? 0} buổi`}
            </button>
          </div>
          {occ.isLoading ? <SkeletonRows rows={4} />
            : occ.isError ? <ErrorBox error={occ.error} onRetry={() => occ.refetch()} />
            : !occ.data?.length ? <Empty title="Chưa có buổi học trong khoảng này" />
            : <OccupancyGroups rows={occ.data} showAll={showAllOcc} />}
        </section>

        <section className="side card card-tight" aria-labelledby="goi-tq">
          <h2 id="goi-tq" className="card-title" style={{ padding: '16px 16px 4px' }}>Gói theo trạng thái</h2>
          {overview.isLoading ? <div style={{ padding: 16 }}><SkeletonRows rows={4} /></div>
            : overview.isError ? <div style={{ padding: 16 }}><ErrorBox error={overview.error} /></div>
            : (
              <div className="table-wrap">
                <table className="table">
                  <thead><tr><th>Gói</th><th className="num">Đang dùng</th><th className="num">Chờ lượt</th><th className="num">Tạm ngưng</th><th className="num">Chờ TT</th><th className="num">Hết hạn</th></tr></thead>
                  <tbody>
                    {overview.data?.map((o) => (
                      <tr key={o.planCode}>
                        <th scope="row" style={{ textAlign: 'left', fontWeight: 700, padding: 16 }}>{o.planName}<div className="small muted">{o.planCode}</div></th>
                        <td className="num strong">{o.activeSubscriptions}</td>
                        <td className="num">{o.queuedSubscriptions}</td>
                        <td className="num">{o.frozenSubscriptions}</td>
                        <td className="num">{o.pendingSubscriptions}</td>
                        <td className="num">{o.expiredSubscriptions}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
        </section>
      </div>
    </main>
  );
}

const GROUP_LIMIT = 5;

/** Tách buổi đã diễn ra (mới nhất trước) và sắp tới (gần nhất trước); mỗi nhóm có nút xem tất cả. */
function OccupancyGroups({ rows, showAll }: { rows: ClassOccupancy[]; showAll: boolean }) {
  const now = Date.now();
  const past = rows.filter((o) => new Date(o.startTime).getTime() <= now)
    .sort((a, b) => new Date(b.startTime).getTime() - new Date(a.startTime).getTime());
  const upcoming = rows.filter((o) => new Date(o.startTime).getTime() > now)
    .sort((a, b) => new Date(a.startTime).getTime() - new Date(b.startTime).getTime());

  const totalEnrolled = past.reduce((a, o) => a + o.enrolledCount, 0);
  const totalAttended = past.reduce((a, o) => a + o.attendedCount, 0);
  const pastNote = totalEnrolled > 0
    ? `Tham dự ${totalAttended}/${totalEnrolled} lượt đăng ký · ${Math.round((totalAttended / totalEnrolled) * 100)}%`
    : undefined;

  return (
    <>
      <OccupancyGroup title="Đã diễn ra" note={pastNote} rows={past} past emptyText="Chưa có buổi nào diễn ra trong 7 ngày qua." showAll={showAll} />
      <OccupancyGroup title="Sắp tới" rows={upcoming} past={false} emptyText="Không có buổi nào trong 7 ngày tới." showAll={showAll} />
    </>
  );
}

function OccupancyGroup({ title, note, rows, past, emptyText, showAll }: {
  title: string; note?: string; rows: ClassOccupancy[]; past: boolean; emptyText: string; showAll: boolean;
}) {
  const visible = showAll ? rows : rows.slice(0, GROUP_LIMIT);
  return (
    <div className="stack" style={{ ['--gap' as string]: '12px' }}>
      <div className="row-between small" style={{ borderBottom: '1px solid var(--line)', paddingBottom: 6 }}>
        <span className="strong">{title} <span className="muted">({rows.length} buổi)</span></span>
        {note && <span className="muted">{note}</span>}
      </div>
      {!rows.length ? <span className="small muted">{emptyText}</span>
        : visible.map((o) => <OccupancyRow key={o.sessionId} o={o} past={past} />)}
    </div>
  );
}

function OccupancyRow({ o, past }: { o: ClassOccupancy; past: boolean }) {
  const fillPct = Math.round(o.fillRatePercent);
  const attendancePct = Math.round(o.attendanceRatePercent);
  return (
    <div className="stack" style={{ ['--gap' as string]: '8px' }}>
      <div className="row-between small" style={{ flexWrap: 'nowrap' }}>
        <span style={{ minWidth: 0 }}><strong>{o.className}</strong> <span className="muted">· {dow(o.startTime)} {dmy(o.startTime).slice(0, 5)} {hm(o.startTime)}</span></span>
        <span className="strong nowrap mono" title="Đã đăng ký / sức chứa">{o.enrolledCount}/{o.maxCapacity}</span>
      </div>
      <div className="bar" style={{ height: 8 }} aria-label={`Lấp đầy theo đăng ký ${fillPct}%`}><span style={{ width: `${Math.min(100, fillPct)}%` }} /></div>
      {past && (
        <>
          <div className="row-between small">
            <span className="muted">Tham dự thực tế</span>
            <span className="strong nowrap mono" title="Đã điểm danh / đã đăng ký">
              {o.enrolledCount > 0 ? `${o.attendedCount}/${o.enrolledCount} · ${attendancePct}%` : 'Không có đăng ký'}
            </span>
          </div>
          {o.enrolledCount > 0 && <div className="bar" style={{ height: 8 }} aria-label={`Tham dự thực tế ${attendancePct}%`}><span style={{ width: `${Math.min(100, attendancePct)}%`, background: 'var(--success)' }} /></div>}
        </>
      )}
    </div>
  );
}

function niceMax(v: number) {
  if (v <= 0) return 1_000_000;
  const p = 10 ** Math.floor(Math.log10(v));
  const m = [1, 2, 2.5, 5, 10].find((x) => x * p >= v)!;
  return m * p;
}
const short = (v: number) => (v >= 1_000_000 ? `${num(Math.round((v / 1_000_000) * 10) / 10)} tr` : v >= 1000 ? `${num(Math.round(v / 1000))}k` : num(v));

function RevenueChart({ rows, loading, error, from, days, onRetry, showTable, setShowTable }: {
  rows?: DailyRevenue[]; loading: boolean; error: unknown; from: string; days: number; onRetry: () => void; showTable: boolean; setShowTable: (v: boolean) => void;
}) {
  const [hover, setHover] = useState<number>(-1);

  const data = useMemo(() => {
    const start = new Date(`${from}T00:00:00`);
    return Array.from({ length: days }, (_, i) => {
      const d = addDays(start, i);
      const key = toDateOnly(d);
      const values = SERIES.map((s) => (rows ?? [])
        .filter((r) => r.reportDate === key && (s.methods as readonly string[]).includes(r.paymentMethod))
        .reduce((a, r) => a + r.grossRevenue, 0));
      const refund = (rows ?? []).filter((r) => r.reportDate === key).reduce((a, r) => a + (r.refundAmount ?? 0), 0);
      return { d, key, values, refund, total: values.reduce((a, b) => a + b, 0) };
    });
  }, [rows, from, days]);

  const max = niceMax(Math.max(0, ...data.map((d) => d.total)));
  const ticks = [1, 0.75, 0.5, 0.25, 0].map((t) => t * max);
  const grand = data.reduce((a, d) => a + d.total, 0);
  const refunds = (rows ?? []).reduce((a, r) => a + (r.refundAmount ?? 0), 0);
  const h = data[hover];

  return (
    <>
      <div className="row-between" style={{ alignItems: 'flex-start' }}>
        <div>
          <h2 id="dt" className="card-title">Doanh thu theo ngày và phương thức</h2>
          <p className="small muted" style={{ margin: '4px 0 0', minHeight: 20 }} aria-live="polite">
            {h ? `${dowLong(h.d)} ${dmy(h.d)}: thu ${vnd(h.total)} — ${SERIES.map((s, i) => `${s.label} ${vnd(h.values[i])}`).join(', ')}`
                + (h.refund > 0 ? ` · hoàn ${vnd(h.refund)} · thực thu ${vnd(h.total - h.refund)}` : '')
              : `Tổng ${days} ngày: ${vnd(grand)}`
                + (refunds > 0 ? ` · hoàn tiền ${vnd(refunds)} · thực thu ${vnd(grand - refunds)}` : '')
                + '. Rê chuột lên cột để xem chi tiết.'}
          </p>
        </div>
        <ul aria-label="Chú thích" className="row" style={{ listStyle: 'none', margin: 0, padding: 0, ['--gap' as string]: '16px' }}>
          {SERIES.map((s) => (
            <li key={s.key} className="row small" style={{ ['--gap' as string]: '8px' }}>
              <span style={{ width: 12, height: 12, borderRadius: 3, background: s.color }} aria-hidden="true" />{s.label}
            </li>
          ))}
          {refunds > 0 && (
            <li className="row small" style={{ ['--gap' as string]: '8px' }}>
              <span style={{ width: 8, height: 8, borderRadius: '50%', background: 'var(--danger)' }} aria-hidden="true" />Ngày có hoàn tiền
            </li>
          )}
        </ul>
      </div>

      {loading ? <Skeleton h={260} /> : error ? <ErrorBox error={error} onRetry={onRetry} /> : (
        <div role="img" aria-label={`Biểu đồ cột chồng doanh thu ${days} ngày, tổng ${vnd(grand)}`} style={{ display: 'flex', gap: 12 }}>
          <div aria-hidden="true" className="small muted mono" style={{ width: 52, flex: 'none', height: 240, display: 'flex', flexDirection: 'column', justifyContent: 'space-between', textAlign: 'right' }}>
            {ticks.map((t) => <span key={t} style={{ lineHeight: '1px' }}>{short(t)}</span>)}
          </div>
          <div style={{ flex: 1, minWidth: 0 }}>
            <div style={{ position: 'relative', height: 240 }} onMouseLeave={() => setHover(-1)}>
              <div aria-hidden="true" style={{ position: 'absolute', inset: 0, display: 'flex', flexDirection: 'column', justifyContent: 'space-between' }}>
                {ticks.map((t, i) => <div key={t} style={{ height: 1, background: i === ticks.length - 1 ? 'var(--line)' : '#eef2f7' }} />)}
              </div>
              <div style={{ position: 'absolute', inset: 0, display: 'grid', gridTemplateColumns: `repeat(${days}, minmax(0, 1fr))`, gap: days > 14 ? 3 : 12 }}>
                {data.map((d, i) => {
                  const top = d.values.reduce((t, v, j) => (v > 0 ? j : t), -1);
                  return (
                    <div key={d.key} onMouseEnter={() => setHover(i)} onFocus={() => setHover(i)} tabIndex={0}
                      aria-label={`${dmy(d.d)}: thu ${vnd(d.total)}` + (d.refund > 0 ? `, hoàn ${vnd(d.refund)}` : '')}
                      style={{ position: 'relative', height: '100%', display: 'flex', flexDirection: 'column-reverse', gap: 2, borderRadius: 6, background: hover === i ? 'var(--primary-soft)' : undefined, outline: 'none' }}>
                      {d.refund > 0 && (
                        <span title={`${dmy(d.d)} · hoàn ${vnd(d.refund)}`} aria-hidden="true"
                          style={{ position: 'absolute', top: 2, left: '50%', transform: 'translateX(-50%)', width: 8, height: 8, borderRadius: '50%', background: 'var(--danger)' }} />
                      )}
                      {SERIES.map((s, j) => d.values[j] > 0 && (
                        <div key={s.key} title={`${dmy(d.d)} · ${s.label}: ${vnd(d.values[j])}`}
                          style={{ flex: 'none', height: `${(d.values[j] / max) * 100}%`, background: s.color, borderRadius: j === top ? '4px 4px 0 0' : 0 }} />
                      ))}
                    </div>
                  );
                })}
              </div>
            </div>
            <div aria-hidden="true" className="small muted chart-x" style={{ display: 'grid', gridTemplateColumns: `repeat(${days}, minmax(0, 1fr))`, gap: days > 14 ? 3 : 12, textAlign: 'center', marginTop: 8 }}>
              {data.map((d, i) => <span key={d.key}>{days > 14 && i % 5 !== 0 && i !== days - 1 ? '' : dmy(d.d).slice(0, 5)}</span>)}
            </div>
          </div>
        </div>
      )}

      <button type="button" className="btn btn-sm btn-ghost" style={{ alignSelf: 'flex-start' }} aria-expanded={showTable} onClick={() => setShowTable(true)}>
        Xem bảng số liệu
      </button>
      {showTable && (
        <div className="table-wrap" style={{ marginTop: 10 }}>
          <table className="table">
            <thead><tr><th>Ngày</th>{SERIES.map((s) => <th key={s.key} className="num">{s.label}</th>)}<th className="num">Tổng thu</th><th className="num">Hoàn</th><th className="num">Thực thu</th></tr></thead>
            <tbody>
              {data.filter((d) => d.total > 0 || d.refund > 0).map((d) => (
                <tr key={d.key}>
                  <td>{dmy(d.d)}</td>
                  {d.values.map((v, j) => <td key={j} className="num">{vnd(v)}</td>)}
                  <td className="num">{vnd(d.total)}</td>
                  <td className="num">{d.refund > 0 ? `− ${vnd(d.refund)}` : '—'}</td>
                  <td className="num strong">{vnd(d.total - d.refund)}</td>
                </tr>
              ))}
              {!data.some((d) => d.total > 0 || d.refund > 0) && <tr><td colSpan={SERIES.length + 4} className="muted">Không có doanh thu trong khoảng này.</td></tr>}
            </tbody>
            {data.some((d) => d.total > 0 || d.refund > 0) && (
              <tfoot>
                <tr>
                  <th scope="row" style={{ textAlign: 'left' }}>Cộng</th>
                  {SERIES.map((s, j) => <td key={s.key} className="num strong">{vnd(data.reduce((a, d) => a + d.values[j], 0))}</td>)}
                  <td className="num strong">{vnd(grand)}</td>
                  <td className="num strong">{refunds > 0 ? `− ${vnd(refunds)}` : '—'}</td>
                  <td className="num strong">{vnd(grand - refunds)}</td>
                </tr>
              </tfoot>
            )}
          </table>
          <button type="button" className="btn btn-sm btn-ghost" style={{ marginTop: 8 }} onClick={() => setShowTable(false)}>Thu gọn bảng số liệu</button>
        </div>
      )}
    </>
  );
}

function Donut({ values }: { values: { label: string; value: number; color: string }[] }) {
  const total = values.reduce((a, v) => a + v.value, 0);
  const zero = total === 0;
  const cx = 60, cy = 60, r = 48;
  let start = 0;
  const slices = values.map((v) => {
    const sweep = zero ? 0 : (v.value / total) * 360;
    const end = start + sweep;
    const x1 = cx + r * Math.cos((start * Math.PI) / 180);
    const y1 = cy + r * Math.sin((start * Math.PI) / 180);
    const x2 = cx + r * Math.cos((end * Math.PI) / 180);
    const y2 = cy + r * Math.sin((end * Math.PI) / 180);
    const largeArc = sweep > 180 ? 1 : 0;
    const d = `M ${x1} ${y1} A ${r} ${r} 0 ${largeArc} 1 ${x2} ${y2} L ${cx} ${cy} Z`;
    start = end;
    return { d, color: v.color, label: v.label, value: v.value, pct: zero ? 0 : Math.round((v.value / total) * 100) };
  });

  return (
    <div style={{ display: 'flex', alignItems: 'center', gap: 16 }}>
      <svg viewBox="0 0 120 120" width="120" height="120" style={{ transform: 'rotate(-90deg)' }}>
        {slices.map((s, i) => (
          <path key={i} d={s.d} fill={s.color} stroke="#fff" strokeWidth="3" />
        ))}
        <circle cx={cx} cy={cy} r={36} fill="var(--surface)" />
      </svg>
      <div>
        <div className="strong" style={{ fontSize: 18, lineHeight: 1.1 }}>{zero ? '—' : `${total}`}</div>
        <div className="small muted">đăng ký</div>
      </div>
      <div className="stack" style={{ gap: '6px', fontSize: 12.5 }}>
        {slices.map((v, i) => (
          <div key={i} style={{ display: 'flex', gap: 8, alignItems: 'center', fontSize: 12.5 }}>
            <span style={{ width: 12, height: 12, borderRadius: 3, background: v.color }} aria-hidden="true" />
            <span className="muted">{v.label}</span>
            <span className="strong" style={{ marginLeft: 'auto' }}>{zero ? '—' : `${v.pct}%`}</span>
          </div>
        ))}
      </div>
    </div>
  );
}
