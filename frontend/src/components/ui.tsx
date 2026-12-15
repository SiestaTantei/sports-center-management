import { createContext, useCallback, useContext, useEffect, useRef, useState, type ReactNode } from 'react';
import { AlertCircle, CheckCircle2, Inbox, X } from 'lucide-react';
import { errorMessage } from '../api/client';

/* ── Brand ─────────────────────────────────────────────────────────────── */
export function BrandMark({ dark = false, size = 32 }: { dark?: boolean; size?: number }) {
  return (
    <span className={`brand-mark${dark ? ' dark' : ''}`} style={{ width: size, height: size }} aria-hidden="true">
      <svg width={size / 2} height={size / 2} viewBox="0 0 24 24" fill="none"
        stroke={dark ? 'var(--lime)' : 'var(--forest)'} strokeWidth="2.8" strokeLinecap="round" strokeLinejoin="round">
        <path d="M4 20V4l16 16V4" />
      </svg>
    </span>
  );
}

/* ── Badge ─────────────────────────────────────────────────────────────── */
export function Badge({ tone, children }: { tone: string; children: ReactNode }) {
  return <span className={`badge badge-${tone}`}>{children}</span>;
}
export function StatusBadge({ map, value }: { map: Record<string, [string, string]>; value: string }) {
  const [label, tone] = map[value] ?? [value, 'neutral'];
  return <Badge tone={tone}>{label}</Badge>;
}

/* ── Loading / empty / error ───────────────────────────────────────────── */
export function Skeleton({ h = 18, w = '100%' }: { h?: number; w?: number | string }) {
  return <div className="skeleton" style={{ height: h, width: w }} />;
}
export function SkeletonRows({ rows = 4 }: { rows?: number }) {
  return (
    <div className="stack" style={{ ['--gap' as string]: '12px' }} aria-busy="true" aria-label="Đang tải">
      {Array.from({ length: rows }, (_, i) => <Skeleton key={i} h={44} />)}
    </div>
  );
}
export function Empty({ title, children, icon }: { title: string; children?: ReactNode; icon?: ReactNode }) {
  return (
    <div className="empty">
      {icon ?? <Inbox size={36} aria-hidden="true" />}
      <strong style={{ color: 'var(--ink)' }}>{title}</strong>
      {children}
    </div>
  );
}
export function ErrorBox({ error, onRetry }: { error: unknown; onRetry?: () => void }) {
  return (
    <div className="alert alert-danger" role="alert">
      <AlertCircle size={18} aria-hidden="true" style={{ flex: 'none', marginTop: 1 }} />
      <span style={{ flex: 1 }}>{errorMessage(error)}</span>
      {onRetry && <button type="button" className="btn btn-sm btn-ghost" onClick={onRetry}>Thử lại</button>}
    </div>
  );
}
export function Spinner({ label = 'Đang xử lý' }: { label?: string }) {
  return <span className="spinner" role="status" aria-label={label} />;
}

/* ── Toast ─────────────────────────────────────────────────────────────── */
type ToastItem = { id: number; text: string; kind: 'ok' | 'error' };
const ToastCtx = createContext<(text: string, kind?: 'ok' | 'error') => void>(() => {});
export const useToast = () => useContext(ToastCtx);

export function ToastProvider({ children }: { children: ReactNode }) {
  const [items, setItems] = useState<ToastItem[]>([]);
  const push = useCallback((text: string, kind: 'ok' | 'error' = 'ok') => {
    const id = Date.now() + Math.random();
    setItems((xs) => [...xs, { id, text, kind }]);
    setTimeout(() => setItems((xs) => xs.filter((x) => x.id !== id)), kind === 'error' ? 6000 : 3500);
  }, []);
  return (
    <ToastCtx.Provider value={push}>
      {children}
      <div className="toasts" role="status" aria-live="polite">
        {items.map((t) => (
          <div key={t.id} className={`toast${t.kind === 'error' ? ' error' : ''}`}>
            {t.kind === 'error' ? <AlertCircle size={18} aria-hidden="true" /> : <CheckCircle2 size={18} aria-hidden="true" />}
            <span>{t.text}</span>
            <button type="button" aria-label="Đóng thông báo" onClick={() => setItems((xs) => xs.filter((x) => x.id !== t.id))}>
              <X size={16} />
            </button>
          </div>
        ))}
      </div>
    </ToastCtx.Provider>
  );
}

/* ── Dialog (native <dialog>: có sẵn focus trap + Esc) ─────────────────── */
export function Dialog({ open, onClose, title, children, actions, wide = false }: {
  open: boolean; onClose: () => void; title: string; children: ReactNode; actions?: ReactNode; wide?: boolean;
}) {
  const ref = useRef<HTMLDialogElement>(null);
  useEffect(() => {
    const d = ref.current;
    if (!d) return;
    if (open && !d.open) d.showModal();
    if (!open && d.open) d.close();
  }, [open]);
  return (
    <dialog ref={ref} className={`dialog${wide ? ' dialog-wide' : ''}`} onClose={onClose} aria-labelledby="dlg-title"
      onClick={(e) => { if (e.target === ref.current) onClose(); }}>
      <div className="dialog-head">
        <h2 id="dlg-title" className="card-title">{title}</h2>
        <button type="button" className="icon-btn" aria-label="Đóng" onClick={onClose}><X size={18} /></button>
      </div>
      <div className="dialog-body">
        {children}
        {actions && <div className="dialog-actions">{actions}</div>}
      </div>
    </dialog>
  );
}

/* ── Copy to clipboard ─────────────────────────────────────────────────── */
export function useCopy() {
  const toast = useToast();
  return useCallback(async (text: string, label = 'Đã sao chép') => {
    try {
      await navigator.clipboard.writeText(text);
      toast(`${label}: ${text}`);
    } catch {
      toast('Trình duyệt không cho phép sao chép, vui lòng chép tay.', 'error');
    }
  }, [toast]);
}

/* ── Debounce ──────────────────────────────────────────────────────────── */
export function useDebounced<T>(value: T, ms = 300) {
  const [v, setV] = useState(value);
  useEffect(() => { const t = setTimeout(() => setV(value), ms); return () => clearTimeout(t); }, [value, ms]);
  return v;
}

/* ── Đếm ngược tới một thời điểm ───────────────────────────────────────── */
export function useCountdown(until: string | undefined) {
  const [now, setNow] = useState(() => Date.now());
  useEffect(() => {
    if (!until) return;
    const t = setInterval(() => setNow(Date.now()), 1000);
    return () => clearInterval(t);
  }, [until]);
  if (!until) return { left: 0, text: '' };
  const left = Math.max(0, new Date(until).getTime() - now);
  const s = Math.floor(left / 1000);
  const h = Math.floor(s / 3600);
  const m = Math.floor((s % 3600) / 60);
  const sec = s % 60;
  const text = h > 0 ? `${h} giờ ${String(m).padStart(2, '0')} phút` : `${String(m).padStart(2, '0')}:${String(sec).padStart(2, '0')}`;
  return { left, text };
}
