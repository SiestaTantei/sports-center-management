import { useSyncExternalStore } from 'react';
import type { AuthResponse, RoleCode } from '../api/types';

const KEY = 'nexus.auth';

function read(): AuthResponse | null {
  try {
    const raw = localStorage.getItem(KEY);
    return raw ? (JSON.parse(raw) as AuthResponse) : null;
  } catch {
    return null;
  }
}

let state: AuthResponse | null = read();
const listeners = new Set<() => void>();
const emit = () => listeners.forEach((l) => l());

export const authStore = {
  get: () => state,
  set(next: AuthResponse) {
    state = next;
    try { localStorage.setItem(KEY, JSON.stringify(next)); } catch { /* private mode */ }
    emit();
  },
  clear() {
    if (!state) return;
    state = null;
    try { localStorage.removeItem(KEY); } catch { /* ignore */ }
    emit();
  },
  subscribe(l: () => void) {
    listeners.add(l);
    return () => listeners.delete(l);
  },
};

// Đồng bộ đăng xuất giữa các tab.
window.addEventListener('storage', (e) => {
  if (e.key === KEY) { state = read(); emit(); }
});

export function useAuth() {
  return useSyncExternalStore(authStore.subscribe, authStore.get);
}

/** Trang chủ theo vai trò — đăng nhập xong vào thẳng nơi làm việc. */
export function homeFor(role: RoleCode | undefined) {
  switch (role) {
    case 'ADMIN': return '/system';
    case 'CENTER_MANAGER': return '/admin';
    case 'RECEPTIONIST': return '/desk';
    case 'COACH': return '/coach';
    case 'MEMBER': return '/app';
    default: return '/login';
  }
}
