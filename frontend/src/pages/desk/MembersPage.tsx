import { useEffect, useRef, useState, type FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CalendarPlus, PauseCircle, PlayCircle, Search, UserPlus, X } from 'lucide-react';
import { bookingsApi, membershipApi, usersApi } from '../../api/endpoints';
import { errorMessage } from '../../api/client';
import type { Subscription, SubscriptionStatus, UserResponse, UserStatus } from '../../api/types';
import { addDays, bookingStatus, dmy, hm, initials, subscriptionStatus, toDateOnly, userStatus } from '../../lib/format';

/** Khớp SubscriptionRules.MaxFreezeDays ở backend. */
const MAX_FREEZE_DAYS = 60;
import { Pager } from '../../components/Pager';
import { Dialog, Empty, ErrorBox, SkeletonRows, Spinner, StatusBadge, useDebounced, useToast } from '../../components/ui';
import { PageHeader } from '../../components/kit';

const GOALS: [string, string][] = [
  ['GENERAL_FITNESS', 'Tăng cường sức khoẻ'],
  ['WEIGHT_LOSS', 'Giảm cân / Đốt mỡ'],
  ['MUSCLE_GAIN', 'Tăng cơ'],
  ['ENDURANCE', 'Sức bền'],
  ['FLEXIBILITY', 'Dẻo dai / Yoga'],
  ['REHAB', 'Phục hồi chấn thương'],
];

