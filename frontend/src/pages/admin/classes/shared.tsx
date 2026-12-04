import { useMemo } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { catalogApi, usersApi } from '../../../api/endpoints';
import type { ClassSession, Sport, UserResponse } from '../../../api/types';
import { coachMatchesSport, coachSpecialties } from '../../../lib/scheduling';
import { hm } from '../../../lib/format';

/** Danh mục dùng chung khi xếp lớp: bộ môn, phòng ACTIVE, HLV ACTIVE. Cache lâu vì ít đổi. */
export function useCatalogRefs() {
  const sports = useQuery({ queryKey: ['sports'], queryFn: catalogApi.sports, staleTime: 10 * 60_000 });
  const rooms = useQuery({ queryKey: ['rooms', 'ACTIVE'], queryFn: () => catalogApi.rooms('ACTIVE'), staleTime: 5 * 60_000 });
  const coaches = useQuery({
    queryKey: ['users', 'COACH', 'active-all'],
    queryFn: () => usersApi.list({ roleCode: 'COACH', status: 'ACTIVE', pageSize: 100 }),
    staleTime: 5 * 60_000,
  });
  return {
    sports: sports.data?.filter((s) => s.isActive) ?? [],
    rooms: rooms.data ?? [],
    coaches: coaches.data?.items ?? [],
    loading: sports.isLoading || rooms.isLoading || coaches.isLoading,
  };
}

export type RankedCoach = { coach: UserResponse; match: boolean; busy?: ClassSession };

/** Sắp HLV: rảnh + đúng chuyên môn → rảnh → bận. */
export function useRankedCoaches(coaches: UserResponse[], sport?: Sport, busy?: Map<number, ClassSession>) {
  return useMemo<RankedCoach[]>(() => coaches
    .map((c) => ({ coach: c, match: coachMatchesSport(c, sport), busy: busy?.get(c.userId) }))
    .sort((a, b) => Number(!!a.busy) - Number(!!b.busy) || Number(b.match) - Number(a.match)
      || a.coach.fullName.localeCompare(b.coach.fullName, 'vi')),
  [coaches, sport, busy]);
}

export const coachOptionLabel = ({ coach, match, busy }: RankedCoach) => {
  const parts = [coach.fullName];
  if (match) parts.push('★ đúng chuyên môn');
  else if (coachSpecialties(coach).length) parts.push(coachSpecialties(coach).slice(0, 2).join(', '));
  if (busy) parts.push(`bận ${hm(busy.startTime)}–${hm(busy.endTime)}`);
  return parts.join(' · ');
};

/** Buổi học trong 1 ngày (giờ địa phương) — dùng để biết ai / phòng nào đang bận. */
export function useDaySessions(date?: string) {
  return useQuery({
    queryKey: ['sessions', 'day', date],
    queryFn: () => {
      const [y, m, d] = date!.split('-').map(Number);
      const from = new Date(y, m - 1, d);
      const to = new Date(y, m - 1, d + 1);
      return catalogApi.sessions({ fromDate: from.toISOString(), toDate: to.toISOString(), pageSize: 100 });
    },
    enabled: !!date,
    staleTime: 30_000,
  });
}

export function useInvalidateSchedule() {
  const qc = useQueryClient();
  return () => {
    qc.invalidateQueries({ queryKey: ['sessions'] });
    qc.invalidateQueries({ queryKey: ['classes'] });
  };
}
