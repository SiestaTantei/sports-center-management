import { request } from './client.js';

export const usersApi = {
  // Profile của chính mình
  me: () => request('/users/me'),
  updateMe: (payload) => request('/users/me', { method: 'PUT', body: payload }),
  updateMemberProfile: (payload) =>
    request('/users/me/member-profile', { method: 'PUT', body: payload }),
  changePassword: (payload) =>
    request('/users/me/change-password', { method: 'POST', body: payload }),

  // Tự đăng ký member
  registerMember: (payload) =>
    request('/users/register', { method: 'POST', body: payload, auth: false }),

  // Quản lý (staff)
  list: (query) => request('/users', { query }),
  getById: (id) => request(`/users/${id}`),
  create: (payload) => request('/users', { method: 'POST', body: payload }),
  update: (id, payload) => request(`/users/${id}`, { method: 'PUT', body: payload }),
  deactivate: (id) => request(`/users/${id}`, { method: 'DELETE' }),
};
