import { el, formatDate, formatDateTime, badge, statusTone, spinner, initials } from '../components/ui.js';
import { getCurrentUser, getRole } from '../auth/session.js';
import { ROLE_LABELS, SUBSCRIPTION_STATUS_LABELS, ACTION_LABELS, ENTITY_TYPE_LABELS } from '../config.js';
import { usersApi } from '../api/users.api.js';
import { membershipsApi } from '../api/memberships.api.js';
import { auditLogsApi } from '../api/auditlogs.api.js';

const ICONS = {
  users: '<path d="M17 21v-2a4 4 0 0 0-4-4H5a4 4 0 0 0-4 4v2"/><circle cx="9" cy="7" r="4"/><path d="M23 21v-2a4 4 0 0 0-3-3.87"/><path d="M16 3.13a4 4 0 0 1 0 7.75"/>',
  member: '<circle cx="12" cy="8" r="4"/><path d="M4 21v-1a6 6 0 0 1 6-6h4a6 6 0 0 1 6 6v1"/>',
  plans: '<rect x="2" y="5" width="20" height="14" rx="2"/><line x1="2" y1="10" x2="22" y2="10"/>',
  subscription: '<path d="M2 9a3 3 0 0 1 0 6v2a2 2 0 0 0 2 2h16a2 2 0 0 0 2-2v-2a3 3 0 0 1 0-6V7a2 2 0 0 0-2-2H4a2 2 0 0 0-2 2z"/>',
  audit: '<rect x="8" y="2" width="8" height="4" rx="1"/><path d="M16 4h2a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2h2"/><line x1="8" y1="11" x2="16" y2="11"/><line x1="8" y1="16" x2="13" y2="16"/>',
  profile: '<circle cx="12" cy="8" r="4"/><path d="M4 21v-1a6 6 0 0 1 6-6h4a6 6 0 0 1 6 6v1"/>',
};

function icon(name) {
  return el('span', { html: `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round">${ICONS[name] || ''}</svg>` });
}

function statCard({ label, value, hint, ico, tone }) {
  return el('div', { class: 'card stat' },
    el('div', { class: 'stat-flex' },
      ico ? el('div', { class: `stat-ico ${tone || ''}` }, icon(ico)) : null,
      el('div', {},
        el('div', { class: 'label' }, label),
        el('div', { class: 'value' }, value),
      ),
    ),
    hint ? el('div', { class: 'hint' }, hint) : null,
  );
}

function quickLink(href, title, sub, ico) {
  return el('a', { class: 'card quick-link', href },
    el('div', { class: 'ql-ico' }, icon(ico)),
    el('div', {},
      el('div', { class: 'ql-title' }, title),
      el('div', { class: 'ql-sub' }, sub),
    ),
    el('div', { class: 'spacer' }),
    el('span', { class: 'muted' }, '→'),
  );
}

function actionTone(action) {
  if (!action) return 'gray';
  if (action.startsWith('CREATE')) return 'blue';
  if (action.startsWith('ACTIVATE')) return 'green';
  if (action.startsWith('UPDATE')) return 'amber';
  if (action.startsWith('CANCEL') || action.startsWith('DEACTIVATE')) return 'red';
  return 'gray';
}

async function renderStaffStats(root) {
  const grid = el('div', { class: 'grid grid-stats' });
  root.appendChild(grid);
  grid.appendChild(spinner());

  try {
    const [allUsers, members, plans, subs] = await Promise.all([
      usersApi.list({ page: 1, pageSize: 1 }),
      usersApi.list({ roleCode: 'MEMBER', page: 1, pageSize: 1 }),
      membershipsApi.listPlans(),
      membershipsApi.listSubscriptions({ page: 1, pageSize: 1 }),
    ]);
    grid.replaceChildren(
      statCard({ label: 'Tổng người dùng', value: allUsers?.pagination?.totalCount ?? 0, hint: 'Tài khoản trong hệ thống', ico: 'users', tone: 'blue' }),
      statCard({ label: 'Hội viên', value: members?.pagination?.totalCount ?? 0, hint: 'Tài khoản vai trò MEMBER', ico: 'member', tone: 'green' }),
      statCard({ label: 'Gói tập', value: plans?.length ?? 0, hint: 'Gói đang mở bán', ico: 'plans', tone: 'amber' }),
      statCard({ label: 'Đăng ký gói', value: subs?.pagination?.totalCount ?? 0, hint: 'Tất cả đăng ký', ico: 'subscription', tone: 'blue' }),
    );
  } catch (err) {
    grid.replaceChildren(statCard({ label: 'Lỗi tải dữ liệu', value: '!', hint: err.message }));
  }
}

