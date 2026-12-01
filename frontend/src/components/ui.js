// DOM helper tối giản + các hàm format dùng chung.

/**
 * Tạo element: el('div', { class:'x', onClick: fn }, 'text', childNode)
 */
export function el(tag, props = {}, ...children) {
  const node = document.createElement(tag);
  for (const [key, value] of Object.entries(props || {})) {
    if (value === undefined || value === null || value === false) continue;
    if (key === 'class') node.className = value;
    else if (key === 'html') node.innerHTML = value;
    else if (key === 'style' && typeof value === 'object') Object.assign(node.style, value);
    else if (key.startsWith('on') && typeof value === 'function') {
      node.addEventListener(key.slice(2).toLowerCase(), value);
    } else if (key === 'value') {
      node.value = value;
    } else if (value === true) {
      node.setAttribute(key, '');
    } else {
      node.setAttribute(key, value);
    }
  }
  append(node, children);
  return node;
}

function append(node, children) {
  for (const child of children.flat(Infinity)) {
    if (child === null || child === undefined || child === false) continue;
    node.appendChild(
      typeof child === 'string' || typeof child === 'number'
        ? document.createTextNode(String(child))
        : child,
    );
  }
}

export function clear(node) {
  while (node.firstChild) node.removeChild(node.firstChild);
}

const currencyFmt = new Intl.NumberFormat('vi-VN', {
  style: 'currency',
  currency: 'VND',
  maximumFractionDigits: 0,
});

export function formatCurrency(value) {
  const n = Number(value);
  return Number.isFinite(n) ? currencyFmt.format(n) : '—';
}

export function formatDate(value) {
  if (!value) return '—';
  const d = new Date(value);
  if (Number.isNaN(d.getTime())) return String(value);
  return d.toLocaleDateString('vi-VN', { day: '2-digit', month: '2-digit', year: 'numeric' });
}

export function formatDateTime(value) {
  if (!value) return '—';
  const d = new Date(value);
  if (Number.isNaN(d.getTime())) return String(value);
  return d.toLocaleString('vi-VN', {
    day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit',
  });
}

export function initials(name) {
  if (!name) return '?';
  return name.trim().split(/\s+/).slice(-2).map((w) => w[0]).join('').toUpperCase();
}

export function badge(text, tone = 'gray') {
  const tones = { blue: 'badge-blue', green: 'badge-green', amber: 'badge-amber', red: 'badge-red', gray: 'badge-gray' };
  return el('span', { class: `badge ${tones[tone] || 'badge-gray'}` }, text);
}

export function statusTone(status) {
  return { ACTIVE: 'green', INACTIVE: 'gray', LOCKED: 'red',
    PENDING_PAYMENT: 'amber', EXPIRED: 'gray', CANCELLED: 'red' }[status] || 'gray';
}

/** Tạo select từ object { VALUE: 'Nhãn' } */
export function selectFromMap(map, { name, value, required = false, placeholder } = {}) {
  const select = el('select', { name, ...(required ? { required: '' } : {}) });
  if (placeholder !== undefined) select.appendChild(el('option', { value: '' }, placeholder));
  for (const [val, label] of Object.entries(map)) {
    select.appendChild(el('option', { value: val, ...(val === value ? { selected: '' } : {}) }, label));
  }
  return select;
}

/** Ô nhập gắn nhãn */
export function field(label, input, { span2 = false } = {}) {
  return el('label', { class: `field${span2 ? ' span-2' : ''}` }, el('span', {}, label), input);
}

export function spinner() {
  return el('div', { class: 'spinner' });
}

export function emptyState(message, icon = '📭') {
  return el('div', { class: 'empty' }, el('div', { class: 'big' }, icon), message);
}
