import { el, field, selectFromMap, spinner, badge, statusTone, formatDate } from '../components/ui.js';
import { toastSuccess, toastError } from '../components/toast.js';
import { usersApi } from '../api/users.api.js';
import { getRole, updateUser } from '../auth/session.js';
import { ROLE_LABELS, STATUS_LABELS, FITNESS_GOALS, EXPERIENCE_LEVELS } from '../config.js';

const GENDERS = { MALE: 'Nam', FEMALE: 'Nữ', OTHER: 'Khác' };

function section(title, subtitle, body) {
  return el('div', { class: 'card card-pad' },
    el('div', { class: 'section-title' }, title),
    subtitle ? el('div', { class: 'section-sub' }, subtitle) : null,
    body,
  );
}

export default {
  async render(root) {
    const role = getRole();
    root.appendChild(el('div', { class: 'page-head' }, el('h1', { class: 'page-title' }, 'Hồ sơ cá nhân')));

    const container = el('div', { class: 'stack', style: { maxWidth: '720px' } });
    container.appendChild(spinner());
    root.appendChild(container);

    let me;
    try {
      me = await usersApi.me();
    } catch (err) {
      container.replaceChildren(el('p', { class: 'muted' }, `Không tải được hồ sơ: ${err.message}`));
      return;
    }

    // ── Thông tin cơ bản ──────────────────────────────────────────────
    const infoForm = el('form', {
      onSubmit: async (e) => {
        e.preventDefault();
        const btn = infoForm.querySelector('button');
        btn.disabled = true;
        try {
          const updated = await usersApi.updateMe({
            fullName: infoForm.fullName.value.trim() || null,
            email: infoForm.email.value.trim() || null,
            gender: infoForm.gender.value || null,
            dateOfBirth: infoForm.dateOfBirth.value || null,
            avatarUrl: infoForm.avatarUrl.value.trim() || null,
          });
          updateUser({ fullName: updated.fullName, email: updated.email, avatarUrl: updated.avatarUrl });
          toastSuccess('Đã cập nhật thông tin');
        } catch (err) {
          toastError(err.message);
        } finally {
          btn.disabled = false;
        }
      },
    },
      el('div', { class: 'form-grid' },
        field('Họ và tên', el('input', { name: 'fullName', value: me.fullName || '', required: '' }), { span2: true }),
        field('Email', el('input', { name: 'email', type: 'email', value: me.email || '' })),
        field('Số điện thoại', el('input', { value: me.phone || '', disabled: '' })),
        field('Giới tính', selectFromMap(GENDERS, { name: 'gender', value: me.gender, placeholder: 'Chọn' })),
        field('Ngày sinh', el('input', { name: 'dateOfBirth', type: 'date', value: me.dateOfBirth || '' })),
        field('Ảnh đại diện (URL)', el('input', { name: 'avatarUrl', value: me.avatarUrl || '' }), { span2: true }),
      ),
      el('div', { class: 'row', style: { marginTop: '10px' } },
        badge(ROLE_LABELS[role] || role, 'blue'),
        badge(STATUS_LABELS[me.status] || me.status, statusTone(me.status)),
        el('span', { class: 'muted', style: { fontSize: '12px' } }, `Tham gia: ${formatDate(me.createdAt)}`),
        el('div', { class: 'spacer' }),
        el('button', { class: 'btn btn-primary', type: 'submit' }, 'Lưu thay đổi'),
      ),
    );
    container.replaceChildren(section('Thông tin cơ bản', 'Cập nhật họ tên, liên hệ và ảnh đại diện.', infoForm));

    // ── Hồ sơ học viên (chỉ MEMBER) ───────────────────────────────────
    if (role === 'MEMBER') {
      const mp = me.memberProfile || {};
      const memberForm = el('form', {
        onSubmit: async (e) => {
          e.preventDefault();
          const btn = memberForm.querySelector('button');
          btn.disabled = true;
          try {
            await usersApi.updateMemberProfile({
              fitnessGoal: memberForm.fitnessGoal.value || null,
              experienceLevel: memberForm.experienceLevel.value || null,
              heightCm: memberForm.heightCm.value ? Number(memberForm.heightCm.value) : null,
              weightKg: memberForm.weightKg.value ? Number(memberForm.weightKg.value) : null,
              medicalNotes: memberForm.medicalNotes.value.trim() || null,
              emergencyContact: memberForm.emergencyContact.value.trim() || null,
            });
            toastSuccess('Đã cập nhật hồ sơ tập luyện');
          } catch (err) {
            toastError(err.message);
          } finally {
            btn.disabled = false;
          }
        },
      },
        el('p', { class: 'muted', style: { fontSize: '12.5px', marginTop: 0 } },
          'Mã hội viên: ', el('span', { class: 'mono' }, mp.memberCode || '—')),
        el('div', { class: 'form-grid' },
          field('Mục tiêu', selectFromMap(FITNESS_GOALS, { name: 'fitnessGoal', value: mp.fitnessGoal, placeholder: 'Chọn' })),
          field('Trình độ', selectFromMap(EXPERIENCE_LEVELS, { name: 'experienceLevel', value: mp.experienceLevel, placeholder: 'Chọn' })),
          field('Chiều cao (cm)', el('input', { name: 'heightCm', type: 'number', min: '50', max: '260', step: '0.1', value: mp.heightCm ?? '' })),
          field('Cân nặng (kg)', el('input', { name: 'weightKg', type: 'number', min: '20', max: '300', step: '0.1', value: mp.weightKg ?? '' })),
          field('Liên hệ khẩn cấp', el('input', { name: 'emergencyContact', value: mp.emergencyContact || '' })),
          field('Ghi chú y tế', el('textarea', { name: 'medicalNotes', style: { gridColumn: 'span 2' } }, mp.medicalNotes || ''), { span2: true }),
        ),
        el('div', { class: 'row', style: { marginTop: '10px' } },
          el('div', { class: 'spacer' }),
          el('button', { class: 'btn btn-primary', type: 'submit' }, 'Lưu hồ sơ tập luyện'),
        ),
      );
      container.appendChild(section('Hồ sơ tập luyện', 'Thông tin dùng cho gợi ý bài tập và theo dõi sức khoẻ.', memberForm));
    }

    // ── Đổi mật khẩu ──────────────────────────────────────────────────
    const pwdForm = el('form', {
      onSubmit: async (e) => {
        e.preventDefault();
        const btn = pwdForm.querySelector('button');
        btn.disabled = true;
        try {
          await usersApi.changePassword({
            currentPassword: pwdForm.currentPassword.value,
            newPassword: pwdForm.newPassword.value,
          });
          toastSuccess('Đổi mật khẩu thành công');
          pwdForm.reset();
        } catch (err) {
          toastError(err.message);
        } finally {
          btn.disabled = false;
        }
      },
    },
      el('div', { class: 'form-grid' },
        field('Mật khẩu hiện tại', el('input', { name: 'currentPassword', type: 'password', required: '' })),
        field('Mật khẩu mới', el('input', { name: 'newPassword', type: 'password', required: '', minlength: '6' })),
      ),
      el('div', { class: 'row' },
        el('div', { class: 'spacer' }),
        el('button', { class: 'btn btn-primary', type: 'submit' }, 'Đổi mật khẩu'),
      ),
    );
    container.appendChild(section('Đổi mật khẩu', 'Nên dùng mật khẩu mạnh, tối thiểu 6 ký tự.', pwdForm));
  },
};
