import type { ReactNode } from 'react';

/** Hero banner navy dùng chung cho trang chủ các role (đồng bộ với Manager Dashboard). */
export function RoleHero({ eyebrow, title, subtitle, badges, actions }: {
  eyebrow?: ReactNode;
  title: ReactNode;
  subtitle?: ReactNode;
  badges?: ReactNode[];
  actions?: ReactNode;
}) {
  return (
    <section className="hero">
      <div className="row-between" style={{ alignItems: 'flex-start', gap: 16, flexWrap: 'wrap' }}>
        <div style={{ minWidth: 0 }}>
          {eyebrow && <p style={{ margin: 0, color: 'rgba(230,238,255,.8)', fontSize: 13, fontWeight: 600 }}>{eyebrow}</p>}
          <h1 style={{ margin: '6px 0 0', fontSize: 26, fontWeight: 800, letterSpacing: '-0.03em' }}>{title}</h1>
          {subtitle && <p style={{ margin: '8px 0 0', color: 'rgba(230,238,255,.82)', fontSize: 14, maxWidth: 580 }}>{subtitle}</p>}
        </div>
        {actions && <div className="row" style={{ ['--gap' as string]: '10px', flexWrap: 'wrap' }}>{actions}</div>}
      </div>
      {badges && badges.length > 0 && (
        <div className="hero-meta">
          {badges.map((b, i) => <span key={i} className="badge badge-neutral">{b}</span>)}
        </div>
      )}
    </section>
  );
}
