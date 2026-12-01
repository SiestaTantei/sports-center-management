import { el, badge, statusTone, formatDate, spinner } from '../components/ui.js';
import { membershipsApi } from '../api/memberships.api.js';
import { SUBSCRIPTION_STATUS_LABELS } from '../config.js';

export default {
  roles: ['MEMBER'],
  async render(root) {
    root.appendChild(el('div', { class: 'page-head' },
      el('div', {},
        el('h1', { class: 'page-title' }, 'Gói của tôi'),
        el('p', { class: 'page-sub' }, 'Thông tin gói tập đang hoạt động của bạn.'),
      ),
    ));

    const host = el('div', { style: { maxWidth: '560px' } });
    root.appendChild(host);
    host.appendChild(spinner());

    try {
      const sub = await membershipsApi.mySubscription();
      host.replaceChildren(
        el('div', { class: 'card card-pad' },
          el('div', { class: 'row', style: { marginBottom: '16px' } },
            el('h2', { style: { margin: 0, fontSize: '20px' } }, sub.planName),
            el('div', { class: 'spacer' }),
            badge(SUBSCRIPTION_STATUS_LABELS[sub.status] || sub.status, statusTone(sub.status)),
          ),
          el('dl', { class: 'kv' },
            el('dt', {}, 'Bắt đầu'), el('dd', {}, formatDate(sub.startDate)),
            el('dt', {}, 'Kết thúc'), el('dd', {}, formatDate(sub.endDate)),
            el('dt', {}, 'Số buổi còn lại'), el('dd', {}, sub.remainingClasses ?? 'Không giới hạn'),
            el('dt', {}, 'Mã đăng ký'), el('dd', { class: 'mono' }, `#${sub.subscriptionId}`),
          ),
        ),
      );
    } catch {
      host.replaceChildren(
        el('div', { class: 'card card-pad', style: { textAlign: 'center' } },
          el('div', { style: { fontSize: '34px', marginBottom: '8px' } }, '🎟️'),
          el('p', { class: 'muted', style: { marginTop: 0 } }, 'Bạn chưa có gói tập đang hoạt động.'),
          el('a', { class: 'btn btn-primary', href: '#/plans' }, 'Khám phá các gói tập'),
        ),
      );
    }
  },
};
