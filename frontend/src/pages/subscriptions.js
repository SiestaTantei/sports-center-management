import { el, field, selectFromMap, badge, statusTone, formatDate, spinner, emptyState } from '../components/ui.js';
import { openModal } from '../components/modal.js';
import { toastSuccess, toastError } from '../components/toast.js';
import { membershipsApi } from '../api/memberships.api.js';
import { usersApi } from '../api/users.api.js';
import { SUBSCRIPTION_STATUS_LABELS } from '../config.js';

export default {
  async render(root) {
    const state = { memberId: '', status: '', page: 1, pageSize: 10 };
    let members = [];
    let plans = [];

    const head = el('div', { class: 'page-head' },
      el('div', {},
        el('h1', { class: 'page-title' }, 'Đăng ký gói tập'),
        el('p', { class: 'page-sub' }, 'Tạo đăng ký, kích hoạt sau thanh toán hoặc huỷ gói cho hội viên.'),
      ),
      el('button', { class: 'btn btn-primary', onClick: () => openCreate() }, '+ Tạo đăng ký'),
    );
    root.appendChild(head);

    const filters = el('div', { class: 'filters' });
    const memberSelect = el('select', {});
    const statusSelect = selectFromMap(SUBSCRIPTION_STATUS_LABELS, { placeholder: 'Tất cả trạng thái' });
    filters.append(memberSelect, statusSelect,
      el('button', { class: 'btn btn-ghost', onClick: () => { applyFilters(); } }, 'Lọc'));
    root.appendChild(filters);

    const tableHost = el('div', {});
    root.appendChild(tableHost);

    function applyFilters() {
      state.memberId = memberSelect.value;
      state.status = statusSelect.value;
      state.page = 1;
      load();
    }

    async function loadLookups() {
      try {
        const [memberRes, planRes] = await Promise.all([
          usersApi.list({ roleCode: 'MEMBER', page: 1, pageSize: 100 }),
          membershipsApi.listPlans(),
        ]);
        members = memberRes?.items ?? [];
        plans = planRes ?? [];
        memberSelect.replaceChildren(el('option', { value: '' }, 'Tất cả hội viên'));
        for (const m of members) {
          memberSelect.appendChild(el('option', { value: m.userId }, m.fullName));
        }
      } catch {
        /* bỏ qua lỗi lookup */
      }
    }

    async function load() {
      tableHost.replaceChildren(spinner());
      try {
        const res = await membershipsApi.listSubscriptions({
          memberId: state.memberId || undefined,
          status: state.status || undefined,
          page: state.page,
          pageSize: state.pageSize,
        });
        renderTable(res);
      } catch (err) {
        tableHost.replaceChildren(el('p', { class: 'muted' }, `Lỗi: ${err.message}`));
      }
    }

    function renderTable(res) {
      const items = res?.items ?? [];
      const pg = res?.pagination ?? { page: 1, totalPages: 1, totalCount: 0 };
      if (!items.length) {
        tableHost.replaceChildren(emptyState('Chưa có đăng ký nào.', '🎟️'));
        return;
      }

      const rows = items.map((s) => {
        const canActivate = s.status === 'PENDING_PAYMENT';
        const canCancel = s.status !== 'CANCELLED' && s.status !== 'EXPIRED';
        return el('tr', {},
          el('td', {},
            el('div', { class: 'cell-strong' }, s.memberName),
            el('div', { class: 'cell-sub' }, `#${s.memberId}`),
          ),
          el('td', {}, s.planName),
          el('td', {}, formatDate(s.startDate)),
          el('td', {}, formatDate(s.endDate)),
          el('td', {}, s.remainingClasses ?? '∞'),
          el('td', {}, badge(SUBSCRIPTION_STATUS_LABELS[s.status] || s.status, statusTone(s.status))),
          el('td', {},
            el('div', { class: 'row' },
              canActivate ? el('button', { class: 'btn btn-success btn-sm', onClick: () => activate(s) }, 'Kích hoạt') : null,
              canCancel ? el('button', { class: 'btn btn-danger btn-sm', onClick: () => cancel(s) }, 'Huỷ') : null,
            ),
          ),
        );
      });

      const table = el('table', {},
        el('thead', {}, el('tr', {},
          el('th', {}, 'Hội viên'), el('th', {}, 'Gói'), el('th', {}, 'Bắt đầu'),
          el('th', {}, 'Kết thúc'), el('th', {}, 'Buổi'), el('th', {}, 'Trạng thái'), el('th', {}, ''),
        )),
        el('tbody', {}, ...rows),
      );

      const pager = el('div', { class: 'pagination' },
        el('span', {}, `Tổng ${pg.totalCount} • Trang ${pg.page}/${pg.totalPages || 1}`),
        el('div', { class: 'row' },
          el('button', { class: 'btn btn-ghost btn-sm', disabled: pg.page <= 1 ? '' : null, onClick: () => { state.page = Math.max(1, state.page - 1); load(); } }, '‹ Trước'),
          el('button', { class: 'btn btn-ghost btn-sm', disabled: pg.page >= (pg.totalPages || 1) ? '' : null, onClick: () => { state.page += 1; load(); } }, 'Sau ›'),
        ),
      );

      tableHost.replaceChildren(el('div', { class: 'table-wrap' }, table), pager);
    }

    async function activate(s) {
      try {
        await membershipsApi.activateSubscription(s.subscriptionId);
        toastSuccess('Đã kích hoạt gói');
        load();
      } catch (err) { toastError(err.message); }
    }

    function cancel(s) {
      openModal({
        title: 'Huỷ đăng ký',
        content: el('p', {}, `Huỷ đăng ký gói "${s.planName}" của ${s.memberName}?`),
        actions: [
          { label: 'Không', onClick: (close) => close() },
          { label: 'Huỷ gói', class: 'btn-danger', onClick: async (close) => {
              try {
                await membershipsApi.cancelSubscription(s.subscriptionId);
                toastSuccess('Đã huỷ đăng ký');
                close();
                load();
              } catch (err) { toastError(err.message); }
            } },
        ],
      });
    }

    function openCreate() {
      if (!members.length || !plans.length) {
        toastError('Cần có ít nhất 1 hội viên và 1 gói tập đang bán.');
      }
      const memberOptions = el('select', { name: 'memberId', required: '' });
      memberOptions.appendChild(el('option', { value: '' }, 'Chọn hội viên'));
      for (const m of members) memberOptions.appendChild(el('option', { value: m.userId }, `${m.fullName} (${m.phone})`));

      const planOptions = el('select', { name: 'planId', required: '' });
      planOptions.appendChild(el('option', { value: '' }, 'Chọn gói'));
      for (const p of plans) planOptions.appendChild(el('option', { value: p.planId }, `${p.name} — ${p.durationDays} ngày`));

      const today = new Date().toISOString().slice(0, 10);
      const form = el('form', {},
        el('div', { class: 'form-grid' },
          field('Hội viên', memberOptions, { span2: true }),
          field('Gói tập', planOptions, { span2: true }),
          field('Ngày bắt đầu', el('input', { name: 'startDate', type: 'date', value: today, required: '' }), { span2: true }),
          el('p', { class: 'muted span-2', style: { fontSize: '12.5px', margin: '0 0 8px' } },
            'Gia hạn sớm: nếu hội viên đang có gói hoạt động, ngày bắt đầu sẽ tự nối tiếp sau ngày kết thúc gói cũ — không mất ngày còn lại.'),
        ),
      );

      const modal = openModal({
        title: 'Tạo đăng ký gói',
        content: form,
        actions: [
          { label: 'Huỷ', onClick: (close) => close() },
          {
            label: 'Tạo', class: 'btn-primary', onClick: async (close) => {
              const btn = modal.root.querySelector('.modal-footer .btn-primary');
              btn.disabled = true;
              try {
                await membershipsApi.createSubscription({
                  memberId: Number(form.memberId.value),
                  planId: Number(form.planId.value),
                  startDate: form.startDate.value,
                });
                toastSuccess('Đã tạo đăng ký (chờ thanh toán)');
                close();
                load();
              } catch (err) {
                toastError(err.message);
              } finally {
                btn.disabled = false;
              }
            },
          },
        ],
      });
    }

    await loadLookups();
    await load();
  },
};
