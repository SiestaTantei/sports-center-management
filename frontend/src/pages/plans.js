import { el, field, formatCurrency, badge, spinner, emptyState } from '../components/ui.js';
import { openModal } from '../components/modal.js';
import { toastSuccess, toastError } from '../components/toast.js';
import { membershipsApi } from '../api/memberships.api.js';
import { getRole } from '../auth/session.js';

export default {
  async render(root) {
    const isManager = getRole() === 'CENTER_MANAGER';

    const head = el('div', { class: 'page-head' },
      el('div', {},
        el('h1', { class: 'page-title' }, 'Gói tập'),
        el('p', { class: 'page-sub' }, isManager
          ? 'Quản lý giá, thời hạn và số buổi của các gói thành viên.'
          : 'Các gói tập đang được mở bán tại trung tâm.'),
      ),
      isManager ? el('button', { class: 'btn btn-primary', onClick: () => openCreate() }, '+ Thêm gói') : null,
    );
    root.appendChild(head);

    const host = el('div', {});
    root.appendChild(host);

    async function load() {
      host.replaceChildren(spinner());
      try {
        let plans;
        if (isManager) {
          const res = await membershipsApi.listPlansPaged({ page: 1, pageSize: 100 });
          plans = res?.items ?? [];
        } else {
          plans = await membershipsApi.listPlans();
        }
        renderCards(plans || []);
      } catch (err) {
        host.replaceChildren(el('p', { class: 'muted' }, `Lỗi: ${err.message}`));
      }
    }

    function renderCards(plans) {
      if (!plans.length) {
        host.replaceChildren(emptyState('Chưa có gói tập nào.', '💳'));
        return;
      }
      const grid = el('div', { class: 'grid grid-cards' });
      for (const p of plans) {
        grid.appendChild(planCard(p));
      }
      host.replaceChildren(grid);
    }

    function planCard(p) {
      return el('div', { class: 'card plan' },
        el('div', { class: 'row' },
          el('div', { class: 'code' }, p.code),
          el('div', { class: 'spacer' }),
          badge(p.isActive ? 'Đang bán' : 'Tạm ẩn', p.isActive ? 'green' : 'gray'),
        ),
        el('h3', {}, p.name),
        el('div', { class: 'price' }, formatCurrency(p.price), el('small', {}, ' / gói')),
        el('div', { class: 'meta' },
          el('div', {}, `⏳ ${p.durationDays} ngày`),
          el('div', {}, `🎟️ ${p.maxClasses ? `${p.maxClasses} buổi` : 'Không giới hạn buổi'}`),
        ),
        p.description ? el('div', { class: 'desc' }, p.description) : el('div', { class: 'desc' }),
        isManager
          ? el('div', { class: 'actions' },
              el('button', { class: 'btn btn-ghost btn-sm', onClick: () => openEdit(p) }, 'Sửa'),
              el('button', {
                class: `btn btn-sm ${p.isActive ? 'btn-danger' : 'btn-success'}`,
                onClick: () => toggleActive(p),
              }, p.isActive ? 'Tạm ẩn' : 'Mở bán'),
            )
          : null,
      );
    }

    async function toggleActive(p) {
      try {
        await membershipsApi.updatePlan(p.planId, { isActive: !p.isActive });
        toastSuccess(p.isActive ? 'Đã tạm ẩn gói' : 'Đã mở bán gói');
        load();
      } catch (err) {
        toastError(err.message);
      }
    }

    function openCreate() {
      const form = el('form', {},
        el('div', { class: 'form-grid' },
          field('Mã gói', el('input', { name: 'code', required: '', placeholder: 'VD: MONTHLY' })),
          field('Tên gói', el('input', { name: 'name', required: '', placeholder: 'Gói 1 tháng' })),
          field('Thời hạn (ngày)', el('input', { name: 'durationDays', type: 'number', min: '1', required: '', value: '30' })),
          field('Số buổi (trống = không giới hạn)', el('input', { name: 'maxClasses', type: 'number', min: '1' })),
          field('Giá (VND)', el('input', { name: 'price', type: 'number', min: '0', required: '', value: '500000' })),
          field('Mô tả', el('textarea', { name: 'description' }), { span2: true }),
        ),
      );
      const modal = openModal({
        title: 'Thêm gói tập',
        content: form,
        actions: [
          { label: 'Huỷ', onClick: (close) => close() },
          {
            label: 'Tạo gói', class: 'btn-primary', onClick: async (close) => {
              const btn = modal.root.querySelector('.modal-footer .btn-primary');
              btn.disabled = true;
              try {
                await membershipsApi.createPlan({
                  code: form.code.value.trim().toUpperCase(),
                  name: form.name.value.trim(),
                  description: form.description.value.trim() || null,
                  durationDays: Number(form.durationDays.value),
                  maxClasses: form.maxClasses.value ? Number(form.maxClasses.value) : null,
                  price: Number(form.price.value),
                });
                toastSuccess('Đã tạo gói tập');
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

    function openEdit(p) {
      const form = el('form', {},
        el('div', { class: 'form-grid' },
          field('Mã gói', el('input', { value: p.code, disabled: '' })),
          field('Tên gói', el('input', { name: 'name', required: '', value: p.name })),
          field('Thời hạn (ngày)', el('input', { name: 'durationDays', type: 'number', min: '1', value: p.durationDays })),
          field('Số buổi (trống = không giới hạn)', el('input', { name: 'maxClasses', type: 'number', min: '1', value: p.maxClasses ?? '' })),
          field('Giá (VND)', el('input', { name: 'price', type: 'number', min: '0', value: p.price })),
          field('Mô tả', el('textarea', { name: 'description' }, p.description || ''), { span2: true }),
        ),
      );
      const modal = openModal({
        title: `Sửa gói: ${p.name}`,
        content: form,
        actions: [
          { label: 'Huỷ', onClick: (close) => close() },
          {
            label: 'Lưu', class: 'btn-primary', onClick: async (close) => {
              const btn = modal.root.querySelector('.modal-footer .btn-primary');
              btn.disabled = true;
              try {
                await membershipsApi.updatePlan(p.planId, {
                  name: form.name.value.trim(),
                  description: form.description.value.trim() || null,
                  durationDays: Number(form.durationDays.value),
                  maxClasses: form.maxClasses.value ? Number(form.maxClasses.value) : null,
                  price: Number(form.price.value),
                });
                toastSuccess('Đã cập nhật gói');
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

    await load();
  },
};
