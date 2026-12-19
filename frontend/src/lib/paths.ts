import type { RoleCode } from '../api/types';

/** Trang lịch học của hội viên — link mặc định cho thông báo "Lịch thay đổi". */
export const MEMBER_SCHEDULE_PATH = '/app/schedule';

/**
 * Link của thông báo khi đổi loại: chọn "Lịch thay đổi" mà ô còn trống ⇒ điền trang lịch;
 * rời khỏi loại đó mà ô vẫn là link tự điền ⇒ xoá đi. Link người gửi tự gõ thì giữ nguyên.
 */
export function relatedUrlForType(type: string, current: string, allowAuto = true): string {
  if (type === 'SCHEDULE_CHANGE') return allowAuto && !current.trim() ? MEMBER_SCHEDULE_PATH : current;
  return current.trim() === MEMBER_SCHEDULE_PATH ? '' : current;
}

/** Đường dẫn hoá đơn theo khu vực của vai trò (giữ nguyên layout đang dùng). */
export function invoicePath(role: RoleCode | undefined, paymentId: number) {
  const base = role === 'MEMBER' ? '/app' : role === 'CENTER_MANAGER' ? '/admin' : '/desk';
  return `${base}/invoices/${paymentId}`;
}
