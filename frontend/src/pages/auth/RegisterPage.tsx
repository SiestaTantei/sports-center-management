import { useState, type FormEvent } from 'react';
import { Link, Navigate, useNavigate } from 'react-router-dom';
import { authApi } from '../../api/endpoints';
import { errorMessage } from '../../api/client';
import { authStore, homeFor, useAuth } from '../../auth/authStore';
import { Spinner, useToast } from '../../components/ui';
import { GymBackdrop } from '../../components/GymBackdrop';
import { AuthHero } from './AuthHero';
import '../../styles/auth.css';

export default function RegisterPage() {
  const auth = useAuth();
  const navigate = useNavigate();
  const toast = useToast();
  const [form, setForm] = useState({ fullName: '', phone: '', email: '', password: '' });
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');

  if (auth) return <Navigate to={homeFor(auth.user.roleCode)} replace />;

  const set = (k: keyof typeof form) => (e: React.ChangeEvent<HTMLInputElement>) => setForm((f) => ({ ...f, [k]: e.target.value }));

  async function submit(e: FormEvent) {
    e.preventDefault();
    if (form.fullName.trim().length < 2) return setError('Vui lòng nhập họ tên.');
    if (form.password.length < 6) return setError('Mật khẩu cần ít nhất 6 ký tự.');
    setBusy(true);
    setError('');
    try {
      const res = await authApi.register({
        fullName: form.fullName.trim(), email: form.email.trim(), password: form.password,
        phone: form.phone.trim() || undefined,
      });
      authStore.set(res);
      toast('Tạo tài khoản thành công. Chọn gói để bắt đầu tập!');
      navigate('/app/plans', { replace: true });
    } catch (err) {
      setError(errorMessage(err));
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="auth-shell">
      <GymBackdrop className="auth-bg" />
      <div className="auth-scrim" aria-hidden="true" />
      <div className="auth-content">
      <AuthHero />
      <main className="auth-form-wrap">
        <div className="auth-panel">
        <form onSubmit={submit} className="stack" style={{ width: '100%', maxWidth: 420, ['--gap' as string]: '16px' }} noValidate>
          <div>
            <h1 style={{ fontSize: 28, fontWeight: 700 }}>Đăng ký hội viên</h1>
            <p className="page-sub">Mất chưa tới 1 phút. Sau đó chọn gói và thanh toán bằng QR.</p>
          </div>
          {error && <div className="alert alert-danger" role="alert">{error}</div>}
          <div className="field">
            <label className="label" htmlFor="fullName">Họ và tên</label>
            <input id="fullName" className="input" autoComplete="name" autoFocus value={form.fullName} onChange={set('fullName')} />
          </div>
          <div className="field">
            <label className="label" htmlFor="phone">Số điện thoại <span className="muted small">(không bắt buộc)</span></label>
            <input id="phone" className="input" type="tel" inputMode="tel" autoComplete="tel" value={form.phone} onChange={set('phone')} />
          </div>
          <div className="field">
            <label className="label" htmlFor="email">Email</label>
            <input id="email" className="input" type="email" autoComplete="email" value={form.email} onChange={set('email')} />
          </div>
          <div className="field">
            <label className="label" htmlFor="password">Mật khẩu</label>
            <input id="password" className="input" type="password" autoComplete="new-password" value={form.password} onChange={set('password')} aria-describedby="pw-hint" />
            <span id="pw-hint" className="hint">Ít nhất 6 ký tự.</span>
          </div>
          <button type="submit" className="btn btn-primary btn-lg btn-block" disabled={busy}>
            {busy && <Spinner />} Tạo tài khoản
          </button>
          <p className="muted" style={{ margin: 0, textAlign: 'center' }}>Đã có tài khoản? <Link to="/login" className="strong">Đăng nhập</Link></p>
        </form>
        </div>
      </main>
      </div>
    </div>
  );
}
