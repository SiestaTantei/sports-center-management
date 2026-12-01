import { request } from './client.js';

export const authApi = {
  login: (payload) =>
    request('/auth/login', { method: 'POST', body: payload, auth: false }),

  register: (payload) =>
    request('/auth/register', { method: 'POST', body: payload, auth: false }),

  google: (payload) =>
    request('/auth/google', { method: 'POST', body: payload, auth: false }),

  refresh: (refreshToken) =>
    request('/auth/refresh', { method: 'POST', body: { refreshToken }, auth: false }),

  logout: (refreshToken) =>
    request('/auth/logout', { method: 'POST', body: { refreshToken } }),
};
