import { useState, type FormEvent } from 'react';
import { Link, Navigate, useLocation, useNavigate } from 'react-router-dom';
import { Eye, EyeOff, LogIn } from 'lucide-react';
import { authApi } from '../../api/endpoints';
import { errorMessage } from '../../api/client';
import { authStore, homeFor, useAuth } from '../../auth/authStore';
import { BrandMark, Spinner } from '../../components/ui';
import { AuthHero } from './AuthHero';

// Tài khoản mẫu trong seed.sql — chỉ hiện khi chạy dev để test nhanh.
const DEMO = [
  { label: 'Hội viên', email: 'hung.pham@gmail.com' },
  { label: 'Lễ tân', email: 'reception1@nexussport.vn' },
  { label: 'Quản lý', email: 'manager@nexussport.vn' },
  { label: 'HLV', email: 'coach.lan@nexussport.vn' },
];

export default function LoginPage() {
  const auth = useAuth();
  const navigate = useNavigate();
  const from = (useLocation().state as { from?: string } | null)?.from;
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [show, setShow] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');

  if (auth) return <Navigate to={homeFor(auth.user.roleCode)} replace />;

  async function submit(e?: FormEvent, override?: { email: string; password: string }) {
    e?.preventDefault();
    const cred = override ?? { email, password };
    if (!cred.email || !cred.password) { setError('Vui lòng nhập email và mật khẩu.'); return; }
    setBusy(true);
    setError('');
    try {
      const res = await authApi.login(cred.email.trim(), cred.password);
      authStore.set(res);
      const home = homeFor(res.user.roleCode);
      // Quay lại trang đang mở dở nếu cùng khu vực với vai trò.
      navigate(from && from.startsWith(home) ? from : home, { replace: true });
    } catch (err) {
      setError(errorMessage(err));
    } finally {
      setBusy(false);
    }
  }

  return (
    <div style={{ minHeight: '100%', display: 'flex', flexWrap: 'wrap' }}>
      <AuthHero />
      <main style={{ flex: '1 1 460px', minWidth: 0, padding: '48px 20px', display: 'flex', alignItems: 'center', justifyContent: 'center' }}>
        <form onSubmit={submit} className="stack" style={{ width: '100%', maxWidth: 400, ['--gap' as string]: '18px' }} noValidate>
          <div className="row" style={{ ['--gap' as string]: '10px' }}>
            <BrandMark dark size={36} />
            <span style={{ fontWeight: 800, fontSize: 18 }}>Nexus Sports</span>
          </div>
          <div>
            <h1 style={{ fontSize: 30, fontWeight: 800 }}>Đăng nhập</h1>
            <p className="page-sub">Dùng chung cho hội viên, lễ tân, HLV và quản lý.</p>
          </div>

          {error && <div className="alert alert-danger" role="alert">{error}</div>}

          <div className="field">
            <label className="label" htmlFor="email">Email</label>
            <input id="email" className="input" type="email" autoComplete="username" autoFocus
              value={email} onChange={(e) => setEmail(e.target.value)} placeholder="ban@email.com" />
          </div>
          <div className="field">
            <label className="label" htmlFor="password">Mật khẩu</label>
            <div style={{ position: 'relative' }}>
              <input id="password" className="input" type={show ? 'text' : 'password'} autoComplete="current-password"
                value={password} onChange={(e) => setPassword(e.target.value)} style={{ paddingRight: 48 }} />
              <button type="button" className="icon-btn" onClick={() => setShow((v) => !v)}
                aria-label={show ? 'Ẩn mật khẩu' : 'Hiện mật khẩu'}
                style={{ position: 'absolute', right: 3, top: 3, border: 0 }}>
                {show ? <EyeOff size={18} /> : <Eye size={18} />}
              </button>
            </div>
          </div>

          <button type="submit" className="btn btn-primary btn-lg btn-block" disabled={busy}>
            {busy ? <Spinner /> : <LogIn size={18} aria-hidden="true" />} Đăng nhập
          </button>

          <p className="muted" style={{ margin: 0, textAlign: 'center' }}>
            Chưa có tài khoản? <Link to="/register" className="strong">Đăng ký hội viên</Link>
          </p>

          {import.meta.env.DEV && (
            <div className="stack" style={{ ['--gap' as string]: '8px', paddingTop: 12, borderTop: '1px dashed var(--field)' }}>
              <span className="small muted">Đăng nhập nhanh bằng tài khoản mẫu (chỉ hiện khi dev, mật khẩu Password@123):</span>
              <div className="row" style={{ ['--gap' as string]: '8px' }}>
                {DEMO.map((d) => (
                  <button key={d.email} type="button" className="chip" disabled={busy}
                    onClick={() => { setEmail(d.email); setPassword('Password@123'); submit(undefined, { email: d.email, password: 'Password@123' }); }}>
                    {d.label}
                  </button>
                ))}
              </div>
            </div>
          )}
        </form>
      </main>
    </div>
  );
}
