import { useState, type FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { PauseCircle, PlayCircle, Search, UserPlus } from 'lucide-react';
import { membershipApi, usersApi } from '../../api/endpoints';
import { errorMessage } from '../../api/client';
import type { Subscription, UserResponse } from '../../api/types';
import { dmy, initials, subscriptionStatus } from '../../lib/format';
import { Pager } from '../../components/Pager';
import { Dialog, Empty, ErrorBox, SkeletonRows, Spinner, StatusBadge, useDebounced, useToast } from '../../components/ui';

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
  const kw = useDebounced(keyword.trim(), 280);

  const [creating, setCreating] = useState(false);
  const [editing, setEditing] = useState<UserResponse>();

  const list = useQuery({
    queryKey: ['desk-members', kw, page],
    queryFn: () => usersApi.listMembers({ keyword: kw || undefined, page, pageSize: 15 }),
    placeholderData: (p) => p,
  });

  return (
    <main className="page">
      <div className="page-head">
        <div>
          <h1 className="page-title">Hội viên &amp; Gói tập</h1>
          <p className="page-sub">Tra cứu theo tên, SĐT, email hoặc mã thành viên · đăng ký mới tại quầy · kiểm tra &amp; bảo lưu gói tập.</p>
        </div>
        <button type="button" className="btn btn-primary" onClick={() => setCreating(true)}>
          <UserPlus size={18} aria-hidden="true" /> Đăng ký hội viên mới
        </button>
      </div>

      <div className="row">
        <div style={{ position: 'relative', flex: '1 1 300px' }}>
          <Search size={18} aria-hidden="true" style={{ position: 'absolute', left: 14, top: 14, color: 'var(--muted)' }} />
          <input
            className="input"
            style={{ paddingLeft: 42 }}
            placeholder="Tìm theo tên, số điện thoại, email hoặc mã thành viên (VD: MEM…)"
            value={keyword}
            onChange={(e) => { setKeyword(e.target.value); setPage(1); }}
          />
        </div>
      </div>

      <section className="card card-tight" aria-label="Danh sách hội viên">
        {list.isLoading ? <div style={{ padding: 14 }}><SkeletonRows rows={5} /></div>
          : list.isError ? <div style={{ padding: 14 }}><ErrorBox error={list.error} onRetry={() => list.refetch()} /></div>
          : !list.data?.items.length ? <Empty title="Không tìm thấy hội viên phù hợp" />
          : (
            <>
              <div className="table-wrap">
                <table className="table" style={{ minWidth: 820 }}>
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
                    {list.data.items.map((u) => (
                      <tr key={u.userId}>
                        <td className="mono strong">{u.memberProfile?.memberCode ?? `#${u.userId}`}</td>
                        <td>
                          <div className="row" style={{ ['--gap' as string]: '10px', flexWrap: 'nowrap' }}>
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
                          {u.status === 'ACTIVE'
                            ? <span className="badge badge-success">Hoạt động</span>
                            : <span className="badge badge-danger">{u.status}</span>}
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
              <div style={{ padding: '8px 14px 14px' }}>
                <Pager page={page} totalPages={list.data.pagination.totalPages} onPage={setPage} />
              </div>
            </>
          )}
      </section>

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

  const [fullName, setFullName] = useState(member.fullName);
  const [email, setEmail] = useState(member.email ?? '');
  const [gender, setGender] = useState(member.gender ?? 'MALE');
  const [dob, setDob] = useState(member.dateOfBirth ?? '');
  const [goal, setGoal] = useState(member.memberProfile?.fitnessGoal ?? 'GENERAL_FITNESS');
  const [emergency, setEmergency] = useState(member.memberProfile?.emergencyContact ?? '');
  const [medical, setMedical] = useState(member.memberProfile?.medicalNotes ?? '');
  const [freezeTarget, setFreezeTarget] = useState<Subscription>();
  const [freezeReason, setFreezeReason] = useState('');

  const subs = useQuery({
    queryKey: ['member-subs', member.userId],
    queryFn: () => membershipApi.subscriptions({ memberId: member.userId, pageSize: 10 }),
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
      onSaved(updated);
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const doFreeze = useMutation({
    mutationFn: (subId: number) => membershipApi.freeze(subId, { reason: freezeReason.trim() || 'Bảo lưu theo yêu cầu tại quầy' }),
    onSuccess: () => {
      toast('Đã chuyển gói tập sang trạng thái Bảo lưu (FROZEN).');
      setFreezeTarget(undefined);
      setFreezeReason('');
      qc.invalidateQueries({ queryKey: ['member-subs', member.userId] });
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const doUnfreeze = useMutation({
    mutationFn: (subId: number) => membershipApi.unfreeze(subId),
    onSuccess: () => {
      toast('Đã kích hoạt lại gói tập và cộng bù số ngày bảo lưu.');
      qc.invalidateQueries({ queryKey: ['member-subs', member.userId] });
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  return (
    <Dialog
      open
      onClose={onClose}
      title={`${member.fullName} · ${member.memberProfile?.memberCode ?? `#${member.userId}`}`}
      actions={
        <>
          <Link to="/desk" className="btn btn-outline">Mua / Gia hạn gói</Link>
          <button type="button" className="btn btn-primary" disabled={saveInfo.isPending} onClick={() => saveInfo.mutate()}>
            {saveInfo.isPending && <Spinner />} Lưu cập nhật hồ sơ
          </button>
        </>
      }
    >
      <div className="stack" style={{ ['--gap' as string]: '16px' }}>
        {/* 1. DANH SÁCH GÓI TẬP & TRẠNG THÁI */}
        <div className="stack" style={{ ['--gap' as string]: '8px' }}>
          <span className="label">Gói tập của hội viên (Active / Frozen / Expired)</span>
          {subs.isLoading ? <SkeletonRows rows={2} />
            : !subs.data?.items.length ? (
              <div className="alert alert-warn">
                <span>Hội viên chưa có gói tập nào.</span>
                <Link to="/desk" className="btn btn-sm btn-primary">Đăng ký gói ngay</Link>
              </div>
            ) : subs.data.items.map((s) => (
              <div key={s.subscriptionId} className="row-between" style={{ padding: '10px 12px', borderRadius: 10, border: '1px solid var(--line)' }}>
                <div>
                  <div className="row" style={{ ['--gap' as string]: '8px' }}>
                    <span className="strong">{s.planName}</span>
                    <StatusBadge map={subscriptionStatus} value={s.status} />
                  </div>
                  <div className="small muted">
                    Hạn: {dmy(s.startDate)} – {dmy(s.endDate)} · Buổi còn lại:{' '}
                    <strong>{s.remainingClasses == null ? 'Không giới hạn' : s.remainingClasses}</strong>
                  </div>
                  {s.status === 'FROZEN' && s.freezeReason && (
                    <div className="small muted">Lý do bảo lưu: {s.freezeReason} (từ {dmy(s.frozenAt)})</div>
                  )}
                </div>
                <div>
                  {s.status === 'ACTIVE' && (
                    <button type="button" className="btn btn-sm btn-ghost" onClick={() => setFreezeTarget(s)}>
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
                </div>
              </div>
            ))}

          {freezeTarget && (
            <div className="row" style={{ padding: 10, borderRadius: 10, background: 'var(--surface-2)', ['--gap' as string]: '8px' }}>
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
          )}
        </div>

        {/* 2. CHỈNH SỬA THÔNG TIN HỘI VIÊN */}
        <div className="stack" style={{ ['--gap' as string]: '10px', borderTop: '1px solid var(--line)', paddingTop: 12 }}>
          <span className="label">Thông tin cá nhân &amp; Sức khoẻ (SĐT: {member.phone})</span>
          <div className="row" style={{ ['--gap' as string]: '10px' }}>
            <div className="field" style={{ flex: '1 1 180px' }}>
              <label className="label" htmlFor="ed-name">Họ tên</label>
              <input id="ed-name" className="input" value={fullName} onChange={(e) => setFullName(e.target.value)} />
            </div>
            <div className="field" style={{ flex: '1 1 180px' }}>
              <label className="label" htmlFor="ed-email">Email</label>
              <input id="ed-email" className="input" value={email} onChange={(e) => setEmail(e.target.value)} />
            </div>
          </div>
          <div className="row" style={{ ['--gap' as string]: '10px' }}>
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
          <div className="row" style={{ ['--gap' as string]: '10px' }}>
            <div className="field" style={{ flex: '1 1 180px' }}>
              <label className="label" htmlFor="ed-emg">Liên hệ khẩn cấp</label>
              <input id="ed-emg" className="input" value={emergency} onChange={(e) => setEmergency(e.target.value)} />
            </div>
            <div className="field" style={{ flex: '1 1 200px' }}>
              <label className="label" htmlFor="ed-med">Ghi chú y tế</label>
              <input id="ed-med" className="input" value={medical} onChange={(e) => setMedical(e.target.value)} />
            </div>
          </div>
        </div>
      </div>
    </Dialog>
  );
}
