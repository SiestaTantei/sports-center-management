import { el } from '../components/ui.js';

export default {
  async render(root) {
    root.appendChild(
      el('div', { class: 'card card-pad', style: { textAlign: 'center', maxWidth: '520px' } },
        el('div', { style: { fontSize: '40px', marginBottom: '8px' } }, '🧭'),
        el('h2', { style: { margin: '0 0 6px' } }, 'Không tìm thấy trang'),
        el('p', { class: 'muted', style: { marginTop: '0' } }, 'Đường dẫn bạn truy cập không tồn tại.'),
        el('a', { class: 'btn btn-primary', href: '#/dashboard' }, 'Về trang tổng quan'),
      ),
    );
  },
};
