import { request } from './client.js';

export const membershipsApi = {
  // Plans
  listPlans: () => request('/memberships/plans'),
  listPlansPaged: (query) => request('/memberships/plans/paged', { query }),
  getPlan: (id) => request(`/memberships/plans/${id}`),
  createPlan: (payload) => request('/memberships/plans', { method: 'POST', body: payload }),
  updatePlan: (id, payload) =>
    request(`/memberships/plans/${id}`, { method: 'PUT', body: payload }),

  // Subscriptions
  listSubscriptions: (query) => request('/memberships/subscriptions', { query }),
  getSubscription: (id) => request(`/memberships/subscriptions/${id}`),
  mySubscription: () => request('/memberships/my-subscription'),
  createSubscription: (payload) =>
    request('/memberships/subscriptions', { method: 'POST', body: payload }),
  subscribeSelf: (planId) =>
    request('/memberships/subscriptions/self', { method: 'POST', body: { planId } }),
  activateSubscription: (id) =>
    request(`/memberships/subscriptions/${id}/activate`, { method: 'POST' }),
  cancelSubscription: (id) =>
    request(`/memberships/subscriptions/${id}/cancel`, { method: 'POST' }),
};
