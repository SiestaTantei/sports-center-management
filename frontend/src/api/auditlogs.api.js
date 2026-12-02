import { request } from './client.js';

export const auditLogsApi = {
  list: (query) => request('/audit-logs', { query }),
};
