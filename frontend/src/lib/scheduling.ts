import type { ClassSession, UserResponse } from '../api/types';
import { parseBenefits } from './format';

/** Bỏ dấu tiếng Việt + về chữ thường để so khớp. */
export const fold = (s: string) =>
  s.normalize('NFD').replace(/[̀-ͯ]/g, '').replace(/đ/g, 'd').replace(/Đ/g, 'D').toLowerCase().trim();

/** Gợi ý mã lớp từ bộ môn + tên: "YOGA" + "Yoga sáng cơ bản" → "YOGA-SCB". */
export function suggestClassCode(sportCode: string | undefined, name: string) {
  const sport = (sportCode ?? '').toUpperCase().replace(/[^A-Z0-9]/g, '');
  const words = fold(name).split(/[^a-z0-9]+/).filter(Boolean)
    .filter((w) => w !== fold(sport)); // tên lớp thường lặp lại tên bộ môn
  const initials = words.map((w) => (/^\d+$/.test(w) ? w : w[0])).join('').toUpperCase().slice(0, 8);
  return [sport, initials].filter(Boolean).join('-').slice(0, 30);
}

export const coachSpecialties = (c: UserResponse) => parseBenefits(c.coachProfile?.specialties ?? '[]');

/** HLV có chuyên môn khớp với tên / mã bộ môn không. */
export function coachMatchesSport(c: UserResponse, sport?: { name: string; code: string }) {
  if (!sport) return false;
  const keys = [fold(sport.name), fold(sport.code)].filter(Boolean);
  return coachSpecialties(c).some((s) => {
    const f = fold(s);
    return keys.some((k) => f.includes(k) || k.includes(f));
  });
}

export const overlaps = (aStart: Date, aEnd: Date, bStart: Date, bEnd: Date) => aStart < bEnd && bStart < aEnd;

/** HLV / phòng nào đang bận trong khung giờ [start, end) — bỏ qua buổi đã huỷ và buổi đang sửa. */
export function busyIn(sessions: ClassSession[] | undefined, start: Date, end: Date, excludeSessionId?: number) {
  const coaches = new Map<number, ClassSession>();
  const rooms = new Map<number, ClassSession>();
  for (const s of sessions ?? []) {
    if (s.status === 'CANCELLED' || s.sessionId === excludeSessionId) continue;
    if (!overlaps(start, end, new Date(s.startTime), new Date(s.endTime))) continue;
    coaches.set(s.coachId, s);
    rooms.set(s.roomId, s);
  }
  return { coaches, rooms };
}

/** Thứ tự hiển thị chip: T2 … CN (giá trị theo Date.getDay: 0 = CN). */
export const WEEK_DAYS: { v: number; l: string }[] = [
  { v: 1, l: 'T2' }, { v: 2, l: 'T3' }, { v: 3, l: 'T4' }, { v: 4, l: 'T5' }, { v: 5, l: 'T6' }, { v: 6, l: 'T7' }, { v: 0, l: 'CN' },
];

export const DAY_PRESETS: { l: string; days: number[] }[] = [
  { l: 'T2 · T4 · T6', days: [1, 3, 5] },
  { l: 'T3 · T5 · T7', days: [2, 4, 6] },
  { l: 'T2 → T6', days: [1, 2, 3, 4, 5] },
  { l: 'Cuối tuần', days: [6, 0] },
];

/** "T2, T4, T6 - 18:00" (cùng định dạng dữ liệu mẫu) — dùng điền SchedulePattern của lớp. */
export const describePattern = (days: number[], time: string) =>
  `${WEEK_DAYS.filter((d) => days.includes(d.v)).map((d) => d.l).join(', ')} - ${time}`;

export const addMinutes = (d: Date, m: number) => new Date(d.getTime() + m * 60_000);

/** "2026-12-05" + "18:00" → Date giờ địa phương. */
export const atTime = (date: string, time: string) => {
  const [y, mo, d] = date.split('-').map(Number);
  const [h, mi] = time.split(':').map(Number);
  return new Date(y, mo - 1, d, h, mi);
};
