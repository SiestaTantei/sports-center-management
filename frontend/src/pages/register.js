import { el, field, selectFromMap } from '../components/ui.js';
import { toastSuccess } from '../components/toast.js';
import { authApi } from '../api/auth.api.js';
import { setSession } from '../auth/session.js';
import { navigate } from '../router.js';

const GENDERS = { MALE: 'Nam', FEMALE: 'Nữ', OTHER: 'Khác' };

export default {
  async render(root) {
    const error = el('p', { style: { color: 'var(--danger)', minHeight: '18px', margin: '0 0 10px', fontSize: '13px' } });

    const form = el('form', {
      class: 'auth-card',
      onSubmit: async (e) => {
        e.preventDefault();
        error.textContent = '';
        const payload = {
          email: form.email.value.trim(),
          password: form.password.value,
          fullName: form.fullName.value.trim(),
          phone: form.phone.value.trim() || null,
          gender: form.gender.value || null,
          dateOfBirth: form.dateOfBirth.value || null,
        };
        if (!payload.email || !payload.password || !payload.fullName) {
          error.textContent = 'Vui lòng nhập email, mật khẩu và họ tên.';
          return;
        }

        const submit = form.querySelector('button[type="submit"]');
        submit.disabled = true;
        submit.textContent = 'Đang tạo tài khoản…';
        try {
          const data = await authApi.register(payload);
          setSession({
            accessToken: data.accessToken,
            refreshToken: data.refreshToken,
            expiresAt: data.accessTokenExpiresAt,
            user: data.user,
          });
          toastSuccess('Đăng ký thành công!');
          navigate('/dashboard');
        } catch (err) {
          error.textContent = err.message || 'Đăng ký thất bại.';
        } finally {
          submit.disabled = false;
          submit.textContent = 'Tạo tài khoản';
        }
      },
    },
      el('div', { class: 'brand', style: { marginBottom: '18px' } },
        el('div', { class: 'logo' }, 'S'),
        el('span', {}, 'Sports Center Management'),
      ),
      el('h1', { class: 'auth-title' }, 'Đăng ký hội viên'),
      el('p', { class: 'auth-sub' }, 'Tạo tài khoản để bắt đầu tập luyện.'),
      error,
      el('div', { class: 'form-grid' },
        field('Email', el('input', { name: 'email', type: 'email', placeholder: 'you@example.com', required: '' })),
        field('Số điện thoại', el('input', { name: 'phone', type: 'tel', placeholder: '09xx xxx xxx' })),
        field('Họ và tên', el('input', { name: 'fullName', type: 'text', placeholder: 'Nguyễn Văn A', required: '' }), { span2: true }),
        field('Mật khẩu', el('input', { name: 'password', type: 'password', placeholder: 'Tối thiểu 6 ký tự', required: '' })),
        field('Giới tính', selectFromMap(GENDERS, { name: 'gender', placeholder: 'Chọn' })),
        field('Ngày sinh', el('input', { name: 'dateOfBirth', type: 'date' }), { span2: true }),
      ),
      el('button', { class: 'btn btn-primary btn-block', type: 'submit', style: { marginTop: '6px' } }, 'Tạo tài khoản'),
      el('p', { class: 'auth-foot' }, 'Đã có tài khoản? ', el('a', { href: '#/login' }, 'Đăng nhập')),
    );

    root.appendChild(form);
  },
};
