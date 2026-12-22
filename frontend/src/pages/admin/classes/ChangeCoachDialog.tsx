import { useEffect, useMemo, useState } from 'react';
import { useMutation, useQuery } from '@tanstack/react-query';
import { catalogApi } from '../../../api/endpoints';
import { errorMessage } from '../../../api/client';
import type { ClassSession } from '../../../api/types';
import { dmy, dow, hm, toDateOnly } from '../../../lib/format';
import { busyIn, coachSpecialties } from '../../../lib/scheduling';
import { Dialog, Empty, SkeletonRows, Spinner, useToast } from '../../../components/ui';
import { useCatalogRefs, useDaySessions, useInvalidateSchedule, useRankedCoaches } from './shared';

/**
 * Đổi HLV cho 1 buổi (VD HLV nghỉ đột xuất).
 * - HLV rảnh + đúng chuyên môn hiện đầu danh sách; HLV đang bận bị khoá, ghi rõ bận lớp nào.
 * - Tuỳ chọn áp dụng luôn cho mọi buổi sắp tới của lớp do HLV cũ dạy (HLV nghỉ dài ngày / nghỉ việc).
 */
export function ChangeCoachDialog({ session, onClose }: { session?: ClassSession; onClose: () => void }) {
  const toast = useToast();
  const invalidate = useInvalidateSchedule();
  const refs = useCatalogRefs();
  const [coachId, setCoachId] = useState<number>();
  const [applyAll, setApplyAll] = useState(false);

  useEffect(() => { setCoachId(undefined); setApplyAll(false); }, [session?.sessionId]);

  const day = session ? toDateOnly(new Date(session.startTime)) : undefined;
  const daySessions = useDaySessions(day);
  const busy = useMemo(
    () => (session ? busyIn(daySessions.data?.items, new Date(session.startTime), new Date(session.endTime), session.sessionId) : undefined),
    [daySessions.data, session],
  );
  const sport = refs.sports.find((s) => s.sportId === session?.sportId);
  const ranked = useRankedCoaches(refs.coaches.filter((c) => c.userId !== session?.coachId), sport, busy?.coaches);

  // Các buổi sắp tới của cùng lớp, cùng HLV cũ.
  const upcoming = useQuery({
    queryKey: ['sessions', 'same-coach', session?.classId, session?.coachId, session?.startTime],
    queryFn: () => catalogApi.sessions({
      classId: session!.classId, coachId: session!.coachId, status: 'SCHEDULED', fromDate: session!.startTime, pageSize: 100,
    }),
    enabled: !!session,
  });
  const others = (upcoming.data?.items ?? []).filter((s) => s.sessionId !== session?.sessionId && s.startTime > session!.startTime);

  const m = useMutation({
    mutationFn: async () => {
      const targets = applyAll ? [session!, ...others] : [session!];
      const failed: { s: ClassSession; msg: string }[] = [];
      for (const s of targets) {
        try { await catalogApi.updateSession(s.sessionId, { coachId }); }
        catch (e) { failed.push({ s, msg: errorMessage(e) }); }
      }
      return { done: targets.length - failed.length, failed };
    },
    onSuccess: ({ done, failed }) => {
      const name = refs.coaches.find((c) => c.userId === coachId)?.fullName;
      if (failed.length === 0) toast(`Đã chuyển ${done} buổi sang HLV ${name}.`);
      else {
        // Gom theo lý do backend trả về (trùng lịch, buổi đã bắt đầu…) thay vì đoán.
        const byReason = new Map<string, ClassSession[]>();
        for (const { s, msg } of failed) byReason.set(msg, [...(byReason.get(msg) ?? []), s]);
        const detail = [...byReason.entries()].map(([msg, list]) =>
          `${list.slice(0, 4).map((s) => `${dow(s.startTime)} ${dmy(s.startTime).slice(0, 5)}`).join(', ')}${list.length > 4 ? '…' : ''}: ${msg}`,
        ).join(' · ');
        toast(`Đã chuyển ${done} buổi. ${failed.length} buổi không đổi được — ${detail}`, 'error');
      }
      invalidate();
      if (done > 0) onClose();
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  return (
    <Dialog open={!!session} onClose={onClose} title="Đổi huấn luyện viên"
      actions={<>
        <button type="button" className="btn btn-ghost" onClick={onClose}>Huỷ</button>
        <button type="button" className="btn btn-primary" disabled={!coachId || m.isPending} onClick={() => m.mutate()}>
          {m.isPending && <Spinner />} {applyAll && others.length ? `Đổi cho ${others.length + 1} buổi` : 'Đổi HLV'}
        </button>
      </>}>
      {session && (
        <>
          <div className="alert alert-info">
            <span>
              <strong>{session.className}</strong> · {dow(session.startTime)} {dmy(session.startTime)} {hm(session.startTime)}–{hm(session.endTime)} · {session.roomName}
              <br />HLV hiện tại: <strong>{session.coachName}</strong>{session.enrolledCount > 0 && ` · ${session.enrolledCount} học viên đã đặt`}
            </span>
          </div>

          {refs.loading || daySessions.isLoading ? <SkeletonRows rows={3} />
            : !ranked.length ? <Empty title="Không có HLV nào khác đang hoạt động" />
            : (
              <div className="stack" role="radiogroup" aria-label="Chọn HLV thay thế" style={{ ['--gap' as string]: '8px', maxHeight: 320, overflowY: 'auto' }}>
                {ranked.map(({ coach, match, busy: b }) => (
                  <button key={coach.userId} type="button" role="radio" aria-checked={coachId === coach.userId} disabled={!!b}
                    className="choice" aria-pressed={coachId === coach.userId} onClick={() => setCoachId(coach.userId)}
                    style={b ? { opacity: 0.55, cursor: 'not-allowed' } : undefined}>
                    <span className="row-between" style={{ width: '100%' }}>
                      <span className="strong">{coach.fullName}</span>
                      {b ? <span className="badge badge-danger">Bận · {b.className} {hm(b.startTime)}</span>
                        : match ? <span className="badge badge-success">Rảnh · đúng chuyên môn</span>
                        : <span className="badge badge-neutral">Rảnh</span>}
                    </span>
                    <span className="small muted">
                      {coachSpecialties(coach).join(', ') || 'Chưa ghi chuyên môn'}
                      {coach.coachProfile ? ` · ${coach.coachProfile.experienceYears} năm kinh nghiệm` : ''}
                    </span>
                  </button>
                ))}
              </div>
            )}

          {others.length > 0 && (
            <label className="row" style={{ ['--gap' as string]: '12px', cursor: 'pointer', flexWrap: 'nowrap' }}>
              <input type="checkbox" checked={applyAll} onChange={(e) => setApplyAll(e.target.checked)} style={{ width: 18, height: 18 }} />
              <span>
                Áp dụng cho cả <strong>{others.length} buổi sắp tới</strong> của lớp này do {session.coachName} dạy
                <span className="small muted"> (buổi nào không đổi được sẽ giữ nguyên và được báo lại kèm lý do)</span>
              </span>
            </label>
          )}
        </>
      )}
    </Dialog>
  );
}
