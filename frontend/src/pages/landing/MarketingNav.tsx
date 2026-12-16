import { Link } from 'react-router-dom';
import { ArrowRight, LayoutDashboard, LogIn } from 'lucide-react';
import { BrandMark } from '../../components/ui';
import { homeFor, useAuth } from '../../auth/authStore';

const LINKS = [
  { href: '#zones', label: 'Không gian' },
  { href: '#schedule', label: 'Lịch lớp' },
  { href: '#coaches', label: 'HLV' },
  { href: '#membership', label: 'Gói tập' },
  { href: '#faq', label: 'FAQ' },
];

export function MarketingNav() {
  const auth = useAuth();
  return (
    <header className="lp-nav">
      <div className="lp-nav-inner">
        <Link to="/" className="lp-brand" aria-label="Nexus Sports — trang chủ">
          <BrandMark size={34} /> Nexus Sports
        </Link>
        <nav className="lp-links" aria-label="Điều hướng">
          {LINKS.map((l) => (
            <a key={l.href} href={l.href} className="lp-link">{l.label}</a>
          ))}
        </nav>
        <div className="lp-nav-actions">
          {auth ? (
            <Link to={homeFor(auth.user.roleCode)} className="btn btn-primary">
              <LayoutDashboard size={17} aria-hidden="true" /> Vào ứng dụng
            </Link>
          ) : (
            <>
              <Link to="/login" className="btn btn-secondary lp-desktop">
                <LogIn size={17} aria-hidden="true" /> Đăng nhập
              </Link>
              <Link to="/register" className="btn btn-primary">
                Tập thử 3 ngày <ArrowRight size={17} aria-hidden="true" />
              </Link>
            </>
          )}
        </div>
      </div>
    </header>
  );
}
