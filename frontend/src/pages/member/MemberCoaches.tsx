import { useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { Award, CalendarDays, UserRound } from 'lucide-react';
import { catalogApi, coachApi } from '../../api/endpoints';
import type { UserResponse } from '../../api/types';
import { ErrorBox, Skeleton } from '../../components/ui';
import { Avatar, EmptyState, PageHeader, SportIcon, sportKey, sportShort, type SportKey } from '../../components/kit';

function listValues(value?: string | null) {
  if (!value) return [] as string[];
  try { const parsed: unknown = JSON.parse(value); return Array.isArray(parsed) ? parsed.filter((x): x is string => typeof x === 'string') : [value]; }
  catch { return value.split(',').map((x) => x.trim()).filter(Boolean); }
}

/** Các môn (theo khoá màu) mà HLV có chuyên môn — suy ra từ chuỗi chuyên môn. */
const coachSports = (c: UserResponse) => new Set<SportKey>(listValues(c.coachProfile?.specialties).map(sportKey).filter((k) => k !== 'other'));

export default function MemberCoaches() {
  const coaches = useQuery({ queryKey: ['coach-directory'], queryFn: coachApi.directory });
  const sports = useQuery({ queryKey: ['sports'], queryFn: catalogApi.sports, staleTime: 10 * 60_000 });
  const [sport, setSport] = useState<SportKey | 'all'>('all');

  const list = useMemo(() => (coaches.data ?? [])
    .filter((c) => sport === 'all' || coachSports(c).has(sport)), [coaches.data, sport]);
  const sportOptions = useMemo(() => (sports.data ?? []).map((s) => ({ key: sportKey(s.name), name: s.name }))
    .filter((s, i, arr) => s.key !== 'other' && arr.findIndex((x) => x.key === s.key) === i), [sports.data]);

  return (
    <main className="page">
      <PageHeader title="Huấn luyện viên" description="Đội ngũ đang giảng dạy — xem chuyên môn và lịch dạy của từng người." />

      {sportOptions.length > 0 && (
        <div className="sport-chips" role="group" aria-label="Lọc theo môn">
          <button type="button" className="chip" aria-pressed={sport === 'all'} onClick={() => setSport('all')}>Tất cả</button>
          {sportOptions.map((s) => (
            <button key={s.key} type="button" className={`chip chip-sport sp-${s.key}`} aria-pressed={sport === s.key} onClick={() => setSport(s.key)}>
              <SportIcon name={s.name} /> {sportShort(s.name)}
            </button>
          ))}
        </div>
      )}

      {coaches.isLoading ? <div className="coach-grid">{Array.from({ length: 3 }, (_, i) => <Skeleton key={i} h={260} />)}</div>
        : coaches.isError ? <ErrorBox error={coaches.error} onRetry={() => coaches.refetch()} />
        : !list.length ? (
          <div className="card"><EmptyState icon={UserRound} title={sport === 'all' ? 'Chưa có hồ sơ huấn luyện viên' : 'Chưa có HLV cho môn này'}
            action={sport !== 'all' ? <button type="button" className="btn btn-secondary btn-sm" onClick={() => setSport('all')}>Xem tất cả HLV</button> : undefined} /></div>
        )
        : <div className="coach-grid">{list.map((c) => <CoachCard key={c.userId} c={c} />)}</div>}
    </main>
  );
}

function CoachCard({ c }: { c: UserResponse }) {
  const specs = listValues(c.coachProfile?.specialties);
  const years = c.coachProfile?.experienceYears ?? 0;
  return (
    <article className="card coach-card">
      <header className="cc-head">
        <Avatar name={c.fullName} src={c.avatarUrl} size={60} />
        <div className="cc-name">
          <h2 className="card-title">{c.fullName}</h2>
          <span>{specs[0] ?? 'Huấn luyện viên'}</span>
          {years > 0 && <span className="badge badge-neutral cc-exp">{years} năm kinh nghiệm</span>}
        </div>
      </header>

      <p className={`cc-bio${c.coachProfile?.bio ? '' : ' cc-bio-none'}`}>{c.coachProfile?.bio || 'HLV chưa cập nhật giới thiệu.'}</p>

      <div className="cc-specs" aria-label="Chuyên môn">
        {specs.length ? specs.slice(0, 4).map((s) => <span key={s} className={`sport-tag sp-${sportKey(s)}`}>{s}</span>)
          : <span className="muted small">Chưa cập nhật chuyên môn</span>}
      </div>

      <div className="cc-cert">
        <Award size={15} aria-hidden="true" />
        <span>{c.coachProfile?.certifications || 'Chưa cập nhật chứng chỉ'}</span>
      </div>

      <footer className="cc-foot">
        <Link to={`/app/schedule?coach=${c.userId}`} className="btn btn-secondary btn-sm">
          <CalendarDays size={16} aria-hidden="true" /> Xem lịch dạy
        </Link>
      </footer>
    </article>
  );
}
