import { useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { reportsApi } from '../../api/endpoints';
import type { ClassOccupancy, DailyRevenue } from '../../api/types';
import { addDays, dmy, dow, dowLong, hm, num, toDateOnly, vnd } from '../../lib/format';
import { Empty, ErrorBox, Skeleton, SkeletonRows } from '../../components/ui';

// Bảng màu phân loại đã kiểm tra mù màu (dataviz validator): xanh dương · cam · xanh ngọc.
const SERIES = [
  { key: 'cash', label: 'Tiền mặt', color: '#257DE0', methods: ['CASH'] },
  { key: 'pos', label: 'Thẻ POS', color: '#F47230', methods: ['CARD_POS'] },
  { key: 'transfer', label: 'Chuyển khoản / QR', color: '#00B894', methods: ['BANK_TRANSFER', 'ONLINE_GATEWAY'] },
] as const;

type Range = 7 | 30;

export default function Dashboard() {
  const [range, setRange] = useState<Range>(7);
  const today = new Date();
  const from = toDateOnly(addDays(today, -(range - 1)));
  const to = toDateOnly(today);

  const summary = useQuery({ queryKey: ['reports', 'summary'], queryFn: reportsApi.summary, refetchInterval: 60_000 });
  const revenue = useQuery({ queryKey: ['reports', 'revenue', from, to], queryFn: () => reportsApi.dailyRevenue(from, to) });
  const occ = useQuery({
    queryKey: ['reports', 'occupancy'],
    queryFn: () => reportsApi.occupancy(toDateOnly(addDays(today, -7)), toDateOnly(addDays(today, 7))),
  });
  const overview = useQuery({ queryKey: ['reports', 'overview'], queryFn: reportsApi.membershipOverview });

  const s = summary.data;
  const kpis = s ? [
    { label: 'Doanh thu hôm nay', value: vnd(s.revenueToday), hero: true },
    { label: `Doanh thu tháng ${today.getMonth() + 1}`, value: vnd(s.revenueThisMonth), note: `${s.paidTransactionsThisMonth} giao dịch đã thanh toán` },
    { label: 'Gói đang hoạt động', value: num(s.activeSubscriptions), note: `trên ${num(s.totalMembers)} hội viên` },
    { label: 'Sắp hết hạn (7 ngày)', value: num(s.expiringIn7Days), note: s.expiringIn7Days ? 'Nên nhắc gia hạn' : 'Không có', warn: s.expiringIn7Days > 0 },
    { label: 'Đơn chờ thanh toán', value: num(s.pendingPayments), note: s.pendingPayments ? 'Chờ đối chiếu' : 'Đã xử lý hết', warn: s.pendingPayments > 0, to: '/desk' },
    { label: 'Hội viên mới tháng này', value: num(s.newMembersThisMonth), note: `Tổng ${num(s.totalMembers)}` },
  ] : [];

  return (
    <main className="page">
      <div className="page-head">
        <div>
          <h1 className="page-title">Tổng quan</h1>
          <p className="page-sub">{dowLong(today)} {dmy(today)} · tự cập nhật mỗi phút</p>
        </div>
        <div className="segmented" role="group" aria-label="Khoảng thời gian doanh thu">
          {([7, 30] as Range[]).map((r) => (
            <button key={r} type="button" aria-pressed={range === r} onClick={() => setRange(r)}>{r} ngày</button>
          ))}
        </div>
      </div>

      {summary.isError ? <ErrorBox error={summary.error} onRetry={() => summary.refetch()} /> : (
        <div className="grid-auto" style={{ ['--min' as string]: '200px', gap: 16 }}>
          {summary.isLoading ? Array.from({ length: 6 }, (_, i) => <Skeleton key={i} h={104} />)
            : kpis.map((k) => {
              const body = (
                <>
                  <span className="small strong muted">{k.label}</span>
                  <span className="kpi-value">{k.value}</span>
                  {k.note && <span className="small" style={{ color: k.warn ? 'var(--warn)' : k.hero ? 'var(--forest-muted)' : 'var(--muted)', fontWeight: k.warn ? 700 : 400 }}>{k.note}</span>}
                </>
              );
              return k.to
                ? <Link key={k.label} to={k.to} className={`card stack kpi${k.hero ? ' kpi-hero' : ''}`} style={{ padding: 16, ['--gap' as string]: '4px', textDecoration: 'none', color: 'inherit' }}>{body}</Link>
                : <div key={k.label} className={`card stack kpi${k.hero ? ' kpi-hero' : ''}`} style={{ padding: 16, ['--gap' as string]: '4px' }}>{body}</div>;
            })}
        </div>
      )}

      <section className="card stack" aria-labelledby="dt">
        <RevenueChart rows={revenue.data} loading={revenue.isLoading} error={revenue.error} from={from} days={range} onRetry={() => revenue.refetch()} />
      </section>

      <div className="split">
        <section className="main card stack" aria-labelledby="lap-day" style={{ ['--gap' as string]: '16px' }}>
          <h2 id="lap-day" className="card-title">Lấp đầy theo đăng ký &amp; tham dự thực tế (±7 ngày)</h2>
          {occ.isLoading ? <SkeletonRows rows={4} />
            : occ.isError ? <ErrorBox error={occ.error} onRetry={() => occ.refetch()} />
            : !occ.data?.length ? <Empty title="Chưa có buổi học trong khoảng này" />
            : <OccupancyGroups rows={occ.data} />}
        </section>

        <section className="side card card-tight" aria-labelledby="goi-tq">
          <h2 id="goi-tq" className="card-title" style={{ padding: '16px 16px 4px' }}>Gói theo trạng thái</h2>
          {overview.isLoading ? <div style={{ padding: 16 }}><SkeletonRows rows={4} /></div>
            : overview.isError ? <div style={{ padding: 16 }}><ErrorBox error={overview.error} /></div>
            : (
              <div className="table-wrap">
                <table className="table">
                  <thead><tr><th>Gói</th><th className="num">Hoạt động</th><th className="num">Chờ TT</th><th className="num">Hết hạn</th></tr></thead>
                  <tbody>
                    {overview.data?.map((o) => (
                      <tr key={o.planCode}>
                        <th scope="row" style={{ textAlign: 'left', fontWeight: 700, padding: 16 }}>{o.planName}<div className="small muted">{o.planCode}</div></th>
                        <td className="num strong">{o.activeSubscriptions}</td>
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
function OccupancyGroups({ rows }: { rows: ClassOccupancy[] }) {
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
      <OccupancyGroup title="Đã diễn ra" note={pastNote} rows={past} past emptyText="Chưa có buổi nào diễn ra trong 7 ngày qua." />
      <OccupancyGroup title="Sắp tới" rows={upcoming} past={false} emptyText="Không có buổi nào trong 7 ngày tới." />
    </>
  );
}

function OccupancyGroup({ title, note, rows, past, emptyText }: {
  title: string; note?: string; rows: ClassOccupancy[]; past: boolean; emptyText: string;
}) {
  const [showAll, setShowAll] = useState(false);
  const visible = showAll ? rows : rows.slice(0, GROUP_LIMIT);
  return (
    <div className="stack" style={{ ['--gap' as string]: '12px' }}>
      <div className="row-between small" style={{ borderBottom: '1px solid var(--line)', paddingBottom: 6 }}>
        <span className="strong">{title} <span className="muted">({rows.length} buổi)</span></span>
        {note && <span className="muted">{note}</span>}
      </div>
      {!rows.length ? <span className="small muted">{emptyText}</span>
        : visible.map((o) => <OccupancyRow key={o.sessionId} o={o} past={past} />)}
      {rows.length > GROUP_LIMIT && (
        <button type="button" className="btn btn-sm btn-ghost" style={{ alignSelf: 'flex-start' }} aria-expanded={showAll} onClick={() => setShowAll((v) => !v)}>
          {showAll ? 'Thu gọn' : `Xem tất cả ${rows.length} buổi`}
        </button>
      )}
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

function RevenueChart({ rows, loading, error, from, days, onRetry }: {
  rows?: DailyRevenue[]; loading: boolean; error: unknown; from: string; days: number; onRetry: () => void;
}) {
  const [hover, setHover] = useState<number>(-1);
  const [showTable, setShowTable] = useState(false);

  const data = useMemo(() => {
    const start = new Date(`${from}T00:00:00`);
    return Array.from({ length: days }, (_, i) => {
      const d = addDays(start, i);
      const key = toDateOnly(d);
      const values = SERIES.map((s) => (rows ?? [])
        .filter((r) => r.reportDate === key && (s.methods as readonly string[]).includes(r.paymentMethod))
        .reduce((a, r) => a + r.grossRevenue, 0));
      return { d, key, values, total: values.reduce((a, b) => a + b, 0) };
    });
  }, [rows, from, days]);

  const max = niceMax(Math.max(0, ...data.map((d) => d.total)));
  const ticks = [1, 0.75, 0.5, 0.25, 0].map((t) => t * max);
  const grand = data.reduce((a, d) => a + d.total, 0);
  const h = data[hover];

  return (
    <>
      <div className="row-between" style={{ alignItems: 'flex-start' }}>
        <div>
          <h2 id="dt" className="card-title">Doanh thu theo ngày và phương thức</h2>
          <p className="small muted" style={{ margin: '4px 0 0', minHeight: 20 }} aria-live="polite">
            {h ? `${dowLong(h.d)} ${dmy(h.d)}: ${vnd(h.total)} — ${SERIES.map((s, i) => `${s.label} ${vnd(h.values[i])}`).join(', ')}`
              : `Tổng ${days} ngày: ${vnd(grand)}. Rê chuột lên cột để xem chi tiết.`}
          </p>
        </div>
        <ul aria-label="Chú thích" className="row" style={{ listStyle: 'none', margin: 0, padding: 0, ['--gap' as string]: '16px' }}>
          {SERIES.map((s) => (
            <li key={s.key} className="row small" style={{ ['--gap' as string]: '8px' }}>
              <span style={{ width: 12, height: 12, borderRadius: 3, background: s.color }} aria-hidden="true" />{s.label}
            </li>
          ))}
        </ul>
      </div>

      {loading ? <Skeleton h={260} /> : error ? <ErrorBox error={error} onRetry={onRetry} /> : (
        <div role="img" aria-label={`Biểu đồ cột chồng doanh thu ${days} ngày, tổng ${vnd(grand)}. Mở bảng số liệu để xem chi tiết.`} style={{ display: 'flex', gap: 12 }}>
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
                      aria-label={`${dmy(d.d)}: ${vnd(d.total)}`}
                      style={{ height: '100%', display: 'flex', flexDirection: 'column-reverse', gap: 2, borderRadius: 6, background: hover === i ? 'var(--primary-soft)' : undefined, outline: 'none' }}>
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

      <button type="button" className="btn btn-sm btn-ghost" style={{ alignSelf: 'flex-start' }} aria-expanded={showTable} onClick={() => setShowTable((v) => !v)}>
        {showTable ? 'Ẩn bảng số liệu' : 'Xem bảng số liệu'}
      </button>
      {showTable && (
        <div className="table-wrap">
          <table className="table">
            <thead><tr><th>Ngày</th>{SERIES.map((s) => <th key={s.key} className="num">{s.label}</th>)}<th className="num">Tổng</th></tr></thead>
            <tbody>
              {data.filter((d) => d.total > 0).map((d) => (
                <tr key={d.key}><td>{dmy(d.d)}</td>{d.values.map((v, j) => <td key={j} className="num">{vnd(v)}</td>)}<td className="num strong">{vnd(d.total)}</td></tr>
              ))}
              {!data.some((d) => d.total > 0) && <tr><td colSpan={5} className="muted">Không có doanh thu trong khoảng này.</td></tr>}
            </tbody>
          </table>
        </div>
      )}
    </>
  );
}
