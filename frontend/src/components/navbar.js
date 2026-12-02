import { el, initials } from './ui.js';
import { ROLE_LABELS } from '../config.js';
import { getCurrentUser, getRole, getRefreshToken, clearSession } from '../auth/session.js';
import { authApi } from '../api/auth.api.js';
import { navigate } from '../router.js';

const ICONS = {
  dashboard: '<rect x="3" y="3" width="7" height="7" rx="1.5"/><rect x="14" y="3" width="7" height="7" rx="1.5"/><rect x="14" y="14" width="7" height="7" rx="1.5"/><rect x="3" y="14" width="7" height="7" rx="1.5"/>',
  users: '<path d="M17 21v-2a4 4 0 0 0-4-4H5a4 4 0 0 0-4 4v2"/><circle cx="9" cy="7" r="4"/><path d="M23 21v-2a4 4 0 0 0-3-3.87"/><path d="M16 3.13a4 4 0 0 1 0 7.75"/>',
  subscription: '<path d="M2 9a3 3 0 0 1 0 6v2a2 2 0 0 0 2 2h16a2 2 0 0 0 2-2v-2a3 3 0 0 1 0-6V7a2 2 0 0 0-2-2H4a2 2 0 0 0-2 2z"/><path d="M13 5v2"/><path d="M13 17v2"/><path d="M13 11v2"/>',
  plans: '<rect x="2" y="5" width="20" height="14" rx="2"/><line x1="2" y1="10" x2="22" y2="10"/>',
  profile: '<circle cx="12" cy="8" r="4"/><path d="M4 21v-1a6 6 0 0 1 6-6h4a6 6 0 0 1 6 6v1"/>',
  audit: '<rect x="8" y="2" width="8" height="4" rx="1"/><path d="M16 4h2a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2h2"/><line x1="8" y1="11" x2="16" y2="11"/><line x1="8" y1="16" x2="13" y2="16"/>',
};

function navIcon(name) {
  const path = ICONS[name] || '';
  return el('span', {
    class: 'nav-ico',
    html: `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round">${path}</svg>`,
  });
}

function navLinks(role) {
  const links = [{ path: '/dashboard', label: 'Tổng quan', icon: 'dashboard' }];
  if (role === 'CENTER_MANAGER' || role === 'RECEPTIONIST') {
    links.push({ path: '/users', label: 'Người dùng', icon: 'users' });
    links.push({ path: '/subscriptions', label: 'Đăng ký gói', icon: 'subscription' });
  }
  if (role === 'MEMBER') {
    links.push({ path: '/my-subscription', label: 'Gói của tôi', icon: 'subscription' });
  }
  links.push({ path: '/plans', label: 'Gói tập', icon: 'plans' });
  if (role === 'CENTER_MANAGER') {
    links.push({ path: '/audit-logs', label: 'Nhật ký', icon: 'audit' });
  }
  links.push({ path: '/profile', label: 'Hồ sơ', icon: 'profile' });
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
        title: link.label,
      }, navIcon(link.icon), el('span', { class: 'nav-label' }, link.label)),
    );
  }

  const logoutBtn = el('button', {
    class: 'btn btn-ghost btn-sm',
    type: 'button',
    title: 'Đăng xuất',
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
    el('div', { class: 'navbar-inner' },
      el('a', { class: 'brand', href: '#/dashboard' },
        el('div', { class: 'logo' }, 'S'),
        el('div', { class: 'brand-text' },
          el('span', { class: 'brand-name' }, 'SCMS'),
          el('span', { class: 'brand-tag' }, 'Sports Center'),
        ),
      ),
      linksWrap,
      el('div', { class: 'nav-user' },
        el('div', { class: 'user-chip' },
          avatar,
          el('div', { class: 'user-meta' },
            el('div', { class: 'name' }, user?.fullName || 'Người dùng'),
            el('div', { class: 'role' }, ROLE_LABELS[role] || role || ''),
          ),
        ),
        logoutBtn,
      ),
    ),
  );
}
