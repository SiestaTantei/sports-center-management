import { el, initials } from './ui.js';
import { ROLE_LABELS } from '../config.js';
import { getCurrentUser, getRole, getRefreshToken, clearSession } from '../auth/session.js';
import { authApi } from '../api/auth.api.js';
import { navigate } from '../router.js';

function navLinks(role) {
  const links = [{ path: '/dashboard', label: 'Tổng quan' }];
  if (role === 'CENTER_MANAGER' || role === 'RECEPTIONIST') {
    links.push({ path: '/users', label: 'Người dùng' });
    links.push({ path: '/subscriptions', label: 'Đăng ký gói' });
  }
  if (role === 'MEMBER') {
    links.push({ path: '/my-subscription', label: 'Gói của tôi' });
  }
  links.push({ path: '/plans', label: 'Gói tập' });
  links.push({ path: '/profile', label: 'Hồ sơ' });
  return links;
}

export function navbar(currentPath) {
  const user = getCurrentUser();
  const role = getRole();

  const linksWrap = el('nav', { class: 'nav-links' });
  for (const link of navLinks(role)) {
    linksWrap.appendChild(
      el('a', {
        class: `nav-link${currentPath === link.path ? ' active' : ''}`,
        href: `#${link.path}`,
      }, link.label),
    );
  }

  const logoutBtn = el('button', {
    class: 'btn btn-ghost btn-sm',
    type: 'button',
    onClick: async () => {
      const rt = getRefreshToken();
      try { if (rt) await authApi.logout(rt); } catch { /* ignore */ }
      clearSession();
      navigate('/login');
    },
  }, 'Đăng xuất');

  const avatar = user?.avatarUrl
    ? el('img', { class: 'avatar', src: user.avatarUrl, alt: user.fullName })
    : el('div', { class: 'avatar' }, initials(user?.fullName));

  return el('header', { class: 'navbar' },
    el('div', { class: 'brand' },
      el('div', { class: 'logo' }, 'S'),
      el('span', {}, 'SCMS'),
    ),
    linksWrap,
    el('div', { class: 'nav-user' },
      el('div', { class: 'user-chip' },
        avatar,
        el('div', {},
          el('div', { class: 'name' }, user?.fullName || 'Người dùng'),
          el('div', { class: 'role' }, ROLE_LABELS[role] || role || ''),
        ),
      ),
      logoutBtn,
    ),
  );
}
