import type { MemberPackageSummary, Subscription } from '../api/types';
import { daysBetween, parseDateOnly } from './format';

/**
 * Gộp các gói đã thanh toán còn dùng được (đang dùng + kế tiếp) để hiển thị số CỘNG DỒN,
 * vẫn giữ riêng gói hiện tại vì buổi của nó hết hạn sớm hơn.
 * Trả về null khi chỉ có 1 gói ⇒ màn hình hiển thị như cũ.
 */
export interface PackageStack {
  /** Số gói còn dùng được. */
  count: number;
  /** "Test_01 ×2" (cùng gói) hoặc "Test_01 + 1 gói" (khác gói). */
  label: string;
  /** Ngày cuối cùng còn tập được (gói xếp cuối). */
  validUntil: string;
  /** Số ngày còn lại tới validUntil (tính cả hôm nay). */
  daysLeft: number;
  /** Tổng buổi còn lại mọi gói; null = có gói không giới hạn buổi. */
  totalLeft: number | null;
  /** Tổng buổi của mọi gói (kể cả buổi chuyển sang); null = có gói không giới hạn. */
  totalBought: number | null;
  current: Subscription;
  next: Subscription[];
}

export function packageStack(summary: MemberPackageSummary | undefined, now = new Date()): PackageStack | null {
  if (!summary?.validUntil) return null;
  const usable = summary.packages.filter((p) => p.state !== 'USED_UP');
  if (usable.length < 2) return null;

  const subs = usable.map((p) => p.subscription);
  const current = usable.find((p) => p.state === 'IN_USE' || p.state === 'FROZEN')?.subscription ?? subs[0];
  const next = usable.filter((p) => p.state === 'QUEUED').map((p) => p.subscription);
  const samePlan = subs.every((s) => s.planId === subs[0].planId);

  return {
    count: subs.length,
    label: samePlan ? `${subs[0].planName} ×${subs.length}` : `${current.planName} + ${subs.length - 1} gói`,
    validUntil: summary.validUntil,
    daysLeft: Math.max(0, daysBetween(now, parseDateOnly(summary.validUntil)) + 1),
    totalLeft: summary.hasUnlimited ? null : summary.totalRemainingClasses ?? 0,
    totalBought: summary.hasUnlimited
      ? null
      : subs.reduce((sum, s) => sum + (s.planMaxClasses ?? 0) + (s.carriedOverClasses ?? 0), 0),
    current,
    next,
  };
}

/** Gói hiện tại còn buổi mà sắp hết hạn (≤ 7 ngày) ⇒ nhắc dùng trước khi mất buổi. */
export function currentEndsSoon(stack: PackageStack, now = new Date()) {
  const left = stack.current.remainingClasses;
  return left != null && left > 0 && daysBetween(now, parseDateOnly(stack.current.endDate)) + 1 <= 7;
}
