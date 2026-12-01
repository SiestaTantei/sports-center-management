import { el, formatDate, badge, statusTone, spinner } from '../components/ui.js';
import { getCurrentUser, getRole } from '../auth/session.js';
import { ROLE_LABELS, SUBSCRIPTION_STATUS_LABELS } from '../config.js';
import { usersApi } from '../api/users.api.js';
import { membershipsApi } from '../api/memberships.api.js';

function statCard(label, value, hint) {
  return el('div', { class: 'card stat' },
    el('div', { class: 'label' }, label),
    el('div', { class: 'value' }, value),
    hint ? el('div', { class: 'hint' }, hint) : null,
  );
}

function quickLink(href, label, icon) {
  return el('a', { class: 'card card-pad', href, style: { display: 'flex', alignItems: 'center', gap: '12px' } },
    el('div', { style: { fontSize: '22px' } }, icon),
    el('div', {}, el('div', { style: { fontWeight: '600' } }, label)),
  );
}

async function renderStaffStats(root) {
  const grid = el('div', { class: 'grid grid-stats' });
  root.appendChild(grid);
  grid.appendChild(spinner());

  try {
    const [users, plans, subs] = await Promise.all([
      usersApi.list({ page: 1, pageSize: 1 }),
      membershipsApi.listPlans(),
      membershipsApi.listSubscriptions({ page: 1, pageSize: 1 }),
    ]);
    grid.replaceChildren(
      statCard('Tổng người dùng', users?.pagination?.totalCount ?? 0, 'Tài khoản trong hệ thống'),
      statCard('Gói tập', plans?.length ?? 0, 'Số gói đang mở bán'),
      statCard('Đăng ký gói', subs?.pagination?.totalCount ?? 0, 'Tất cả đăng ký'),
    );
  } catch (err) {
    grid.replaceChildren(statCard('Lỗi tải dữ liệu', '!', err.message));
  }
}

async function renderMemberPanel(root) {
  const panel = el('div', { class: 'card card-pad' },
    el('div', { class: 'section-title' }, 'Gói tập của tôi'),
    el('div', { class: 'section-sub' }, 'Trạng thái gói đang hoạt động.'),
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

export default {
  async render(root) {
    const user = getCurrentUser();
    const role = getRole();

    root.appendChild(
      el('div', { class: 'page-head' },
        el('div', {},
          el('h1', { class: 'page-title' }, `Xin chào, ${user?.fullName || 'bạn'} 👋`),
          el('p', { class: 'page-sub' },
            el('span', {}, 'Vai trò: '),
            badge(ROLE_LABELS[role] || role, 'blue'),
          ),
        ),
      ),
    );

    if (role === 'CENTER_MANAGER' || role === 'RECEPTIONIST') {
      await renderStaffStats(root);
      root.appendChild(
        el('div', { class: 'grid grid-cards' },
          quickLink('#/users', 'Quản lý người dùng', '👥'),
          quickLink('#/subscriptions', 'Đăng ký gói tập', '🎟️'),
          quickLink('#/plans', 'Gói tập', '💳'),
          quickLink('#/profile', 'Hồ sơ cá nhân', '⚙️'),
        ),
      );
    } else if (role === 'MEMBER') {
      await renderMemberPanel(root);
      root.appendChild(
        el('div', { class: 'grid grid-cards', style: { marginTop: '20px' } },
          quickLink('#/plans', 'Khám phá gói tập', '💳'),
          quickLink('#/my-subscription', 'Gói của tôi', '🎟️'),
          quickLink('#/profile', 'Hồ sơ & chỉ số', '⚙️'),
        ),
      );
    } else {
      // COACH
      root.appendChild(
        el('div', { class: 'grid grid-cards' },
          quickLink('#/plans', 'Gói tập', '💳'),
          quickLink('#/profile', 'Hồ sơ cá nhân', '⚙️'),
        ),
      );
    }
  },
};
