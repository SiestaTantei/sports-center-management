// HTTP client: gọi API, tự gắn Bearer token, bóc envelope ApiResponse,
// tự refresh token khi gặp 401 (một lần).
import {
  getAccessToken,
  getRefreshToken,
  updateTokens,
  clearSession,
} from '../auth/session.js';

const BASE = '/api/v1';

export class ApiError extends Error {
  constructor(status, code, message) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.code = code;
  }
}

let refreshing = null;

async function refreshTokens() {
  if (refreshing) return refreshing;
  const refreshToken = getRefreshToken();
  if (!refreshToken) return false;

  refreshing = (async () => {
    try {
      const res = await fetch(`${BASE}/auth/refresh`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ refreshToken }),
      });
      if (!res.ok) {
        clearSession();
        return false;
      }
      const json = await res.json();
      const data = json?.data ?? json;
      updateTokens({
        accessToken: data.accessToken,
        refreshToken: data.refreshToken,
        expiresAt: data.accessTokenExpiresAt,
      });
      return true;
    } catch {
      return false;
    } finally {
      refreshing = null;
    }
  })();

  return refreshing;
}

function buildQuery(query) {
  if (!query) return '';
  const params = new URLSearchParams();
  for (const [key, value] of Object.entries(query)) {
    if (value !== undefined && value !== null && value !== '') {
      params.append(key, value);
    }
  }
  const qs = params.toString();
  return qs ? `?${qs}` : '';
}

export async function request(path, options = {}) {
  const { method = 'GET', body, query, auth = true, retry = true } = options;
  const url = BASE + path + buildQuery(query);

  const headers = {};
  if (body !== undefined) headers['Content-Type'] = 'application/json';
  const token = getAccessToken();
  if (auth && token) headers.Authorization = `Bearer ${token}`;

  const res = await fetch(url, {
    method,
    headers,
    body: body !== undefined ? JSON.stringify(body) : undefined,
  });

  // 401 → thử refresh 1 lần rồi gọi lại
  if (res.status === 401 && auth && retry && !path.startsWith('/auth/')) {
    const ok = await refreshTokens();
    if (ok) return request(path, { ...options, retry: false });
  }

  if (res.status === 204) return null;

  let json = null;
  const text = await res.text();
  if (text) {
    try { json = JSON.parse(text); } catch { json = null; }
  }

  if (!res.ok) {
    const code = json?.errorCode || json?.title || `HTTP_${res.status}`;
    const message =
      json?.message || json?.detail || json?.title || res.statusText || 'Đã xảy ra lỗi';
    throw new ApiError(res.status, code, message);
  }

  // Bóc envelope { success, data, ... }
  if (json && typeof json === 'object' && 'data' in json) return json.data;
  return json;
}
