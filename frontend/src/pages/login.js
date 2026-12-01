import { el, field } from '../components/ui.js';
import { toastError, toastSuccess } from '../components/toast.js';
import { authApi } from '../api/auth.api.js';
import { setSession } from '../auth/session.js';
import { navigate } from '../router.js';
import { GOOGLE_CLIENT_ID } from '../config.js';

function applySession(data) {
  setSession({
    accessToken: data.accessToken,
    refreshToken: data.refreshToken,
    expiresAt: data.accessTokenExpiresAt,
    user: data.user,
  });
}

async function loginWithGoogle(credential) {
  try {
    const data = await authApi.google({
      idToken: credential,
      deviceInfo: navigator.userAgent,
    });
    applySession(data);
    toastSuccess('Đăng nhập Google thành công');
    navigate('/dashboard');
  } catch (err) {
    toastError(err.message || 'Đăng nhập Google thất bại');
  }
}

// Google Identity Services có thể chưa load xong → chờ rồi render nút.
function renderGoogleButton(container) {
  let tries = 0;
  const timer = setInterval(() => {
    if (window.google?.accounts?.id) {
      clearInterval(timer);
      window.google.accounts.id.initialize({
        client_id: GOOGLE_CLIENT_ID,
        callback: (res) => loginWithGoogle(res.credential),
      });
      window.google.accounts.id.renderButton(container, {
        theme: 'outline',
        size: 'large',
        text: 'sign_in_with',
        shape: 'rectangular',
        width: 340,
      });
    } else if (++tries > 60) {
      clearInterval(timer);
    }
  }, 200);
  return () => clearInterval(timer);
}

export default {
  async render(root) {
    const error = el('p', { class: 'muted', style: { color: 'var(--danger)', minHeight: '18px', margin: '0 0 10px', fontSize: '13px' } });

    const form = el('form', {
      class: 'auth-card',
      onSubmit: async (e) => {
        e.preventDefault();
        error.textContent = '';
        const email = form.email.value.trim();
        const password = form.password.value;
        if (!email || !password) { error.textContent = 'Vui lòng nhập email và mật khẩu.'; return; }

        const submit = form.querySelector('button[type="submit"]');
        submit.disabled = true;
        submit.textContent = 'Đang đăng nhập…';
        try {
          const data = await authApi.login({ email, password, deviceInfo: navigator.userAgent });
          applySession(data);
          toastSuccess(`Xin chào, ${data.user?.fullName || ''}`);
          navigate('/dashboard');
        } catch (err) {
          error.textContent = err.message || 'Đăng nhập thất bại.';
        } finally {
          submit.disabled = false;
          submit.textContent = 'Đăng nhập';
        }
      },
    },
      el('div', { class: 'brand', style: { marginBottom: '18px' } },
        el('div', { class: 'logo' }, 'S'),
        el('span', {}, 'Sports Center Management'),
      ),
      el('h1', { class: 'auth-title' }, 'Đăng nhập'),
      el('p', { class: 'auth-sub' }, 'Quản lý trung tâm thể thao của bạn.'),
      error,
      field('Email', el('input', {
        name: 'email', type: 'email', placeholder: 'you@example.com',
        autocomplete: 'email', required: '',
      })),
      field('Mật khẩu', el('input', {
        name: 'password', type: 'password', placeholder: '••••••••',
        autocomplete: 'current-password', required: '',
      })),
      el('button', { class: 'btn btn-primary btn-block', type: 'submit' }, 'Đăng nhập'),
      el('div', { class: 'divider' }, el('span', {}, 'hoặc')),
      el('div', { class: 'gsi-wrap' }, el('div', { class: 'gsi-btn' })),
      el('p', { class: 'auth-foot' }, 'Chưa có tài khoản? ', el('a', { href: '#/register' }, 'Đăng ký ngay')),
      el('p', { class: 'auth-foot', style: { marginTop: '10px', fontSize: '11.5px', color: 'var(--text-faint)' } },
        'Tài khoản demo: manager@nexussport.vn • Password@123'),
    );

    root.appendChild(form);

    const stop = renderGoogleButton(form.querySelector('.gsi-btn'));
    return stop;
  },
};
