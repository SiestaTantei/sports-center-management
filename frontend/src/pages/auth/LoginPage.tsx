import { useEffect, useRef, useState, type FormEvent } from 'react';
import { Link, Navigate, useLocation, useNavigate } from 'react-router-dom';
import { Eye, EyeOff, LogIn } from 'lucide-react';
import { authApi } from '../../api/endpoints';
import { errorMessage } from '../../api/client';
import { authStore, homeFor, useAuth } from '../../auth/authStore';
import { BrandMark, Spinner } from '../../components/ui';
import { GymBackdrop } from '../../components/GymBackdrop';
import { AuthHero } from './AuthHero';
import '../../styles/auth.css';

// Tài khoản mẫu trong seed.sql — chỉ hiện khi chạy dev để test nhanh.
const DEMO = [
  { label: 'Quản lý', email: 'manager@nexussport.vn' },
  { label: 'Lễ tân', email: 'reception1@nexussport.vn' },
  { label: 'HLV', email: 'coach.lan@nexussport.vn' },
  { label: 'Hội viên', email: 'hung.pham@gmail.com' },
];

// Client ID dự án Google Cloud — có thể override bằng VITE_GOOGLE_CLIENT_ID khi deploy domain khác.
const GOOGLE_CLIENT_ID = (import.meta.env.VITE_GOOGLE_CLIENT_ID as string | undefined)
  ?? '1018340560483-24evha48hj15khu038ui9eps4lh3tddg.apps.googleusercontent.com';

// Kiểu tối thiểu cho Google Identity Services (nạp từ accounts.google.com/gsi/client).
interface GoogleCredentialResponse { credential: string }
interface GoogleAccountsId {
  initialize: (config: { client_id: string; callback: (r: GoogleCredentialResponse) => void; auto_select?: boolean }) => void;
  renderButton: (parent: HTMLElement, options: Record<string, unknown>) => void;
}
const googleId = (): GoogleAccountsId | undefined =>
  (window as unknown as { google?: { accounts?: { id?: GoogleAccountsId } } }).google?.accounts?.id;

export default function LoginPage() {
  const auth = useAuth();
  const navigate = useNavigate();
  const from = (useLocation().state as { from?: string } | null)?.from;
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [show, setShow] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const googleBtnRef = useRef<HTMLDivElement>(null);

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

  // Google Identity Services: khởi tạo và vẽ nút đăng nhập sau khi SDK sẵn sàng.
  useEffect(() => {
    const id = googleId();
    if (!id) return; // SDK chưa nạp ⇒ bỏ qua (nút sẽ không hiển thị cho lần này)

    id.initialize({
      client_id: GOOGLE_CLIENT_ID,
      callback: async (resp: GoogleCredentialResponse) => {
        setBusy(true);
        setError('');
        try {
          const res = await authApi.googleLogin(resp.credential);
          authStore.set(res);
          const home = homeFor(res.user.roleCode);
          navigate(from && from.startsWith(home) ? from : home, { replace: true });
        } catch (err) {
          setError(errorMessage(err));
        } finally {
          setBusy(false);
        }
      },
      auto_select: false,
    });

    if (googleBtnRef.current) {
      id.renderButton(googleBtnRef.current, {
        theme: 'outline',
        size: 'large',
        text: 'signin_with',
        shape: 'rectangular',
      } as Record<string, unknown>);
    }
  }, [navigate, from]);

  return (
    <div className="auth-shell">
      <GymBackdrop className="auth-bg" />
      <div className="auth-scrim" aria-hidden="true" />
      <div className="auth-content">
        <AuthHero />
        <main className="auth-form-wrap">
          <div className="auth-panel">
            <form onSubmit={submit} className="stack" style={{ width: '100%', maxWidth: 400, ['--gap' as string]: '16px' }} noValidate>
          <Link to="/" className="row" style={{ ['--gap' as string]: '12px', textDecoration: 'none', color: 'inherit' }}>
            <BrandMark size={36} />
            <span style={{ fontWeight: 700, fontSize: 18 }}>Nexus Sports</span>
          </Link>
          <div>
            <h1 style={{ fontSize: 28, fontWeight: 700 }}>Đăng nhập</h1>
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

          <div className="field" style={{ ['--gap' as string]: '8px', paddingTop: 12, borderTop: '1px dashed var(--field)' }}>
            <span className="small muted">hoặc</span>
            <div ref={googleBtnRef} style={{ display: 'flex', justifyContent: 'center' }} />
          </div>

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
          </div>
        </main>
      </div>
    </div>
  );
}
