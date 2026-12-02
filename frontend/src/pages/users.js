import { el, field, selectFromMap, badge, statusTone, formatDate, spinner, emptyState, initials } from '../components/ui.js';
import { openModal } from '../components/modal.js';
import { toastSuccess, toastError } from '../components/toast.js';
import { usersApi } from '../api/users.api.js';
import { getRole } from '../auth/session.js';
import { ROLE_LABELS, STATUS_LABELS } from '../config.js';

const ROLES = {
  CENTER_MANAGER: 'Quản lý',
  RECEPTIONIST: 'Lễ tân',
  COACH: 'Huấn luyện viên',
  MEMBER: 'Hội viên',
};
const STATUSES = { ACTIVE: 'Hoạt động', INACTIVE: 'Ngừng', LOCKED: 'Khoá' };
const GENDERS = { MALE: 'Nam', FEMALE: 'Nữ', OTHER: 'Khác' };

const roleTone = { CENTER_MANAGER: 'blue', RECEPTIONIST: 'blue', COACH: 'amber', MEMBER: 'green' };

export default {
  async render(root) {
    const isManager = getRole() === 'CENTER_MANAGER';
    const state = { keyword: '', roleCode: '', status: '', page: 1, pageSize: 10 };

    const head = el('div', { class: 'page-head' },
      el('div', {},
        el('h1', { class: 'page-title' }, 'Quản lý người dùng'),
        el('p', { class: 'page-sub' }, 'Tìm kiếm, tạo và quản lý tài khoản nhân sự & hội viên.'),
      ),
      el('button', { class: 'btn btn-primary', onClick: () => openCreate() }, '+ Thêm người dùng'),
    );
    root.appendChild(head);

    const filters = el('div', { class: 'filters' });
    const keywordInput = el('input', { class: 'grow', placeholder: 'Tìm theo tên / SĐT / email…', value: state.keyword });
    const roleSelect = selectFromMap(ROLES, { placeholder: 'Tất cả vai trò' });
    const statusSelect = selectFromMap(STATUSES, { placeholder: 'Tất cả trạng thái' });
    filters.append(keywordInput, roleSelect, statusSelect,
      el('button', { class: 'btn btn-ghost', onClick: () => { applyFilters(); } }, 'Tìm'));
    root.appendChild(filters);

    const tableHost = el('div', {});
    root.appendChild(tableHost);

    function applyFilters() {
      state.keyword = keywordInput.value.trim();
      state.roleCode = roleSelect.value;
      state.status = statusSelect.value;
      state.page = 1;
      load();
    }
    keywordInput.addEventListener('keydown', (e) => { if (e.key === 'Enter') applyFilters(); });

    async function load() {
      tableHost.replaceChildren(spinner());
      try {
        const res = await usersApi.list({
          keyword: state.keyword || undefined,
          roleCode: state.roleCode || undefined,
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
        tableHost.replaceChildren(emptyState('Không có người dùng nào khớp bộ lọc.', '🔍'));
        return;
      }

      const rows = items.map((u) => el('tr', {},
        el('td', {},
          el('div', { class: 'actor' },
            u.avatarUrl
              ? el('img', { class: 'avatar avatar-sm', src: u.avatarUrl, alt: u.fullName })
              : el('div', { class: 'avatar avatar-sm' }, initials(u.fullName)),
            el('div', {},
              el('div', { class: 'cell-strong' }, u.fullName),
              el('div', { class: 'cell-sub' }, u.email || '—'),
            ),
          ),
        ),
        el('td', { class: 'mono' }, u.phone),
        el('td', {}, badge(ROLE_LABELS[u.roleCode] || u.roleCode, roleTone[u.roleCode])),
        el('td', {}, badge(STATUS_LABELS[u.status] || u.status, statusTone(u.status))),
        el('td', {}, formatDate(u.createdAt)),
        el('td', {},
          el('div', { class: 'row' },
            el('button', { class: 'btn btn-ghost btn-sm', onClick: () => openEdit(u) }, 'Sửa'),
            isManager && u.roleCode !== 'CENTER_MANAGER'
              ? el('button', { class: 'btn btn-danger btn-sm', onClick: () => confirmDeactivate(u) }, 'Ngừng')
              : null,
          ),
        ),
      ));

      const table = el('table', {},
        el('thead', {}, el('tr', {},
          el('th', {}, 'Họ tên'), el('th', {}, 'SĐT'), el('th', {}, 'Vai trò'),
          el('th', {}, 'Trạng thái'), el('th', {}, 'Ngày tạo'), el('th', {}, ''),
        )),
        el('tbody', {}, ...rows),
      );

      const pager = el('div', { class: 'pagination' },
        el('span', {}, `Tổng ${pg.totalCount} • Trang ${pg.page}/${pg.totalPages || 1}`),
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

    function openCreate() {
      const form = el('form', {},
        el('div', { class: 'form-grid' },
          field('Vai trò', selectFromMap(ROLES, { name: 'roleCode', required: true, placeholder: 'Chọn vai trò' }), { span2: true }),
          field('Số điện thoại', el('input', { name: 'phone', required: '', placeholder: '09xx xxx xxx' })),
          field('Họ và tên', el('input', { name: 'fullName', required: '' })),
          field('Email', el('input', { name: 'email', type: 'email' })),
          field('Mật khẩu', el('input', { name: 'password', type: 'password', required: '', minlength: '6' })),
          field('Giới tính', selectFromMap(GENDERS, { name: 'gender', placeholder: 'Chọn' })),
          field('Ngày sinh', el('input', { name: 'dateOfBirth', type: 'date' })),
        ),
      );

      const modal = openModal({
        title: 'Thêm người dùng',
        content: form,
        actions: [
          { label: 'Huỷ', onClick: (close) => close() },
          {
            label: 'Tạo tài khoản', class: 'btn-primary', onClick: async (close) => {
              const btn = modal.root.querySelector('.modal-footer .btn-primary');
              btn.disabled = true;
              try {
                await usersApi.create({
                  roleCode: form.roleCode.value,
                  phone: form.phone.value.trim(),
                  email: form.email.value.trim() || null,
                  password: form.password.value,
                  fullName: form.fullName.value.trim(),
                  gender: form.gender.value || null,
                  dateOfBirth: form.dateOfBirth.value || null,
                });
                toastSuccess('Đã tạo tài khoản');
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

    function openEdit(u) {
      const form = el('form', {},
        el('div', { class: 'form-grid' },
          field('Họ và tên', el('input', { name: 'fullName', value: u.fullName, required: '' }), { span2: true }),
          field('Email', el('input', { name: 'email', type: 'email', value: u.email || '' })),
          field('Giới tính', selectFromMap(GENDERS, { name: 'gender', value: u.gender, placeholder: 'Chọn' })),
          field('Ngày sinh', el('input', { name: 'dateOfBirth', type: 'date', value: u.dateOfBirth || '' })),
          field('Ảnh đại diện (URL)', el('input', { name: 'avatarUrl', value: u.avatarUrl || '' }), { span2: true }),
        ),
      );

      const modal = openModal({
        title: `Sửa: ${u.fullName}`,
        content: form,
        actions: [
          { label: 'Huỷ', onClick: (close) => close() },
          {
            label: 'Lưu', class: 'btn-primary', onClick: async (close) => {
              const btn = modal.root.querySelector('.modal-footer .btn-primary');
              btn.disabled = true;
              try {
                await usersApi.update(u.userId, {
                  fullName: form.fullName.value.trim() || null,
                  email: form.email.value.trim() || null,
                  gender: form.gender.value || null,
                  dateOfBirth: form.dateOfBirth.value || null,
                  avatarUrl: form.avatarUrl.value.trim() || null,
                });
                toastSuccess('Đã cập nhật');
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

    function confirmDeactivate(u) {
      const modal = openModal({
        title: 'Ngừng tài khoản',
        content: el('p', {}, `Bạn có chắc muốn ngừng hoạt động tài khoản "${u.fullName}"?`),
        actions: [
          { label: 'Huỷ', onClick: (close) => close() },
          {
            label: 'Ngừng hoạt động', class: 'btn-danger', onClick: async (close) => {
              try {
                await usersApi.deactivate(u.userId);
                toastSuccess('Đã ngừng tài khoản');
                close();
                load();
              } catch (err) {
                toastError(err.message);
              }
            },
          },
        ],
      });
    }

    await load();
  },
};