export default function MembersPage() {
  const qc = useQueryClient();
  const toast = useToast();

  const [keyword, setKeyword] = useState('');
  const [page, setPage] = useState(1);
  const [status, setStatus] = useState<UserStatus | ''>('');
  const [goal, setGoal] = useState('');
  const [selected, setSelected] = useState<UserResponse>();
  const kw = useDebounced(keyword.trim(), 280);

  const [creating, setCreating] = useState(false);
  const [editing, setEditing] = useState<UserResponse>();

  const list = useQuery({
    queryKey: ['desk-members', kw, status, page],
    queryFn: () => usersApi.listMembers({ keyword: kw || undefined, status: status || undefined, page, pageSize: 15 }),
    placeholderData: (p) => p,
  });

  const items = (list.data?.items ?? []).filter((u) => !goal || u.memberProfile?.fitnessGoal === goal);

  return (
    <main className="page">
      <PageHeader
        title={<>Hội viên &amp; Gói tập</>}
        description="Tra cứu theo tên, SĐT, email hoặc mã thành viên · đăng ký mới tại quầy · kiểm tra & bảo lưu gói tập."
        actions={<button type="button" className="btn btn-primary" onClick={() => setCreating(true)}>
          <UserPlus size={18} aria-hidden="true" /> Đăng ký hội viên mới
        </button>}
      />

      <div className="split">
      <section className="main card stack" style={{ ['--gap' as string]: '16px' }} aria-label="Danh sách hội viên">
      <div className="row" style={{ flexWrap: 'wrap', ['--gap' as string]: '10px' }}>
        <div style={{ position: 'relative', flex: '1 1 240px' }}>
          <Search size={18} aria-hidden="true" style={{ position: 'absolute', left: 14, top: 14, color: 'var(--muted)' }} />
          <input
            className="input"
            style={{ paddingLeft: 42 }}
            placeholder="Tìm theo tên, SĐT, email hoặc mã HV (VD: MEM…)"
            value={keyword}
            onChange={(e) => { setKeyword(e.target.value); setPage(1); }}
          />
        </div>
        <select
          className="select"
          style={{ flex: '0 0 180px' }}
          aria-label="Lọc theo trạng thái tài khoản"
          value={status}
          onChange={(e) => { setStatus(e.target.value as UserStatus | ''); setPage(1); }}
        >
          <option value="">Tất cả trạng thái</option>
          <option value="ACTIVE">{userStatus.ACTIVE[0]}</option>
          <option value="INACTIVE">{userStatus.INACTIVE[0]}</option>
        </select>
        <select
          className="select"
          style={{ flex: '0 0 190px' }}
          aria-label="Lọc theo mục tiêu"
          value={goal}
          onChange={(e) => setGoal(e.target.value)}
        >
          <option value="">Tất cả mục tiêu</option>
          {GOALS.map(([k, l]) => <option key={k} value={k}>{l}</option>)}
        </select>
      </div>

      <section aria-label="Danh sách hội viên">
        {list.isLoading ? <div style={{ padding: 16 }}><SkeletonRows rows={5} /></div>
          : list.isError ? <div style={{ padding: 16 }}><ErrorBox error={list.error} onRetry={() => list.refetch()} /></div>
          : !items.length ? <Empty title="Không tìm thấy hội viên phù hợp" />
          : (
            <>
              <div className="table-wrap">
                <table className="table">
                  <thead>
                    <tr>
                      <th>Mã HV</th>
                      <th>Họ và tên</th>
                      <th>Liên hệ</th>
                      <th>Mục tiêu</th>
                      <th>Trạng thái TK</th>
                      <th className="right">Thao tác</th>
                    </tr>
                  </thead>
                  <tbody>
                    {items.map((u) => (
                      <tr
                        key={u.userId}
                        onClick={() => setSelected(u)}
                        style={{ cursor: 'pointer', background: selected?.userId === u.userId ? 'var(--primary-soft)' : undefined }}
                      >
                        <td className="mono strong">{u.memberProfile?.memberCode ?? `#${u.userId}`}</td>
                        <td>
                          <div className="row" style={{ ['--gap' as string]: '12px', flexWrap: 'nowrap' }}>
                            <span className="avatar avatar-soft" style={{ width: 32, height: 32, fontSize: 12 }}>{initials(u.fullName)}</span>
                            <div>
                              <div className="strong">{u.fullName}</div>
                              {u.dateOfBirth && <div className="small muted">NS: {dmy(u.dateOfBirth)}</div>}
                            </div>
                          </div>
                        </td>
                        <td>
                          <div>{u.phone}</div>
                          <div className="small muted">{u.email ?? '—'}</div>
                        </td>
                        <td>
                          <span className="small">
                            {GOALS.find(([k]) => k === u.memberProfile?.fitnessGoal)?.[1] ?? u.memberProfile?.fitnessGoal ?? '—'}
                          </span>
                        </td>
                        <td>
                          <StatusBadge map={userStatus} value={u.status} />
                        </td>
                        <td className="right">
                          <button type="button" className="btn btn-sm btn-outline" onClick={() => setEditing(u)}>
                            Chi tiết &amp; Gói tập
                          </button>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
              <div style={{ padding: '8px 16px 16px' }}>
                <Pager page={page} totalPages={list.data?.pagination.totalPages ?? 1} onPage={setPage} />
              </div>
            </>
          )}
      </section>
      </section>

      <aside className="side card stack" style={{ ['--gap' as string]: '14px' }} aria-label="Gói tập của hội viên">
        {selected ? (
          <>
            <div className="row-between">
              <div style={{ minWidth: 0 }}>
                <div className="strong">{selected.fullName}</div>
                <div className="small muted">{selected.memberProfile?.memberCode ?? `#${selected.userId}`} · {selected.phone}</div>
              </div>
              <button type="button" className="btn btn-sm btn-outline" onClick={() => setEditing(selected)}>Chi tiết</button>
            </div>
            <MemberPlansPanel member={selected} />
          </>
        ) : (
          <Empty title="Chọn một hội viên"><span className="small muted">Bấm vào một hội viên ở cột bên trái để xem gói tập &amp; thời hạn.</span></Empty>
        )}
      </aside>
      </div>

      {creating && (
        <WalkInMemberDialog
          onClose={() => setCreating(false)}
          onCreated={(u) => {
            setCreating(false);
            toast(`Đã tạo hội viên ${u.fullName} (${u.memberProfile?.memberCode ?? ''})`);
            qc.invalidateQueries({ queryKey: ['desk-members'] });
            setEditing(u);
          }}
        />
      )}

      {editing && (
        <MemberDetailDialog
          member={editing}
          onClose={() => setEditing(undefined)}
          onSaved={(updated) => {
            setEditing(updated);
            qc.invalidateQueries({ queryKey: ['desk-members'] });
          }}
        />
      )}
    </main>
  );
}

function MemberPlansPanel({ member }: { member: UserResponse }) {
  const subs = useQuery({
    queryKey: ['member-subs-panel', member.userId],
    queryFn: () => membershipApi.subscriptions({ memberId: member.userId, pageSize: 50 }),
  });
  const [planFilter, setPlanFilter] = useState('');
  const [statusFilter, setStatusFilter] = useState<SubscriptionStatus | ''>('');

  const all = subs.data?.items ?? [];
  const plans = Array.from(new Map(all.map((s): [number, string] => [s.planId, s.planName])).entries());
  const filtered = all.filter((s) => (!planFilter || s.planId === Number(planFilter)) && (!statusFilter || s.status === statusFilter));

  return (
    <div className="stack" style={{ ['--gap' as string]: '12px' }}>
      {!!all.length && (
        <div className="member-subscription-filters">
          <label className="field">
            <span className="small muted">Lọc theo gói</span>
            <select className="select" value={planFilter} onChange={(e) => setPlanFilter(e.target.value)}>
              <option value="">Tất cả gói</option>
              {plans.map(([id, name]) => <option key={id} value={id}>{name}</option>)}
            </select>
          </label>
          <label className="field">
            <span className="small muted">Trạng thái</span>
            <select className="select" value={statusFilter} onChange={(e) => setStatusFilter(e.target.value as SubscriptionStatus | '')}>
              <option value="">Tất cả</option>
              {Object.entries(subscriptionStatus).map(([v, [label]]) => <option key={v} value={v}>{label}</option>)}
            </select>
          </label>
        </div>
      )}
      {subs.isLoading ? <SkeletonRows rows={3} />
        : !all.length ? <div className="small muted">Hội viên chưa có gói tập nào.</div>
        : !filtered.length ? <div className="small muted">Không có gói phù hợp bộ lọc đã chọn.</div>
        : (
          <div className="stack" style={{ ['--gap' as string]: '8px' }}>
            {filtered.map((s) => (
              <div key={s.subscriptionId} className="stack" style={{ padding: 10, borderRadius: 10, border: '1px solid var(--line)', ['--gap' as string]: '4px' }}>
                <div className="row-between small" style={{ flexWrap: 'nowrap' }}>
                  <span className="strong">{s.planName}</span>
                  <StatusBadge map={subscriptionStatus} value={s.status} />
                </div>
                <div className="small muted">Hạn: {dmy(s.startDate)} – {dmy(s.endDate)}</div>
                <div className="small muted">Buổi còn lại: <strong>{s.remainingClasses == null ? 'Không giới hạn' : s.remainingClasses}</strong></div>
              </div>
            ))}
          </div>
        )}
    </div>
  );
}

function WalkInMemberDialog({ onClose, onCreated }: { onClose: () => void; onCreated: (u: UserResponse) => void }) {
  const toast = useToast();
  const [fullName, setFullName] = useState('');
  const [phone, setPhone] = useState('');
  const [email, setEmail] = useState('');
  const [gender, setGender] = useState('MALE');
  const [dateOfBirth, setDateOfBirth] = useState('');
  const [fitnessGoal, setFitnessGoal] = useState('GENERAL_FITNESS');
  const [emergencyContact, setEmergencyContact] = useState('');
  const [medicalNotes, setMedicalNotes] = useState('');

  const create = useMutation({
    mutationFn: () => usersApi.createWalkIn({
      fullName: fullName.trim(),
      phone: phone.trim(),
      email: email.trim() || undefined,
      gender,
      dateOfBirth: dateOfBirth || undefined,
      fitnessGoal,
      emergencyContact: emergencyContact.trim() || undefined,
      medicalNotes: medicalNotes.trim() || undefined,
    }),
    onSuccess: onCreated,
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const submit = (e: FormEvent) => {
    e.preventDefault();
    if (!fullName.trim() || !phone.trim()) {
      toast('Vui lòng nhập đầy đủ Họ tên và Số điện thoại.', 'error');
      return;
    }
    create.mutate();
  };

  return (
    <Dialog
      open
      onClose={onClose}
      title="Đăng ký hội viên mới tại quầy"
      actions={
        <>
          <button type="button" className="btn btn-ghost" onClick={onClose}>Huỷ</button>
          <button type="submit" form="walkin-form" className="btn btn-primary" disabled={create.isPending}>
            {create.isPending && <Spinner />} Tạo hồ sơ hội viên
          </button>
        </>
      }
    >
      <form id="walkin-form" onSubmit={submit} className="stack" style={{ ['--gap' as string]: '12px' }}>
        <p className="small muted" style={{ margin: 0 }}>
          Hệ thống tự động cấp mã hội viên (<code>MEM…</code>) và mật khẩu mặc định <code>Password@123</code> để khách đăng nhập trên Web/App.
        </p>
        <div className="row" style={{ ['--gap' as string]: '12px' }}>
          <div className="field" style={{ flex: '1 1 200px' }}>
            <label className="label" htmlFor="wk-name">Họ và tên *</label>
            <input id="wk-name" className="input" required value={fullName} onChange={(e) => setFullName(e.target.value)} placeholder="Nguyễn Văn A" />
          </div>
          <div className="field" style={{ flex: '1 1 160px' }}>
            <label className="label" htmlFor="wk-phone">Số điện thoại *</label>
            <input id="wk-phone" className="input" required value={phone} onChange={(e) => setPhone(e.target.value)} placeholder="0901234567" />
          </div>
        </div>
        <div className="row" style={{ ['--gap' as string]: '12px' }}>
          <div className="field" style={{ flex: '1 1 200px' }}>
            <label className="label" htmlFor="wk-email">Email</label>
            <input id="wk-email" className="input" type="email" value={email} onChange={(e) => setEmail(e.target.value)} placeholder="khachhang@email.com" />
          </div>
          <div className="field" style={{ flex: '1 1 120px' }}>
            <label className="label" htmlFor="wk-gender">Giới tính</label>
            <select id="wk-gender" className="select" value={gender} onChange={(e) => setGender(e.target.value)}>
              <option value="MALE">Nam</option>
              <option value="FEMALE">Nữ</option>
              <option value="OTHER">Khác</option>
            </select>
          </div>
          <div className="field" style={{ flex: '1 1 140px' }}>
            <label className="label" htmlFor="wk-dob">Ngày sinh</label>
            <input id="wk-dob" className="input" type="date" value={dateOfBirth} onChange={(e) => setDateOfBirth(e.target.value)} />
          </div>
        </div>
        <div className="row" style={{ ['--gap' as string]: '12px' }}>
          <div className="field" style={{ flex: '1 1 180px' }}>
            <label className="label" htmlFor="wk-goal">Mục tiêu tập luyện</label>
            <select id="wk-goal" className="select" value={fitnessGoal} onChange={(e) => setFitnessGoal(e.target.value)}>
              {GOALS.map(([k, l]) => <option key={k} value={k}>{l}</option>)}
            </select>
          </div>
          <div className="field" style={{ flex: '1 1 180px' }}>
            <label className="label" htmlFor="wk-emg">Liên hệ khẩn cấp</label>
            <input id="wk-emg" className="input" value={emergencyContact} onChange={(e) => setEmergencyContact(e.target.value)} placeholder="Tên & SĐT người thân" />
          </div>
        </div>
        <div className="field">
          <label className="label" htmlFor="wk-med">Ghi chú sức khoẻ / bệnh lý</label>
          <input id="wk-med" className="input" value={medicalNotes} onChange={(e) => setMedicalNotes(e.target.value)} placeholder="VD: Đau lưng dưới, huyết áp…" />
        </div>
      </form>
    </Dialog>
  );
}

function MemberDetailDialog({
  member,
  onClose,
  onSaved,
}: {
  member: UserResponse;
  onClose: () => void;
  onSaved: (u: UserResponse) => void;
}) {
  const qc = useQueryClient();
  const toast = useToast();

  // Tải hồ sơ đầy đủ từ GET /users/{id} vì API danh sách đã ẩn medicalNotes & emergencyContact để bảo vệ PII.
  const detail = useQuery({
    queryKey: ['user-detail', member.userId],
    queryFn: () => usersApi.get(member.userId),
  });
  const fullMember = detail.data ?? member;

  const [fullName, setFullName] = useState(member.fullName);
  const [email, setEmail] = useState(member.email ?? '');
  const [gender, setGender] = useState(member.gender ?? 'MALE');
  const [dob, setDob] = useState(member.dateOfBirth ?? '');
  const [goal, setGoal] = useState(member.memberProfile?.fitnessGoal ?? 'GENERAL_FITNESS');
  const [emergency, setEmergency] = useState(member.memberProfile?.emergencyContact ?? '');
  const [medical, setMedical] = useState(member.memberProfile?.medicalNotes ?? '');
  const [freezeTarget, setFreezeTarget] = useState<Subscription>();
  const [freezeReason, setFreezeReason] = useState('');
  const [freezeUntil, setFreezeUntil] = useState('');
  const [planFilter, setPlanFilter] = useState('');
  const [statusFilter, setStatusFilter] = useState<SubscriptionStatus | ''>('');
  const [confirmCancelBookingId, setConfirmCancelBookingId] = useState<number>();

  // Chỉ nạp hồ sơ vào form một lần: dữ liệu tự tải lại (realtime / quay lại tab) không ghi đè nội dung đang sửa.
  const formLoadedRef = useRef(false);
  useEffect(() => {
    if (!detail.data || formLoadedRef.current) return;
    formLoadedRef.current = true;
    const u = detail.data;
    setFullName(u.fullName);
    setEmail(u.email ?? '');
    setGender(u.gender ?? 'MALE');
    setDob(u.dateOfBirth ?? '');
    setGoal(u.memberProfile?.fitnessGoal ?? 'GENERAL_FITNESS');
    setEmergency(u.memberProfile?.emergencyContact ?? '');
    setMedical(u.memberProfile?.medicalNotes ?? '');
  }, [detail.data]);

  const subs = useQuery({
    queryKey: ['member-subs', member.userId],
    queryFn: () => membershipApi.subscriptions({ memberId: member.userId, pageSize: 10 }),
  });
  const availablePlans = Array.from(new Map<number, string>(
    (subs.data?.items ?? []).map((s): [number, string] => [s.planId, s.planName]),
  ).entries());
  const filteredSubscriptions = (subs.data?.items ?? []).filter((s) =>
    (!planFilter || s.planId === Number(planFilter)) && (!statusFilter || s.status === statusFilter),
  );

  const bookings = useQuery({
    queryKey: ['member-bookings', member.userId],
    queryFn: () => bookingsApi.list({ memberId: member.userId, pageSize: 8 }),
  });

  const saveInfo = useMutation({
    mutationFn: async () => {
      await usersApi.update(member.userId, {
        fullName: fullName.trim(),
        email: email.trim() || undefined,
        gender,
        dateOfBirth: dob || undefined,
      });
      return usersApi.updateMemberProfileById(member.userId, {
        fitnessGoal: goal,
        emergencyContact: emergency.trim(),
        medicalNotes: medical.trim(),
      });
    },
    onSuccess: (updated) => {
      toast('Đã cập nhật thông tin hội viên.');
      qc.setQueryData(['user-detail', member.userId], updated);
      onSaved(updated);
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const doFreeze = useMutation({
    mutationFn: (subId: number) => membershipApi.freeze(subId, {
      frozenUntil: freezeUntil || undefined,
      reason: freezeReason.trim() || 'Bảo lưu theo yêu cầu tại quầy',
    }),
    onSuccess: (s) => {
      toast(`Đã bảo lưu gói đến ${dmy(s.frozenUntil)}. Các buổi đã đặt trong thời gian này đã được huỷ và hoàn lượt.`);
      setFreezeTarget(undefined);
      setFreezeReason('');
      qc.invalidateQueries({ queryKey: ['member-subs', member.userId] });
      qc.invalidateQueries({ queryKey: ['member-bookings', member.userId] });
      qc.invalidateQueries({ queryKey: ['sessions'] });
      qc.invalidateQueries({ queryKey: ['checkin-lookup'] });
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const doUnfreeze = useMutation({
    mutationFn: (subId: number) => membershipApi.unfreeze(subId),
    onSuccess: () => {
      toast('Đã kích hoạt lại gói tập và cộng bù số ngày bảo lưu.');
      qc.invalidateQueries({ queryKey: ['member-subs', member.userId] });
      qc.invalidateQueries({ queryKey: ['checkin-lookup'] });
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const doCancelSub = useMutation({
    mutationFn: (subId: number) => membershipApi.cancelSubscription(subId),
    onSuccess: () => {
      toast('Đã huỷ đơn đăng ký gói chờ thanh toán.');
      qc.invalidateQueries({ queryKey: ['member-subs', member.userId] });
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const doCancelBooking = useMutation({
    mutationFn: (bookingId: number) => bookingsApi.cancel(bookingId, 'Lễ tân hỗ trợ huỷ lớp theo yêu cầu hội viên.'),
    onSuccess: (b) => {
      setConfirmCancelBookingId(undefined);
      toast(`Đã huỷ lớp ${b.className} và hoàn lại lượt tập.`);
      qc.invalidateQueries({ queryKey: ['member-bookings', member.userId] });
      qc.invalidateQueries({ queryKey: ['member-subs', member.userId] });
      qc.invalidateQueries({ queryKey: ['sessions'] });
      qc.invalidateQueries({ queryKey: ['session-roster'] });
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const daysRemainingLabel = (endDateStr: string) => {
    const end = new Date(`${endDateStr}T23:59:59`);
    const diffDays = Math.ceil((end.getTime() - Date.now()) / 86_400_000);
    if (diffDays < 0) return 'Đã quá hạn';
    if (diffDays === 0) return 'Hết hạn hôm nay';
    return `Còn ${diffDays} ngày`;
  };

  return (
    <Dialog
      open
      wide
      onClose={onClose}
      title={`${fullMember.fullName} · ${fullMember.memberProfile?.memberCode ?? `#${fullMember.userId}`}`}
      actions={
        <>
          <Link to="/desk" state={{ member: fullMember }} className="btn btn-outline">
            Mua / Gia hạn gói
          </Link>
          <button
            type="button"
            className="btn btn-primary"
            disabled={saveInfo.isPending || detail.isLoading}
            onClick={() => saveInfo.mutate()}
          >
            {saveInfo.isPending && <Spinner />} Lưu cập nhật hồ sơ
          </button>
        </>
      }
    >
      <div className="stack" style={{ ['--gap' as string]: '16px' }}>
        {/* 1. DANH SÁCH GÓI TẬP & TRẠNG THÁI */}
        <div className="stack" style={{ ['--gap' as string]: '8px' }}>
          <span className="label">1. Gói tập &amp; Thời hạn sử dụng</span>
          {!!subs.data?.items.length && (
            <div className="member-subscription-filters">
              <label className="field">
                <span className="small muted">Lọc theo gói tập</span>
                <select className="select" value={planFilter} onChange={(e) => setPlanFilter(e.target.value)}>
                  <option value="">Tất cả gói tập</option>
                  {availablePlans.map(([planId, planName]) => <option key={planId} value={planId}>{planName}</option>)}
                </select>
              </label>
              <label className="field">
                <span className="small muted">Lọc theo trạng thái</span>
                <select className="select" value={statusFilter} onChange={(e) => setStatusFilter(e.target.value as SubscriptionStatus | '')}>
                  <option value="">Tất cả trạng thái</option>
                  {Object.entries(subscriptionStatus).map(([value, [label]]) => <option key={value} value={value}>{label}</option>)}
                </select>
              </label>
            </div>
          )}
          {subs.isLoading ? <SkeletonRows rows={2} />
            : !subs.data?.items.length ? (
              <div className="alert alert-warn">
                <span>Hội viên chưa có gói tập nào.</span>
                <Link to="/desk" state={{ member: fullMember }} className="btn btn-sm btn-primary">
                  Đăng ký gói ngay
                </Link>
              </div>
            ) : (
              filteredSubscriptions.length ? <div className="member-plan-grid">
                {filteredSubscriptions.map((s) => (
                  <div key={s.subscriptionId} className="row-between" style={{ padding: '12px 12px', borderRadius: 10, border: '1px solid var(--line)' }}>
                <div>
                  <div className="row" style={{ ['--gap' as string]: '8px' }}>
                    <span className="strong">{s.planName}</span>
                    <StatusBadge map={subscriptionStatus} value={s.status} />
                    {s.status === 'ACTIVE' && (
                      <span className="small muted">({daysRemainingLabel(s.endDate)})</span>
                    )}
                  </div>
                  <div className="small muted">
                    Hạn: {dmy(s.startDate)} – {dmy(s.endDate)} · Buổi còn lại:{' '}
                    <strong>{s.remainingClasses == null ? 'Không giới hạn' : s.remainingClasses}</strong>
                  </div>
                  {s.status === 'FROZEN' && (
                    <div className="small muted">
                      Bảo lưu từ {dmy(s.frozenAt)}{s.frozenUntil ? ` đến ${dmy(s.frozenUntil)} (tự mở lại)` : ''}{s.freezeReason ? ` · Lý do: ${s.freezeReason}` : ''}
                    </div>
                  )}
                </div>
                <div className="row" style={{ ['--gap' as string]: '8px' }}>
                  {s.status === 'ACTIVE' && s.startDate <= toDateOnly(new Date()) && (s.frozenDaysUsed ?? 0) < MAX_FREEZE_DAYS && (
                    <button type="button" className="btn btn-sm btn-ghost" onClick={() => {
                      const left = MAX_FREEZE_DAYS - (s.frozenDaysUsed ?? 0);
                      setFreezeUntil(toDateOnly(addDays(new Date(), Math.min(30, left))));
                      setFreezeTarget(s);
                    }}>
                      <PauseCircle size={15} /> Bảo lưu
                    </button>
                  )}
                  {s.status === 'FROZEN' && (
                    <button
                      type="button"
                      className="btn btn-sm btn-primary"
                      disabled={doUnfreeze.isPending}
                      onClick={() => doUnfreeze.mutate(s.subscriptionId)}
                    >
                      <PlayCircle size={15} /> Mở lại
                    </button>
                  )}
                  {s.status === 'PENDING_PAYMENT' && (
                    <>
                      <Link to="/desk" state={{ member: fullMember }} className="btn btn-sm btn-primary">
                        Thu tiền
                      </Link>
                      <button
                        type="button"
                        className="btn btn-sm btn-ghost"
                        disabled={doCancelSub.isPending}
                        onClick={() => doCancelSub.mutate(s.subscriptionId)}
                      >
                        Huỷ đơn
                      </button>
                    </>
                  )}
                </div>
                  </div>
                ))}
              </div> : <div className="small muted">Không có gói tập phù hợp với bộ lọc đã chọn.</div>
            )}

          {freezeTarget && (
            <div className="stack" style={{ padding: 12, borderRadius: 10, background: 'var(--surface-2)', ['--gap' as string]: '8px' }}>
            <div className="small muted">
              Bảo lưu tối đa {MAX_FREEZE_DAYS} ngày/gói (gói này còn {MAX_FREEZE_DAYS - (freezeTarget.frozenDaysUsed ?? 0)} ngày).
              Tới ngày hẹn gói tự mở lại và được cộng bù số ngày đã bảo lưu. Các buổi đã đặt trong thời gian bảo lưu sẽ bị huỷ và hoàn lượt.
            </div>
            <div className="row" style={{ ['--gap' as string]: '8px' }}>
              <label className="small" style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
                Bảo lưu đến
                <input
                  className="input"
                  type="date"
                  style={{ width: 160 }}
                  min={toDateOnly(addDays(new Date(), 1))}
                  max={toDateOnly(addDays(new Date(), MAX_FREEZE_DAYS - (freezeTarget.frozenDaysUsed ?? 0)))}
                  value={freezeUntil}
                  onChange={(e) => setFreezeUntil(e.target.value)}
                />
              </label>
              <input
                className="input"
                style={{ flex: 1 }}
                placeholder={`Nhập lý do bảo lưu gói ${freezeTarget.planName}…`}
                value={freezeReason}
                onChange={(e) => setFreezeReason(e.target.value)}
              />
              <button type="button" className="btn btn-sm btn-primary" disabled={doFreeze.isPending} onClick={() => doFreeze.mutate(freezeTarget.subscriptionId)}>
                Xác nhận bảo lưu
              </button>
              <button type="button" className="btn btn-sm btn-ghost" onClick={() => setFreezeTarget(undefined)}>Huỷ</button>
            </div>
            </div>
          )}
        </div>

        {/* 2. LỊCH LỚP ĐÃ ĐẶT & HỖ TRỢ HUỶ LỚP NHANH */}
        <div className="stack" style={{ ['--gap' as string]: '8px', borderTop: '1px solid var(--line)', paddingTop: 12 }}>
          <div className="row-between">
            <span className="label">2. Lịch lớp học của hội viên</span>
            <Link to="/desk/schedule" state={{ member: fullMember }} className="btn btn-sm btn-outline">
              <CalendarPlus size={15} /> Đặt lớp hộ
            </Link>
          </div>
          {bookings.isLoading ? <SkeletonRows rows={2} />
            : !bookings.data?.items.length ? (
              <div className="small muted">Hội viên chưa đặt lớp học nào.</div>
            ) : (
              <div className="stack" style={{ ['--gap' as string]: '8px', maxHeight: 200, overflowY: 'auto' }}>
                {bookings.data.items.map((b) => {
                  const canCancel = b.status === 'BOOKED' && new Date(b.sessionStartTime).getTime() > Date.now();
                  return (
                    <div key={b.bookingId} className="row-between" style={{ padding: '8px 12px', borderRadius: 10, border: '1px solid var(--line-soft)' }}>
                      <div>
                        <div className="row" style={{ ['--gap' as string]: '8px' }}>
                          <span className="strong">{b.className}</span>
                          <StatusBadge map={bookingStatus} value={b.status} />
                        </div>
                        <div className="small muted">
                          {dmy(b.sessionStartTime)} · {hm(b.sessionStartTime)} – {hm(b.sessionEndTime)} · {b.roomName} · HLV {b.coachName}
                        </div>
                      </div>
                      {canCancel && (
                        confirmCancelBookingId === b.bookingId ? (
                          <span className="row" style={{ ['--gap' as string]: '8px' }}>
                            <button
                              type="button"
                              className="btn btn-sm btn-danger"
                              disabled={doCancelBooking.isPending}
                              onClick={() => doCancelBooking.mutate(b.bookingId)}
                            >
                              {doCancelBooking.isPending && <Spinner />} Xác nhận huỷ
                            </button>
                            <button type="button" className="btn btn-sm btn-ghost" onClick={() => setConfirmCancelBookingId(undefined)}>
                              Không
                            </button>
                          </span>
                        ) : (
                          <button type="button" className="btn btn-sm btn-ghost" onClick={() => setConfirmCancelBookingId(b.bookingId)}>
                            <X size={14} /> Huỷ lớp
                          </button>
                        )
                      )}
                    </div>
                  );
                })}
              </div>
            )}
        </div>

        {/* 3. CHỈNH SỬA THÔNG TIN HỘI VIÊN */}
        <div className="stack" style={{ ['--gap' as string]: '12px', borderTop: '1px solid var(--line)', paddingTop: 12 }}>
          <span className="label">3. Thông tin cá nhân &amp; Sức khoẻ (SĐT: {fullMember.phone})</span>
          {detail.isLoading ? <SkeletonRows rows={2} /> : (
            <>
              <div className="row" style={{ ['--gap' as string]: '12px' }}>
                <div className="field" style={{ flex: '1 1 180px' }}>
                  <label className="label" htmlFor="ed-name">Họ tên</label>
                  <input id="ed-name" className="input" value={fullName} onChange={(e) => setFullName(e.target.value)} />
                </div>
                <div className="field" style={{ flex: '1 1 180px' }}>
                  <label className="label" htmlFor="ed-email">Email</label>
                  <input id="ed-email" className="input" value={email} onChange={(e) => setEmail(e.target.value)} />
                </div>
              </div>
              <div className="row" style={{ ['--gap' as string]: '12px' }}>
                <div className="field" style={{ flex: '1 1 120px' }}>
                  <label className="label" htmlFor="ed-gender">Giới tính</label>
                  <select id="ed-gender" className="select" value={gender} onChange={(e) => setGender(e.target.value)}>
                    <option value="MALE">Nam</option>
                    <option value="FEMALE">Nữ</option>
                    <option value="OTHER">Khác</option>
                  </select>
                </div>
                <div className="field" style={{ flex: '1 1 140px' }}>
                  <label className="label" htmlFor="ed-dob">Ngày sinh</label>
                  <input id="ed-dob" className="input" type="date" value={dob} onChange={(e) => setDob(e.target.value)} />
                </div>
                <div className="field" style={{ flex: '1 1 160px' }}>
                  <label className="label" htmlFor="ed-goal">Mục tiêu</label>
                  <select id="ed-goal" className="select" value={goal} onChange={(e) => setGoal(e.target.value)}>
                    {GOALS.map(([k, l]) => <option key={k} value={k}>{l}</option>)}
                  </select>
                </div>
              </div>
              <div className="row" style={{ ['--gap' as string]: '12px' }}>
                <div className="field" style={{ flex: '1 1 180px' }}>
                  <label className="label" htmlFor="ed-emg">Liên hệ khẩn cấp</label>
                  <input id="ed-emg" className="input" value={emergency} onChange={(e) => setEmergency(e.target.value)} placeholder="Tên & SĐT người thân" />
                </div>
                <div className="field" style={{ flex: '1 1 200px' }}>
                  <label className="label" htmlFor="ed-med">Ghi chú y tế</label>
                  <input id="ed-med" className="input" value={medical} onChange={(e) => setMedical(e.target.value)} placeholder="Bệnh lý, lưu ý chấn thương…" />
                </div>
              </div>
            </>
          )}
        </div>
      </div>
    </Dialog>
  );
}