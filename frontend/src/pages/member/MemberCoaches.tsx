import { useQuery } from '@tanstack/react-query';
import { Award, UserRound } from 'lucide-react';
import { coachApi } from '../../api/endpoints';
import { Empty, ErrorBox, SkeletonRows } from '../../components/ui';

function listValues(value?: string | null) {
  if (!value) return [] as string[];
  try { const parsed: unknown = JSON.parse(value); return Array.isArray(parsed) ? parsed.filter((x): x is string => typeof x === 'string') : [value]; }
  catch { return value.split(',').map((x) => x.trim()).filter(Boolean); }
}

export default function MemberCoaches() {
  const coaches = useQuery({ queryKey: ['coach-directory'], queryFn: coachApi.directory });
  return <main className="page">
    <div className="page-head"><div><h1 className="page-title">Huấn luyện viên</h1><p className="page-sub">Hồ sơ, kinh nghiệm và chuyên môn của đội ngũ đang hoạt động.</p></div></div>
    {coaches.isLoading ? <SkeletonRows rows={4} /> : coaches.isError ? <ErrorBox error={coaches.error} onRetry={() => coaches.refetch()} />
      : !coaches.data?.length ? <Empty title="Chưa có hồ sơ huấn luyện viên" /> : <div className="grid-auto" style={{ ['--min' as string]: '300px' }}>
        {coaches.data.map((c) => <article className="card stack" key={c.userId}>
          <div className="row"><span className="avatar"><UserRound size={18} /></span><div><h2 className="card-title">{c.fullName}</h2><div className="small muted">Huấn luyện viên</div></div></div>
          {c.coachProfile?.bio && <p>{c.coachProfile.bio}</p>}
          {listValues(c.coachProfile?.specialties).length > 0 && <div><strong>Chuyên môn</strong><div className="row">{listValues(c.coachProfile?.specialties).map((s) => <span className="badge badge-info" key={s}>{s}</span>)}</div></div>}
          {c.coachProfile?.certifications && <div><strong><Award size={15} /> Chứng chỉ</strong><p className="small">{c.coachProfile.certifications}</p></div>}
          <div className="small muted">{c.coachProfile?.experienceYears ?? 0} năm kinh nghiệm</div>
        </article>)}
      </div>}
  </main>;
}
