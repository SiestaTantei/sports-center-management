import type { RoleCode } from '../api/types';

/** Đường dẫn hoá đơn theo khu vực của vai trò (giữ nguyên layout đang dùng). */
export function invoicePath(role: RoleCode | undefined, paymentId: number) {
  const base = role === 'MEMBER' ? '/app' : role === 'CENTER_MANAGER' ? '/admin' : '/desk';
  return `${base}/invoices/${paymentId}`;
}