async function renderMemberPanel(root) {
  const panel = el('div', { class: 'card card-pad' },
    el('div', { class: 'section-title' }, 'Gói tập của tôi'),
    el('div', { class: 'section-sub' }, 'Trạng thái gói đang hoạt động của bạn.'),
  );
  root.appendChild(panel);

  try {
    const sub = await membershipsApi.mySubscription();
    panel.appendChild(el('dl', { class: 'kv' },
      el('dt', {}, 'Gói'), el('dd', {}, sub.planName),
      el('dt', {}, 'Trạng thái'), el('dd', {}, badge(SUBSCRIPTION_STATUS_LABELS[sub.status] || sub.status, statusTone(sub.status))),
      el('dt', {}, 'Bắt đầu'), el('dd', {}, formatDate(sub.startDate)),
      el('dt', {}, 'Kết thúc'), el('dd', {}, formatDate(sub.endDate)),
      el('dt', {}, 'Số buổi còn lại'), el('dd', {}, sub.remainingClasses ?? '∞'),
    ));
  } catch {
    panel.appendChild(el('p', { class: 'muted' }, 'Bạn chưa có gói tập đang hoạt động.'));
    panel.appendChild(el('a', { class: 'btn btn-primary btn-sm', href: '#/plans' }, 'Xem các gói tập'));
  }
}

async function renderRecentActivity(root) {
  const panel = el('div', { class: 'card card-pad' },
    el('div', { class: 'row', style: { marginBottom: '14px' } },
      el('div', {},
        el('div', { class: 'section-title' }, 'Hoạt động gần đây'),
        el('div', { class: 'section-sub', style: { margin: 0 } }, 'Nhật ký thao tác mới nhất trên hệ thống.'),
      ),
      el('div', { class: 'spacer' }),
      el('a', { class: 'btn btn-ghost btn-sm', href: '#/audit-logs' }, 'Xem tất cả'),
    ),
  );
  root.appendChild(panel);

  const host = el('div', {});
  panel.appendChild(host);
  host.appendChild(spinner());

  try {
    const res = await auditLogsApi.list({ page: 1, pageSize: 6 });
    const items = res?.items ?? [];
    if (!items.length) {
      host.replaceChildren(el('p', { class: 'muted', style: { margin: 0 } }, 'Chưa có hoạt động nào.'));
      return;
    }
    const list = el('div', { class: 'activity' });
    for (const log of items) {
      list.appendChild(
        el('div', { class: 'activity-item' },
          el('div', { class: 'avatar avatar-sm' }, initials(log.actorName || 'HT')),
          el('div', { class: 'activity-body' },
            el('div', { class: 'activity-top' },
              el('span', { class: 'cell-strong' }, log.actorName || 'Hệ thống'),
              badge(ACTION_LABELS[log.action] || log.action, actionTone(log.action)),
            ),
            el('div', { class: 'activity-sub' },
              `${ENTITY_TYPE_LABELS[log.entityType] || log.entityType} #${log.entityId} · ${formatDateTime(log.createdAt)}`),
          ),
        ),
      );
    }
    host.replaceChildren(list);
  } catch {
    host.replaceChildren(el('p', { class: 'muted', style: { margin: 0 } }, 'Không tải được hoạt động gần đây.'));
  }
}

export default {
  async render(root) {
    const user = getCurrentUser();
    const role = getRole();
    const isManager = role === 'CENTER_MANAGER';
    const today = new Date().toLocaleDateString('vi-VN', { weekday: 'long', day: '2-digit', month: 'long', year: 'numeric' });

    root.appendChild(
      el('div', { class: 'hero' },
        el('div', { class: 'hero-glow' }),
        el('h1', {}, `Xin chào, ${user?.fullName || 'bạn'} 👋`),
        el('p', {}, isManager
          ? 'Bảng điều khiển tổng quan về người dùng, gói tập và hoạt động của trung tâm.'
          : 'Chào mừng bạn quay lại. Theo dõi quá trình tập luyện và gói thành viên của bạn.'),
        el('div', { class: 'hero-meta' },
          badge(ROLE_LABELS[role] || role, 'blue'),
          el('span', { class: 'muted', style: { fontSize: '13px' } }, today),
        ),
      ),
    );

    if (role === 'CENTER_MANAGER' || role === 'RECEPTIONIST') {
      await renderStaffStats(root);
      root.appendChild(
        el('div', { class: 'grid grid-cards', style: { marginBottom: '22px' } },
          quickLink('#/users', 'Quản lý người dùng', 'Nhân sự, HLV & hội viên', 'users'),
          quickLink('#/subscriptions', 'Đăng ký gói tập', 'Tạo & kích hoạt gói', 'subscription'),
          quickLink('#/plans', 'Gói tập', 'Giá, thời hạn & quyền lợi', 'plans'),
        ),
      );
      if (isManager) {
        await renderRecentActivity(root);
      }
    } else if (role === 'MEMBER') {
      await renderMemberPanel(root);
      root.appendChild(
        el('div', { class: 'grid grid-cards', style: { marginTop: '20px' } },
          quickLink('#/plans', 'Khám phá gói tập', 'Các gói đang mở bán', 'plans'),
          quickLink('#/my-subscription', 'Gói của tôi', 'Trạng thái gói tập', 'subscription'),
          quickLink('#/profile', 'Hồ sơ & chỉ số', 'Cập nhật thông tin cá nhân', 'profile'),
        ),
      );
    } else {
      root.appendChild(
        el('div', { class: 'grid grid-cards' },
          quickLink('#/plans', 'Gói tập', 'Các gói đang mở bán', 'plans'),
          quickLink('#/profile', 'Hồ sơ cá nhân', 'Cập nhật thông tin', 'profile'),
        ),
      );
    }
  },
};
