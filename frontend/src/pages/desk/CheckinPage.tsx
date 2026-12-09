import { useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertTriangle, CheckCircle2, LogOut, QrCode, Search, ShieldAlert, Unlock, X } from 'lucide-react';
import { checkinsApi, membershipApi } from '../../api/endpoints';
import { errorMessage } from '../../api/client';
import type { UserResponse } from '../../api/types';
import { dmy, hm, initials, subscriptionStatus } from '../../lib/format';
import { MemberAutocomplete } from '../../components/MemberAutocomplete';
import { Empty, ErrorBox, SkeletonRows, Spinner, StatusBadge, useDebounced, useToast } from '../../components/ui';

export default function CheckinPage() {
  const qc = useQueryClient();
  const toast = useToast();
  const searchRef = useRef<HTMLInputElement>(null);

  const [selectedUser, setSelectedUser] = useState<UserResponse>();
  const [selectedBookingId, setSelectedBookingId] = useState<number | undefined>();
  const [note, setNote] = useState('');
  const [todayFilter, setTodayFilter] = useState('');
  const debouncedFilter = useDebounced(todayFilter.trim(), 250);

  const lookupKey = selectedUser
    ? (selectedUser.memberProfile?.memberCode || String(selectedUser.userId))
    : undefined;

  const lookup = useQuery({
    queryKey: ['checkin-lookup', selectedUser?.userId],
    queryFn: () => checkinsApi.lookup(lookupKey!),
    enabled: !!lookupKey,
  });

  const directScan = useMutation({
    mutationFn: (rawIdentifier: string) => checkinsApi.lookup(rawIdentifier),
    onSuccess: (res) => {
      setSelectedUser(res.member);
      setSelectedBookingId(undefined);
      qc.setQueryData(['checkin-lookup', res.member.userId], res);
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const todayList = useQuery({
    queryKey: ['checkins-today', debouncedFilter],
    queryFn: () => checkinsApi.today({ keyword: debouncedFilter || undefined, pageSize: 40 }),
    refetchInterval: 20_000,
  });

  const clearSelection = () => {
    setSelectedUser(undefined);
    setSelectedBookingId(undefined);
    setNote('');
    setTimeout(() => searchRef.current?.focus(), 50);
  };

  const doCheckin = useMutation({
    mutationFn: () => checkinsApi.create({
      memberId: selectedUser!.userId,
      classBookingId: selectedBookingId,
      note: note.trim() || undefined,
    }),
    onSuccess: (res) => {
      toast(
        res.warningMessage
          ? `Đã check-in ${res.memberName} (${res.warningMessage})`
          : `Check-in thành công: ${res.memberName}`,
      );
      qc.invalidateQueries({ queryKey: ['checkins-today'] });
      qc.invalidateQueries({ queryKey: ['checkin-lookup'] });
      qc.invalidateQueries({ queryKey: ['bookings'] });
      clearSelection();
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const doUnfreeze = useMutation({
    mutationFn: (subscriptionId: number) => membershipApi.unfreeze(subscriptionId),
    onSuccess: () => {
      toast('Đã mở lại gói tập bảo lưu. Có thể thực hiện check-in ngay!');
      qc.invalidateQueries({ queryKey: ['checkin-lookup'] });
      qc.invalidateQueries({ queryKey: ['member-subs'] });
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const doCheckout = useMutation({
    mutationFn: (id: number) => checkinsApi.checkout(id),
    onSuccess: (r) => {
      toast(`Đã ghi nhận giờ ra về cho ${r.memberName}`);
      qc.invalidateQueries({ queryKey: ['checkins-today'] });
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const info = lookup.data;
  const sub = info?.currentSubscription;

  return (
    <main className="page">
      <div className="page-head">
        <div>
          <h1 className="page-title">Điểm danh Check-in</h1>
          <p className="page-sub">Quét mã hội viên hoặc gõ SĐT/tên để kiểm tra hạn gói tự động và điểm danh vào trung tâm.</p>
        </div>
        <div className="row" style={{ ['--gap' as string]: '12px' }}>
          <span className="badge badge-lime">Hôm nay: {todayList.data?.totalToday ?? 0} lượt</span>
          {(todayList.data?.warningCount ?? 0) > 0 && (
            <span className="badge badge-warn">Sắp hết hạn: {todayList.data?.warningCount}</span>
          )}
        </div>
      </div>

      <div className="split">
        {/* CỘT TRÁI: QUÉT & XÁC THỰC NHANH */}
        <section className="main card stack" style={{ ['--gap' as string]: '24px' }} aria-label="Điểm danh hội viên">
          <div className="field">
            <span className="label"><QrCode size={15} style={{ verticalAlign: -2, marginRight: 8 }} />1. Tìm / Quét mã hội viên</span>
            {!selectedUser ? (
              <MemberAutocomplete
                inputRef={searchRef}
                autoFocus
                onPick={(u) => {
                  setSelectedUser(u);
                  setSelectedBookingId(undefined);
                }}
                onSubmitRaw={(raw) => directScan.mutate(raw)}
              />
            ) : (
              <div className="row" style={{ padding: '12px 16px', borderRadius: 12, background: 'var(--surface-2)', ['--gap' as string]: '12px', flexWrap: 'nowrap' }}>
                <span className="avatar avatar-soft">{initials(selectedUser.fullName)}</span>
                <div style={{ flex: 1, minWidth: 0 }}>
                  <div className="strong">
                    {selectedUser.fullName}
                    {selectedUser.memberProfile?.memberCode && (
                      <span className="mono muted small" style={{ marginLeft: 8 }}>#{selectedUser.memberProfile.memberCode}</span>
                    )}
                  </div>
                  <div className="small muted">{selectedUser.phone}{selectedUser.email ? ` · ${selectedUser.email}` : ''}</div>
                </div>
                <button type="button" className="icon-btn" aria-label="Chọn hội viên khác" onClick={clearSelection}>
                  <X size={18} />
                </button>
              </div>
            )}
          </div>

          {(directScan.isPending || (selectedUser && lookup.isLoading)) && <SkeletonRows rows={3} />}
          {selectedUser && lookup.isError && <ErrorBox error={lookup.error} onRetry={() => lookup.refetch()} />}

          {info && (
            <>
              {/* KẾT QUẢ KIỂM ĐỊNH GÓI TẬP TỰ ĐỘNG */}
              <div
                className={`alert ${
                  info.evaluationStatus === 'ALLOWED'
                    ? 'alert-info'
                    : info.evaluationStatus === 'WARNING'
                      ? 'alert-warn'
                      : 'alert-danger'
                }`}
                style={{ alignItems: 'flex-start' }}
              >
                {info.evaluationStatus === 'ALLOWED' && <CheckCircle2 size={20} style={{ flex: 'none', marginTop: 2 }} />}
                {info.evaluationStatus === 'WARNING' && <AlertTriangle size={20} style={{ flex: 'none', marginTop: 2 }} />}
                {info.evaluationStatus === 'DENIED' && <ShieldAlert size={20} style={{ flex: 'none', marginTop: 2 }} />}
                <div className="stack" style={{ flex: 1, ['--gap' as string]: '8px' }}>
                  <div className="strong">{info.evaluationMessage}</div>
                  {sub && (
                    <div className="row small" style={{ ['--gap' as string]: '12px' }}>
                      <StatusBadge map={subscriptionStatus} value={sub.status} />
                      <span>Gói: <strong>{sub.planName}</strong></span>
                      <span>Hạn: <strong>{dmy(sub.startDate)} – {dmy(sub.endDate)}</strong></span>
                      <span>
                        Buổi còn lại:{' '}
                        <strong>{sub.remainingClasses == null ? 'Không giới hạn' : `${sub.remainingClasses} buổi`}</strong>
                      </span>
                    </div>
                  )}
                  {!info.canCheckin && (
                    <div className="row" style={{ ['--gap' as string]: '8px', marginTop: 4 }}>
                      {sub?.status === 'FROZEN' && (
                        <button
                          type="button"
                          className="btn btn-sm btn-primary"
                          disabled={doUnfreeze.isPending}
                          onClick={() => doUnfreeze.mutate(sub.subscriptionId)}
                        >
                          {doUnfreeze.isPending ? <Spinner /> : <Unlock size={15} />} Mở bảo lưu gói ngay
                        </button>
                      )}
                      <Link to="/desk" state={{ member: info.member }} className="btn btn-sm btn-outline">
                        Sang quầy Thu tiền / Gia hạn gói
                      </Link>
                    </div>
                  )}
                </div>
              </div>

              {/* CÁC LỚP HỌC ĐÃ ĐẶT HÔM NAY (NẾU CÓ) */}
              {info.todayBookings.length > 0 && (
                <div className="field">
                  <span className="label">2. Điểm danh kèm buổi học đã đặt hôm nay (tuỳ chọn)</span>
                  <div className="stack" style={{ ['--gap' as string]: '8px' }}>
                    {info.todayBookings.map((b) => {
                      const attended = b.status === 'ATTENDED';
                      const noShow = b.status === 'NO_SHOW';
                      const locked = attended || noShow;
                      const checked = selectedBookingId === b.bookingId;
                      return (
                        <label
                          key={b.bookingId}
                          className="row-between"
                          style={{
                            padding: '12px 16px',
                            borderRadius: 10,
                            border: checked ? '2px solid var(--primary)' : '1px solid var(--line)',
                            background: checked ? 'var(--primary-soft)' : undefined,
                            cursor: locked ? 'default' : 'pointer',
                            opacity: noShow ? 0.7 : 1,
                          }}
                        >
                          <div className="row" style={{ ['--gap' as string]: '12px' }}>
                            <input
                              type="checkbox"
                              disabled={locked}
                              checked={attended || checked}
                              onChange={() => setSelectedBookingId(checked ? undefined : b.bookingId)}
                            />
                            <div>
                              <div className="strong">{b.className} · {hm(b.startTime)} – {hm(b.endTime)}</div>
                              <div className="small muted">{b.roomName} · HLV {b.coachName}</div>
                            </div>
                          </div>
                          {attended
                            ? <span className="badge badge-success">Đã vào lớp</span>
                            : noShow
                              ? <span className="badge badge-danger">Đã đánh vắng</span>
                              : <span className="badge badge-info">Đã đặt chỗ</span>}
                        </label>
                      );
                    })}
                  </div>
                </div>
              )}

              <div className="field">
                <label className="label" htmlFor="checkin-note">Ghi chú quầy (không bắt buộc)</label>
                <input
                  id="checkin-note"
                  className="input"
                  placeholder="VD: Mượn khăn tập, tủ đồ #12…"
                  value={note}
                  onChange={(e) => setNote(e.target.value)}
                />
              </div>

              <div className="row-between" style={{ padding: 16, borderRadius: 12, background: 'var(--forest)', color: '#f4f5f1' }}>
                <div>
                  <div className="small" style={{ color: 'var(--forest-muted)' }}>Trạng thái kiểm tra</div>
                  <div style={{ fontSize: 18, fontWeight: 700, color: info.canCheckin ? 'var(--lime)' : '#ffb4a9' }}>
                    {info.canCheckin ? 'Đủ điều kiện vào tập' : 'Bị chặn Check-in'}
                  </div>
                </div>
                <button
                  type="button"
                  className="btn btn-lime btn-lg"
                  disabled={!info.canCheckin || doCheckin.isPending}
                  onClick={() => doCheckin.mutate()}
                >
                  {doCheckin.isPending && <Spinner />} Xác nhận Check-in
                </button>
              </div>
            </>
          )}
        </section>

        {/* CỘT PHẢI: DANH SÁCH ĐÃ CHECK-IN TRONG NGÀY */}
        <aside className="side card stack" style={{ ['--gap' as string]: '16px' }} aria-labelledby="today-checkin-title">
          <div className="row-between">
            <h2 id="today-checkin-title" className="card-title">Đã check-in hôm nay</h2>
            <span className="small muted">{todayList.data ? dmy(todayList.data.date) : '—'}</span>
          </div>

          <div style={{ position: 'relative' }}>
            <Search size={16} aria-hidden="true" style={{ position: 'absolute', left: 12, top: 14, color: 'var(--muted)' }} />
            <input
              className="input"
              style={{ paddingLeft: 32 }}
              placeholder="Lọc tên / SĐT / mã HV…"
              value={todayFilter}
              onChange={(e) => setTodayFilter(e.target.value)}
            />
          </div>

          {todayList.isLoading ? <SkeletonRows rows={4} />
            : todayList.isError ? <ErrorBox error={todayList.error} onRetry={() => todayList.refetch()} />
            : !todayList.data?.checkins.items.length ? (
              <Empty title="Chưa có hội viên nào check-in hôm nay" />
            ) : (
              <div className="stack" style={{ ['--gap' as string]: '12px', maxHeight: 560, overflowY: 'auto' }}>
                {todayList.data.checkins.items.map((c) => (
                  <div
                    key={c.checkinId}
                    className="stack"
                    style={{ padding: 12, borderRadius: 12, border: '1px solid var(--line-soft)', ['--gap' as string]: '8px' }}
                  >
                    <div className="row-between" style={{ flexWrap: 'nowrap' }}>
                      <div style={{ minWidth: 0 }}>
                        <span className="strong">{c.memberName}</span>
                        {c.memberCode && <span className="mono muted small" style={{ marginLeft: 8 }}>#{c.memberCode}</span>}
                      </div>
                      <span className="mono small strong">{hm(c.checkedInAt)}</span>
                    </div>
                    <div className="small muted">
                      {c.memberPhone}
                      {c.planName ? ` · ${c.planName}` : ''}
                      {c.className ? ` · Lớp: ${c.className}` : ''}
                    </div>
                    {c.warningMessage && (
                      <div className="small" style={{ color: 'var(--warn)', fontWeight: 700 }}>{c.warningMessage}</div>
                    )}
                    <div className="row-between">
                      <span className="small muted">
                        {c.checkedOutAt ? `Ra về lúc ${hm(c.checkedOutAt)}` : `Lễ tân: ${c.checkedInByName}`}
                      </span>
                      {!c.checkedOutAt && (
                        <button
                          type="button"
                          className="btn btn-sm btn-ghost"
                          disabled={doCheckout.isPending}
                          onClick={() => doCheckout.mutate(c.checkinId)}
                        >
                          <LogOut size={14} /> Ra về
                        </button>
                      )}
                    </div>
                  </div>
                ))}
              </div>
            )}
        </aside>
      </div>
    </main>
  );
}
