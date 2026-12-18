import { Link } from 'react-router-dom';
import { ArrowLeft, CheckCircle2 } from 'lucide-react';
import { BrandMark } from '../../components/ui';

const STATS = [
  { b: '4', s: 'Bộ môn' },
  { b: '20+', s: 'Phòng tập' },
  { b: 'QR', s: 'Điểm danh' },
  { b: 'AI', s: 'Giáo án riêng' },
];

export function AuthHero() {
  return (
    <section className="no-print" style={{
      flex: '1 1 480px', minWidth: 0, background: 'transparent', color: '#f4f5f1', padding: '48px 56px',
      display: 'flex', flexDirection: 'column', justifyContent: 'space-between', gap: 40, position: 'relative', overflow: 'hidden',
    }}>
      <div style={{ position: 'absolute', inset: 0, background: 'radial-gradient(600px 320px at 100% -10%, rgba(249,115,22,.22), transparent 60%), radial-gradient(520px 320px at -10% 110%, rgba(37,99,235,.32), transparent 60%)', pointerEvents: 'none' }} />
      <div className="row" style={{ ['--gap' as string]: '12px', position: 'relative' }}>
        <BrandMark size={40} />
        <span style={{ fontWeight: 700, fontSize: 20 }}>Nexus Sports</span>
        <Link to="/" style={{ marginLeft: 'auto', display: 'inline-flex', alignItems: 'center', gap: 6, color: 'var(--forest-text)', fontSize: 13, fontWeight: 600, textDecoration: 'none' }}>
          <ArrowLeft size={15} aria-hidden="true" /> Trang chủ
        </Link>
      </div>

      <div className="stack" style={{ maxWidth: 520, ['--gap' as string]: '16px', position: 'relative' }}>
        <h2 style={{ fontSize: 'clamp(32px, 4vw, 50px)', lineHeight: 1.08, fontWeight: 800, letterSpacing: '-0.02em' }}>
          Tập đúng lớp.<br />Trả đúng gói.<br /><span style={{ color: 'var(--lime)' }}>Không cần giấy tờ.</span>
        </h2>
        <p style={{ margin: 0, fontSize: 18, color: 'var(--forest-muted)' }}>
          Xem lịch Yoga, HIIT, Boxing, Pilates; gia hạn gói bằng QR và nhận hoá đơn ngay trên điện thoại.
        </p>
        <ul style={{ listStyle: 'none', padding: 0, margin: '4px 0 0', display: 'flex', flexDirection: 'column', gap: 10 }}>
          {['Đặt lịch thời gian thực, điểm danh QR', 'HLV AI tạo giáo án riêng theo mục tiêu', 'Thanh toán & hoá đơn điện tử'].map((t) => (
            <li key={t} style={{ display: 'flex', gap: 10, alignItems: 'center', fontSize: 15, color: 'var(--forest-text)' }}>
              <CheckCircle2 size={18} color="var(--accent-hover)" aria-hidden="true" /> {t}
            </li>
          ))}
        </ul>
      </div>

      <div className="row" style={{ position: 'relative', ['--gap' as string]: '12px' }}>
        {STATS.map((x) => (
          <span key={x.s} style={{ padding: '10px 16px', borderRadius: 12, border: '1px solid var(--forest-line)', fontSize: 13, color: 'var(--forest-text)' }}>
            <b style={{ fontSize: 16 }}>{x.b}</b> · {x.s}
          </span>
        ))}
      </div>
    </section>
  );
}
