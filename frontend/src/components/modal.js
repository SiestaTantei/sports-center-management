import { el } from './ui.js';

/**
 * Mở modal.
 * @param {object} opts
 * @param {string} opts.title
 * @param {Node}   opts.content
 * @param {Array<{label, class?, onClick?}>} opts.actions
 * @returns {{ close: () => void, root: HTMLElement }}
 */
export function openModal({ title, content, actions = [], size = '' }) {
  const overlay = el('div', { class: 'modal-overlay' });

  const close = () => {
    overlay.remove();
    document.removeEventListener('keydown', onKey);
  };
  const onKey = (e) => { if (e.key === 'Escape') close(); };

  const footer = el('div', { class: 'modal-footer' });
  for (const action of actions) {
    footer.appendChild(
      el('button', {
        class: `btn ${action.class || 'btn-ghost'}`,
        type: 'button',
        onClick: () => action.onClick?.(close),
      }, action.label),
    );
  }

  const dialog = el('div', { class: `modal ${size}` },
    el('div', { class: 'modal-head' },
      el('h3', {}, title),
      el('button', { class: 'modal-x', type: 'button', onClick: close }, '✕'),
    ),
    el('div', { class: 'modal-body' }, content),
    actions.length ? footer : null,
  );

  overlay.appendChild(dialog);
  overlay.addEventListener('click', (e) => { if (e.target === overlay) close(); });
  document.addEventListener('keydown', onKey);
  document.body.appendChild(overlay);

  return { close, root: dialog };
}
