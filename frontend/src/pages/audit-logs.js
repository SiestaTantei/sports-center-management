import { el, selectFromMap, badge, formatDateTime, spinner, emptyState, initials } from '../components/ui.js';
import { openModal } from '../components/modal.js';
import { toastError } from '../components/toast.js';
import { auditLogsApi } from '../api/auditlogs.api.js';
import { ACTION_LABELS, ENTITY_TYPE_LABELS } from '../config.js';

const ACTIONS = ACTION_LABELS;
const ENTITIES = ENTITY_TYPE_LABELS;

function actionTone(action) {
  if (!action) return 'gray';
  if (action.startsWith('CREATE')) return 'blue';
  if (action.startsWith('ACTIVATE')) return 'green';
  if (action.startsWith('UPDATE')) return 'amber';
  if (action.startsWith('CANCEL') || action.startsWith('DEACTIVATE') || action.includes('DELETE')) return 'red';
  return 'gray';
}

function actionLabel(action) {
  return ACTION_LABELS[action] || action;
}

function entityLabel(type) {
  return ENTITY_TYPE_LABELS[type] || type;
}

function prettyJson(raw) {
  if (!raw) return null;
  try {
    return JSON.stringify(JSON.parse(raw), null, 2);
  } catch {
    return raw;
  }
}

