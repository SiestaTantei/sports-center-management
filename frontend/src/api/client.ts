import type { ApiEnvelope, AuthResponse } from './types';
import { authStore } from '../auth/authStore';

/** Base API: dev dùng proxy '/api/v1'; deploy static khai báo VITE_API_BASE_URL (vd: https://api.example.com/api/v1). */
const BASE = (import.meta.env.VITE_API_BASE_URL ?? '/api/v1').replace(/\/+$/, '');

/** HLV còn buổi dạy sắp tới khi khoá / vô hiệu hoá — gửi lại với confirmUpcomingSessions để xác nhận. */
export const COACH_UPCOMING_SESSIONS = 'COACH_UPCOMING_SESSIONS_CONFLICT';

export const isApiCode = (e: unknown, code: string) => e instanceof ApiError && e.code === code;

export class ApiError extends Error {
  constructor(message: string, public status: number, public code?: string | null) {
    super(message);
  }
}

type Query = Record<string, string | number | boolean | null | undefined>;

interface RequestOptions {
  method?: 'GET' | 'POST' | 'PUT' | 'PATCH' | 'DELETE';
  body?: unknown;
  query?: Query;
  auth?: boolean;
}

function buildUrl(path: string, query?: Query) {
  const qs = new URLSearchParams();
  Object.entries(query ?? {}).forEach(([k, v]) => {
    if (v !== undefined && v !== null && v !== '') qs.set(k, String(v));
  });
  const s = qs.toString();
  return `${BASE}${path}${s ? `?${s}` : ''}`;
}

/** Lấy thông báo lỗi tiếng Việt từ envelope hoặc ValidationProblemDetails. */
function extractError(json: any, status: number): ApiError {
  if (json?.errors && typeof json.errors === 'object') {
    const first = Object.values(json.errors).flat()[0];
    if (typeof first === 'string') return new ApiError(first, status, 'VALIDATION_ERROR');
  }
  const fallback =
    status === 401 ? 'Phiên đăng nhập đã hết hạn, vui lòng đăng nhập lại.'
    : status === 403 ? 'Bạn không có quyền thực hiện thao tác này.'
    : status >= 500 ? 'Máy chủ đang gặp sự cố, vui lòng thử lại sau.'
    : 'Yêu cầu không hợp lệ.';
  return new ApiError(json?.message || json?.title || fallback, status, json?.errorCode);
}

// Dùng chung 1 promise refresh ⇒ nhiều request 401 cùng lúc chỉ refresh 1 lần.
let refreshing: Promise<boolean> | null = null;

async function tryRefresh(): Promise<boolean> {
  const rt = authStore.get()?.refreshToken;
  if (!rt) return false;
  refreshing ??= (async () => {
    try {
      const res = await fetch(`${BASE}/auth/refresh`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ refreshToken: rt }),
      });
      if (!res.ok) return false;
      const json = (await res.json()) as ApiEnvelope<AuthResponse>;
      if (!json.data) return false;
      authStore.set(json.data);
      return true;
    } catch {
      return false;
    } finally {
      setTimeout(() => (refreshing = null), 0);
    }
  })();
  return refreshing;
}

/** Thời điểm hết hạn (ms) đọc từ JWT; không đọc được ⇒ null. */
function tokenExpiry(token: string): number | null {
  try {
    const payload = JSON.parse(atob(token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/')));
    return typeof payload.exp === 'number' ? payload.exp * 1000 : null;
  } catch {
    return null;
  }
}

/**
 * Access token còn hạn (tự refresh nếu còn < 30 giây) — cho kết nối SignalR,
 * vốn không đi qua api() nên không được tự refresh khi gặp 401.
 */
export async function freshAccessToken(): Promise<string | undefined> {
  const token = authStore.get()?.accessToken;
  if (!token) return undefined;
  const exp = tokenExpiry(token);
  if (exp != null && exp - Date.now() < 30_000) {
    if (!(await tryRefresh())) return undefined;
    return authStore.get()?.accessToken;
  }
  return token;
}

export async function api<T>(path: string, opts: RequestOptions = {}, retried = false): Promise<T> {
  const { method = 'GET', body, query, auth = true } = opts;
  const headers: Record<string, string> = { Accept: 'application/json' };
  if (body !== undefined) headers['Content-Type'] = 'application/json';
  const token = authStore.get()?.accessToken;
  if (auth && token) headers.Authorization = `Bearer ${token}`;

  let res: Response;
  try {
    res = await fetch(buildUrl(path, query), {
      method,
      headers,
      body: body === undefined ? undefined : JSON.stringify(body),
    });
  } catch {
    throw new ApiError('Không kết nối được máy chủ. Kiểm tra API đã chạy chưa.', 0, 'NETWORK');
  }

  if (res.status === 401 && auth && !retried && (await tryRefresh())) {
    return api<T>(path, opts, true);
  }
  if (res.status === 401 && auth) authStore.clear();
  if (res.status === 204) return undefined as T;

  const json = await res.json().catch(() => null);
  if (!res.ok || json?.success === false) throw extractError(json, res.status);
  return (json?.data ?? json) as T;
}

export const errorMessage = (e: unknown) =>
  e instanceof ApiError ? e.message : e instanceof Error ? e.message : 'Đã có lỗi xảy ra.';
