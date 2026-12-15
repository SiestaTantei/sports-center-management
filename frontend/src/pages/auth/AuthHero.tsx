import { BrandMark } from '../../components/ui';

export function AuthHero() {
  return (
    <section className="no-print" style={{
      flex: '1 1 480px', minWidth: 0, background: 'var(--forest)', color: '#f4f5f1', padding: '48px 56px',
      display: 'flex', flexDirection: 'column', justifyContent: 'space-between', gap: 48,
    }}>
      <div className="row" style={{ ['--gap' as string]: '12px' }}>
        <BrandMark size={40} />
        <span style={{ fontWeight: 700, fontSize: 20 }}>Nexus Sports</span>
      </div>
      <div className="stack" style={{ maxWidth: 520, ['--gap' as string]: '16px' }}>
        <h2 style={{ fontSize: 'clamp(32px, 4vw, 50px)', lineHeight: 1.08, fontWeight: 700, letterSpacing: '-0.02em' }}>
          Tập đúng lớp.<br />Trả đúng gói.<br /><span style={{ color: 'var(--lime)' }}>Không cần giấy tờ.</span>
        </h2>
        <p style={{ margin: 0, fontSize: 18, color: 'var(--forest-muted)' }}>
          Xem lịch Yoga, HIIT, Boxing, Pilates; gia hạn gói bằng QR và nhận hoá đơn ngay trên điện thoại.
        </p>
      </div>
      <div className="row">
        {['4 bộ môn', '4 phòng tập', 'Thanh toán QR'].map((t) => (
          <span key={t} style={{ padding: '8px 16px', borderRadius: 999, border: '1px solid var(--forest-line)', fontSize: 14, color: 'var(--forest-text)' }}>{t}</span>
        ))}
      </div>
    </section>
  );
}