export default {
  roles: ['CENTER_MANAGER'],
  async render(root) {
    const state = { keyword: '', action: '', entityType: '', fromDate: '', toDate: '', page: 1, pageSize: 15 };

    root.appendChild(
      el('div', { class: 'page-head' },
        el('div', {},
          el('h1', { class: 'page-title' }, 'Nhật ký thao tác'),
          el('p', { class: 'page-sub' }, 'Theo dõi mọi thao tác quan trọng trên hệ thống để đảm bảo minh bạch & an toàn.'),
        ),
        el('button', { class: 'btn btn-ghost', onClick: () => load() }, '↻ Làm mới'),
      ),
    );

    const filters = el('div', { class: 'filters filters-audit' });
    const keywordInput = el('input', { class: 'grow', placeholder: 'Tìm theo người thao tác / đối tượng…', value: state.keyword });
    const actionSelect = selectFromMap(ACTIONS, { placeholder: 'Tất cả hành động' });
    const entitySelect = selectFromMap(ENTITIES, { placeholder: 'Tất cả đối tượng' });
    const fromInput = el('input', { type: 'date', title: 'Từ ngày' });
    const toInput = el('input', { type: 'date', title: 'Đến ngày' });

    filters.append(
      keywordInput, actionSelect, entitySelect, fromInput, toInput,
      el('button', { class: 'btn btn-primary', onClick: () => applyFilters() }, 'Lọc'),
    );
    root.appendChild(filters);

    const tableHost = el('div', {});
    root.appendChild(tableHost);

    function applyFilters() {
      state.keyword = keywordInput.value.trim();
      state.action = actionSelect.value;
      state.entityType = entitySelect.value;
      state.fromDate = fromInput.value;
      state.toDate = toInput.value;
      state.page = 1;
      load();
    }
    keywordInput.addEventListener('keydown', (e) => { if (e.key === 'Enter') applyFilters(); });

    async function load() {
      tableHost.replaceChildren(spinner());
      try {
        const res = await auditLogsApi.list({
          keyword: state.keyword || undefined,
          action: state.action || undefined,
          entityType: state.entityType || undefined,
          fromDate: state.fromDate || undefined,
          toDate: state.toDate || undefined,
          page: state.page,
          pageSize: state.pageSize,
        });
        renderTable(res);
      } catch (err) {
        tableHost.replaceChildren(el('p', { class: 'muted' }, `Lỗi: ${err.message}`));
        toastError(err.message);
      }
    }

    function renderTable(res) {
      const items = res?.items ?? [];
      const pg = res?.pagination ?? { page: 1, totalPages: 1, totalCount: 0 };

      if (!items.length) {
        tableHost.replaceChildren(emptyState('Chưa có thao tác nào khớp bộ lọc.', '📜'));
        return;
      }

      const rows = items.map((log) => {
        const actor = log.actorName
          ? el('div', { class: 'actor' },
              el('div', { class: 'avatar avatar-sm' }, initials(log.actorName)),
              el('div', {},
                el('div', { class: 'cell-strong' }, log.actorName),
                el('div', { class: 'cell-sub' }, log.actorId ? `#${log.actorId}` : 'Hệ thống'),
              ),
            )
          : el('div', { class: 'cell-sub' }, 'Hệ thống');

        const hasDetails = Boolean(log.oldValues || log.newValues || log.ipAddress);

        return el('tr', {},
          el('td', {}, el('div', { class: 'cell-strong' }, formatDateTime(log.createdAt))),
          el('td', {}, actor),
          el('td', {}, badge(actionLabel(log.action), actionTone(log.action))),
          el('td', {},
            el('div', { class: 'cell-strong' }, entityLabel(log.entityType)),
            el('div', { class: 'cell-sub mono' }, `#${log.entityId}`),
          ),
          el('td', {},
            hasDetails
              ? el('button', { class: 'btn btn-ghost btn-sm', onClick: () => showDetails(log) }, 'Chi tiết')
              : el('span', { class: 'cell-sub' }, '—'),
          ),
        );
      });

      const table = el('table', {},
        el('thead', {}, el('tr', {},
          el('th', {}, 'Thời gian'), el('th', {}, 'Người thao tác'),
          el('th', {}, 'Hành động'), el('th', {}, 'Đối tượng'), el('th', {}, ''),
        )),
        el('tbody', {}, ...rows),
      );

      const pager = el('div', { class: 'pagination' },
        el('span', {}, `Tổng ${pg.totalCount} thao tác • Trang ${pg.page}/${pg.totalPages || 1}`),
        el('div', { class: 'row' },
          el('button', {
            class: 'btn btn-ghost btn-sm',
            disabled: pg.page <= 1 ? '' : null,
            onClick: () => { state.page = Math.max(1, state.page - 1); load(); },
          }, '‹ Trước'),
          el('button', {
            class: 'btn btn-ghost btn-sm',
            disabled: pg.page >= (pg.totalPages || 1) ? '' : null,
            onClick: () => { state.page += 1; load(); },
          }, 'Sau ›'),
        ),
      );

      tableHost.replaceChildren(el('div', { class: 'table-wrap' }, table), pager);
    }

    function showDetails(log) {
      const body = el('div', { class: 'stack' });

      body.appendChild(
        el('div', { class: 'audit-summary' },
          el('div', {}, badge(actionLabel(log.action), actionTone(log.action))),
          el('div', { class: 'cell-sub' }, `Thực hiện lúc ${formatDateTime(log.createdAt)}`),
        ),
      );

      const oldVal = prettyJson(log.oldValues);
      const newVal = prettyJson(log.newValues);

      if (oldVal) {
        body.appendChild(
          el('div', {},
            el('div', { class: 'section-title', style: { fontSize: '13px' } }, 'Giá trị trước'),
            el('pre', { class: 'code-block' }, oldVal),
          ),
        );
      }
      if (newVal) {
        body.appendChild(
          el('div', {},
            el('div', { class: 'section-title', style: { fontSize: '13px' } }, 'Giá trị sau'),
            el('pre', { class: 'code-block' }, newVal),
          ),
        );
      }
      if (log.ipAddress) {
        body.appendChild(el('p', { class: 'muted', style: { fontSize: '12.5px', margin: 0 } }, `Địa chỉ IP: ${log.ipAddress}`));
      }

      openModal({
        title: 'Chi tiết thao tác',
        content: body,
        actions: [{ label: 'Đóng', class: 'btn-ghost', onClick: (close) => close() }],
      });
    }

    await load();
  },
};
