import { el } from './ui.js';

let container = null;

function ensureContainer() {
  if (!container) {
    container = el('div', { class: 'toast-container' });
    document.body.appendChild(container);
  }
  return container;
}

function show(message, type = 'info') {
  const node = el('div', { class: `toast toast-${type}` }, message);
  ensureContainer().appendChild(node);
  setTimeout(() => {
    node.classList.add('toast-out');
    setTimeout(() => node.remove(), 300);
  }, 3200);
}

export const toast = (message) => show(message, 'info');
export const toastSuccess = (message) => show(message, 'success');
export const toastError = (message) => show(message, 'error');
