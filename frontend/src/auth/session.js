// Lưu trữ phiên đăng nhập (token + user) trong localStorage.
const KEY = 'scms.session';

const listeners = new Set();

function notify() {
  for (const fn of listeners) {
    try { fn(getSession()); } catch { /* ignore */ }
  }
}

export function onAuthChange(fn) {
  listeners.add(fn);
  return () => listeners.delete(fn);
}

export function getSession() {
  try {
    return JSON.parse(localStorage.getItem(KEY)) || null;
  } catch {
    return null;
  }
}

export function setSession(session) {
  localStorage.setItem(KEY, JSON.stringify(session));
  notify();
}

export function clearSession() {
  localStorage.removeItem(KEY);
  notify();
}

export function getAccessToken() {
  return getSession()?.accessToken || null;
}

export function getRefreshToken() {
  return getSession()?.refreshToken || null;
}

export function getCurrentUser() {
  return getSession()?.user || null;
}

export function getRole() {
  return getCurrentUser()?.roleCode || null;
}

export function isAuthenticated() {
  return Boolean(getAccessToken());
}

// Cập nhật riêng token (sau khi refresh) mà giữ nguyên user.
export function updateTokens({ accessToken, refreshToken, expiresAt }) {
  const s = getSession();
  if (!s) return;
  setSession({ ...s, accessToken, refreshToken, expiresAt });
}

// Cập nhật thông tin user (sau khi sửa hồ sơ).
export function updateUser(patch) {
  const s = getSession();
  if (!s) return;
  setSession({ ...s, user: { ...s.user, ...patch } });
}
