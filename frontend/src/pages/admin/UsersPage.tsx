import { useEffect, useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Ban, Eye, Plus, RotateCcw, Search } from 'lucide-react';
import { membershipApi, usersApi } from '../../api/endpoints';
import { COACH_UPCOMING_SESSIONS, errorMessage, isApiCode } from '../../api/client';
import type { CreateUserRequest, UserResponse, UserStatus } from '../../api/types';
import {
  dmy, genderLabel, goalLabel, levelLabel, parseBenefits, subscriptionStatus, userStatus,
} from '../../lib/format';
import { Dialog, Empty, ErrorBox, SkeletonRows, Spinner, StatusBadge, useDebounced, useToast } from '../../components/ui';
import { Pager } from '../../components/Pager';
import { PageHeader } from '../../components/kit';

type ManagedRole = 'MEMBER' | 'COACH';

const ROLE_TEXT: Record<ManagedRole, { title: string; noun: string; sub: string }> = {
  MEMBER: { title: 'Hội viên', noun: 'hội viên', sub: 'Tra cứu, cập nhật và khoá / mở tài khoản hội viên.' },
  COACH: { title: 'Huấn luyện viên', noun: 'huấn luyện viên', sub: 'Quản lý tài khoản và hồ sơ chuyên môn của HLV.' },
};

const STATUS_FILTERS: [UserStatus | '', string][] = [
  ['ACTIVE', 'Hoạt động'], ['INACTIVE', 'Vô hiệu hoá'], ['', 'Tất cả'],
];

const GENDER_OPTIONS = Object.entries(genderLabel);

/** Danh sách hội viên hoặc HLV — dùng chung cho /admin/members và /admin/coaches. */
export default function UsersPage({ role }: { role: ManagedRole }) {
  const text = ROLE_TEXT[role];
  const [keyword, setKeyword] = useState('');
  const [status, setStatus] = useState<UserStatus | ''>('ACTIVE');
  const [page, setPage] = useState(1);
  const kw = useDebounced(keyword.trim(), 300);
  const [creating, setCreating] = useState(false);
  const [viewing, setViewing] = useState<number>();
  const [changing, setChanging] = useState<{ user: UserResponse; to: UserStatus }>();

  // Đổi bộ lọc hoặc trang (members ↔ coaches) ⇒ quay về trang 1.
  useEffect(() => setPage(1), [kw, status, role]);

  const list = useQuery({
    queryKey: ['users', role, kw, status, page],
    queryFn: () => usersApi.list({ roleCode: role, keyword: kw || undefined, status, page }),
    placeholderData: (p) => p,
  });

  return (
    <main className="page">
      <PageHeader
        title={text.title}
        description={<>{list.data ? `${list.data.pagination.totalCount} ${text.noun}` : '…'} · {text.sub}</>}
        actions={
          <button type="button" className="btn btn-primary" onClick={() => setCreating(true)}>
            <Plus size={18} aria-hidden="true" /> Thêm {text.noun}
          </button>
        }
      />

      <div className="row">
        <div style={{ position: 'relative', flex: '1 1 260px' }}>
          <Search size={18} aria-hidden="true" style={{ position: 'absolute', left: 14, top: 14, color: 'var(--muted)' }} />
          <label htmlFor="user-kw" className="sr-only">Tìm {text.noun}</label>
          <input id="user-kw" className="input" style={{ paddingLeft: 42 }} placeholder="Tìm theo tên, số điện thoại hoặc email"
            value={keyword} onChange={(e) => setKeyword(e.target.value)} />
        </div>
        <div className="segmented" role="group" aria-label="Trạng thái tài khoản">
          {STATUS_FILTERS.map(([v, l]) => (
            <button key={l} type="button" aria-pressed={status === v} onClick={() => setStatus(v)}>{l}</button>
          ))}
        </div>
      </div>

      <section className="card card-tight" aria-label={`Danh sách ${text.noun}`}>
        {list.isLoading ? <div style={{ padding: 16 }}><SkeletonRows /></div>
          : list.isError ? <div style={{ padding: 16 }}><ErrorBox error={list.error} onRetry={() => list.refetch()} /></div>
          : !list.data?.items.length ? <Empty title={`Không có ${text.noun} phù hợp`} />
          : (
            <>
              <div className="table-wrap">
                <table className="table">
                  <thead>
                    <tr>
                      <th>Họ tên</th><th>Liên hệ</th>
                      {role === 'MEMBER' ? <><th>Mục tiêu</th><th>Trình độ</th></> : <><th>Chuyên môn</th><th className="num">Kinh nghiệm</th></>}
                      <th>Ngày tạo</th><th>Trạng thái</th><th />
                    </tr>
                  </thead>
                  <tbody>
                    {list.data.items.map((u) => (
                      <tr key={u.userId}>
                        <td>
                          <div className="strong">{u.fullName}</div>
                          {u.memberProfile && <div className="small muted">{u.memberProfile.memberCode}</div>}
                        </td>
                        <td><div>{u.phone}</div><div className="small muted">{u.email ?? '—'}</div></td>
                        {role === 'MEMBER' ? (
                          <>
                            <td>{u.memberProfile ? goalLabel[u.memberProfile.fitnessGoal] ?? u.memberProfile.fitnessGoal : '—'}</td>
                            <td>{u.memberProfile ? levelLabel[u.memberProfile.experienceLevel] ?? u.memberProfile.experienceLevel : '—'}</td>
                          </>
                        ) : (
                          <>
                            <td><Specialties json={u.coachProfile?.specialties} /></td>
                            <td className="num">{u.coachProfile ? `${u.coachProfile.experienceYears} năm` : '—'}</td>
                          </>
                        )}
                        <td className="nowrap">{u.createdAt ? dmy(u.createdAt) : '—'}</td>
                        <td><StatusBadge map={userStatus} value={u.status} /></td>
                        <td className="right nowrap">
                          <button type="button" className="btn btn-sm btn-ghost" style={{ marginRight: 8 }} onClick={() => setViewing(u.userId)}>
                            <Eye size={14} aria-hidden="true" /> Chi tiết
                          </button>
                          {u.status === 'ACTIVE' ? (
                            <button type="button" className="btn btn-sm btn-danger" onClick={() => setChanging({ user: u, to: 'INACTIVE' })}>
                              <Ban size={14} aria-hidden="true" /> Vô hiệu hoá
                            </button>
                          ) : (
                            <button type="button" className="btn btn-sm btn-outline" onClick={() => setChanging({ user: u, to: 'ACTIVE' })}>
                              <RotateCcw size={14} aria-hidden="true" /> Kích hoạt
                            </button>
                          )}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
              <Pager page={page} totalPages={list.data.pagination.totalPages} onPage={setPage} />
            </>
          )}
      </section>

      <CreateUserDialog role={role} open={creating} onClose={() => setCreating(false)} onCreated={(id) => { setCreating(false); setViewing(id); }} />
      <UserDetailDialog userId={viewing} onClose={() => setViewing(undefined)} onChangeStatus={(user, to) => setChanging({ user, to })} />
      <StatusDialog target={changing} onClose={() => setChanging(undefined)} />
    </main>
  );
}

function Specialties({ json }: { json?: string | null }) {
  const items = json ? parseBenefits(json) : [];
  if (!items.length) return <span className="muted">—</span>;
  return (
    <div className="row" style={{ ['--gap' as string]: '4px' }}>
      {items.map((s) => <span key={s} className="badge badge-info">{s}</span>)}
    </div>
  );
}

const useInvalidateUsers = () => {
  const qc = useQueryClient();
  return (id?: number) => {
    qc.invalidateQueries({ queryKey: ['users'] });
    if (id) qc.invalidateQueries({ queryKey: ['user', id] });
  };
};

/* ── Tạo tài khoản ─────────────────────────────────────────────────────── */
function CreateUserDialog({ role, open, onClose, onCreated }: {
  role: ManagedRole; open: boolean; onClose: () => void; onCreated: (id: number) => void;
}) {
  const toast = useToast();
  const invalidate = useInvalidateUsers();
  const empty = { fullName: '', phone: '', email: '', password: '', gender: '', dateOfBirth: '' };
  const [f, setF] = useState(empty);
  const set = (k: keyof typeof empty) => (e: { target: { value: string } }) => setF((x) => ({ ...x, [k]: e.target.value }));
  useEffect(() => { if (open) setF(empty); }, [open]); // eslint-disable-line react-hooks/exhaustive-deps

  // HLV đăng nhập bằng email ⇒ bắt buộc; hội viên có thể chỉ giao dịch tại quầy.
  const emailRequired = role === 'COACH';
  const m = useMutation({
    mutationFn: () => {
      const body: CreateUserRequest = {
        roleCode: role,
        fullName: f.fullName.trim(),
        phone: f.phone.trim(),
        email: f.email.trim() || null,
        password: f.password,
        gender: f.gender || null,
        dateOfBirth: f.dateOfBirth || null,
      };
      return usersApi.create(body);
    },
    onSuccess: (u) => {
      toast(`Đã tạo tài khoản ${u.fullName}.`);
      invalidate();
      onCreated(u.userId);
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const valid = f.fullName.trim().length >= 2 && f.phone.trim().length >= 8 && f.password.length >= 6
    && (!emailRequired || f.email.trim().length > 0);
  const submit = (e: FormEvent) => { e.preventDefault(); if (valid && !m.isPending) m.mutate(); };
  const noun = ROLE_TEXT[role].noun;

  return (
    <Dialog open={open} onClose={onClose} title={`Thêm ${noun}`} wide
      actions={<>
        <button type="button" className="btn btn-ghost" onClick={onClose}>Huỷ</button>
        <button type="submit" form="create-user" className="btn btn-primary" disabled={!valid || m.isPending}>
          {m.isPending && <Spinner />} Tạo tài khoản
        </button>
      </>}>
      <form id="create-user" className="form-grid" onSubmit={submit}>
        <div className="field">
          <label className="label" htmlFor="cu-name">Họ tên *</label>
          <input id="cu-name" className="input" autoFocus value={f.fullName} onChange={set('fullName')} />
        </div>
        <div className="field">
          <label className="label" htmlFor="cu-phone">Số điện thoại *</label>
          <input id="cu-phone" className="input" inputMode="tel" value={f.phone} onChange={set('phone')} />
        </div>
        <div className="field">
          <label className="label" htmlFor="cu-email">Email{emailRequired ? ' *' : ''}</label>
          <input id="cu-email" className="input" type="email" value={f.email} onChange={set('email')} />
          <span className="hint">{emailRequired ? 'Dùng để HLV đăng nhập.' : 'Bỏ trống nếu hội viên chỉ giao dịch tại quầy.'}</span>
        </div>
        <div className="field">
          <label className="label" htmlFor="cu-pass">Mật khẩu ban đầu *</label>
          <input id="cu-pass" className="input" type="text" autoComplete="new-password" value={f.password} onChange={set('password')} />
          <span className="hint">Tối thiểu 6 ký tự. Nhắc {noun} đổi sau khi đăng nhập.</span>
        </div>
        <div className="field">
          <label className="label" htmlFor="cu-gender">Giới tính</label>
          <select id="cu-gender" className="select" value={f.gender} onChange={set('gender')}>
            <option value="">— Không chọn —</option>
            {GENDER_OPTIONS.map(([v, l]) => <option key={v} value={v}>{l}</option>)}
          </select>
        </div>
        <div className="field">
          <label className="label" htmlFor="cu-dob">Ngày sinh</label>
          <input id="cu-dob" className="input" type="date" value={f.dateOfBirth} onChange={set('dateOfBirth')} />
        </div>
      </form>
    </Dialog>
  );
}

/* ── Chi tiết + chỉnh sửa ──────────────────────────────────────────────── */
function UserDetailDialog({ userId, onClose, onChangeStatus }: {
  userId?: number; onClose: () => void; onChangeStatus: (u: UserResponse, to: UserStatus) => void;
}) {
  const user = useQuery({
    queryKey: ['user', userId],
    queryFn: () => usersApi.get(userId!),
    enabled: userId !== undefined,
  });
  const u = user.data;

  return (
    <Dialog open={userId !== undefined} onClose={onClose} wide
      title={u ? u.fullName : 'Chi tiết tài khoản'}
      actions={u && (
        <>
          {u.status === 'ACTIVE'
            ? <button type="button" className="btn btn-danger" onClick={() => onChangeStatus(u, 'INACTIVE')}>Vô hiệu hoá</button>
            : <button type="button" className="btn btn-outline" onClick={() => onChangeStatus(u, 'ACTIVE')}>Kích hoạt lại</button>}
          <button type="button" className="btn btn-ghost" onClick={onClose}>Đóng</button>
        </>
      )}>
      {user.isLoading ? <SkeletonRows rows={5} />
        : user.isError ? <ErrorBox error={user.error} onRetry={() => user.refetch()} />
        : u && (
          <div className="stack">
            <div className="row" style={{ ['--gap' as string]: '8px' }}>
              <StatusBadge map={userStatus} value={u.status} />
              {u.memberProfile && <span className="badge badge-neutral">{u.memberProfile.memberCode}</span>}
              {u.createdAt && <span className="small muted">Tạo ngày {dmy(u.createdAt)}</span>}
            </div>
            <BasicInfoForm key={`b-${u.userId}`} user={u} />
            {u.roleCode === 'MEMBER' && <MemberSection user={u} />}
            {u.roleCode === 'COACH' && <CoachProfileForm key={`c-${u.userId}`} user={u} />}
          </div>
        )}
    </Dialog>
  );
}

function BasicInfoForm({ user }: { user: UserResponse }) {
  const toast = useToast();
  const invalidate = useInvalidateUsers();
  const [fullName, setFullName] = useState(user.fullName);
  const [email, setEmail] = useState(user.email ?? '');
  const [gender, setGender] = useState(user.gender ?? '');
  const [dob, setDob] = useState(user.dateOfBirth ?? '');

  const m = useMutation({
    mutationFn: () => usersApi.update(user.userId, {
      fullName: fullName.trim(),
      email: email.trim() || undefined,
      gender: gender || undefined,
      dateOfBirth: dob || undefined,
    }),
    onSuccess: () => { toast('Đã lưu thông tin cơ bản.'); invalidate(user.userId); },
    onError: (e) => toast(errorMessage(e), 'error'),
  });
  const dirty = fullName.trim() !== user.fullName || email.trim() !== (user.email ?? '')
    || gender !== (user.gender ?? '') || dob !== (user.dateOfBirth ?? '');

  return (
    <section className="stack" style={{ ['--gap' as string]: '12px' }} aria-labelledby="ud-basic">
      <h3 id="ud-basic" className="card-title" style={{ fontSize: 16 }}>Thông tin cơ bản</h3>
      <form className="form-grid" onSubmit={(e) => { e.preventDefault(); if (dirty && !m.isPending) m.mutate(); }}>
        <div className="field">
          <label className="label" htmlFor="ud-name">Họ tên</label>
          <input id="ud-name" className="input" value={fullName} onChange={(e) => setFullName(e.target.value)} />
        </div>
        <div className="field">
          <label className="label" htmlFor="ud-phone">Số điện thoại</label>
          <input id="ud-phone" className="input" value={user.phone} disabled />
        </div>
        <div className="field">
          <label className="label" htmlFor="ud-email">Email</label>
          <input id="ud-email" className="input" type="email" value={email} onChange={(e) => setEmail(e.target.value)} />
        </div>
        <div className="field">
          <label className="label" htmlFor="ud-gender">Giới tính</label>
          <select id="ud-gender" className="select" value={gender} onChange={(e) => setGender(e.target.value)}>
            <option value="">— Không chọn —</option>
            {GENDER_OPTIONS.map(([v, l]) => <option key={v} value={v}>{l}</option>)}
          </select>
        </div>
        <div className="field">
          <label className="label" htmlFor="ud-dob">Ngày sinh</label>
          <input id="ud-dob" className="input" type="date" value={dob} onChange={(e) => setDob(e.target.value)} />
        </div>
        <div className="field" style={{ justifyContent: 'flex-end' }}>
          <button type="submit" className="btn btn-primary" disabled={!dirty || fullName.trim().length < 2 || m.isPending}>
            {m.isPending && <Spinner />} Lưu thông tin
          </button>
        </div>
      </form>
    </section>
  );
}

function MemberSection({ user }: { user: UserResponse }) {
  const p = user.memberProfile;
  const subs = useQuery({
    queryKey: ['subscriptions', 'member', user.userId],
    queryFn: () => membershipApi.subscriptions({ memberId: user.userId, pageSize: 5 }),
  });

  return (
    <>
      <section className="stack" style={{ ['--gap' as string]: '12px' }} aria-labelledby="ud-mp">
        <h3 id="ud-mp" className="card-title" style={{ fontSize: 16 }}>Hồ sơ tập luyện</h3>
        {!p ? <p className="muted">Chưa có hồ sơ.</p> : (
          <dl className="dl">
            <dt>Mục tiêu</dt><dd>{goalLabel[p.fitnessGoal] ?? p.fitnessGoal}</dd>
            <dt>Trình độ</dt><dd>{levelLabel[p.experienceLevel] ?? p.experienceLevel}</dd>
            <dt>Chiều cao / cân nặng</dt><dd>{p.heightCm ? `${p.heightCm} cm` : '—'} · {p.weightKg ? `${p.weightKg} kg` : '—'}</dd>
            <dt>Liên hệ khẩn cấp</dt><dd>{p.emergencyContact || '—'}</dd>
            <dt>Ghi chú sức khoẻ</dt><dd>{p.medicalNotes || '—'}</dd>
          </dl>
        )}
        <p className="hint" style={{ margin: 0 }}>Hội viên tự cập nhật hồ sơ tập luyện trong trang Tài khoản của mình.</p>
      </section>

      <section className="stack" style={{ ['--gap' as string]: '12px' }} aria-labelledby="ud-subs">
        <h3 id="ud-subs" className="card-title" style={{ fontSize: 16 }}>Gói tập gần đây</h3>
        {subs.isLoading ? <SkeletonRows rows={2} />
          : subs.isError ? <ErrorBox error={subs.error} />
          : !subs.data?.items.length ? <p className="muted" style={{ margin: 0 }}>Chưa đăng ký gói nào.</p>
          : (
            <div className="table-wrap">
              <table className="table">
                <thead><tr><th>Gói</th><th>Thời hạn</th><th className="num">Lượt còn</th><th>Trạng thái</th></tr></thead>
                <tbody>
                  {subs.data.items.map((s) => (
                    <tr key={s.subscriptionId}>
                      <td className="strong">{s.planName}</td>
                      <td className="nowrap">{dmy(s.startDate)} – {dmy(s.endDate)}</td>
                      <td className="num">{s.remainingClasses ?? 'Không giới hạn'}</td>
                      <td><StatusBadge map={subscriptionStatus} value={s.status} /></td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
      </section>
    </>
  );
}

function CoachProfileForm({ user }: { user: UserResponse }) {
  const toast = useToast();
  const invalidate = useInvalidateUsers();
  const cp = user.coachProfile;
  const initialSpecs = parseBenefits(cp?.specialties ?? '[]').join(', ');
  const [specs, setSpecs] = useState(initialSpecs);
  const [years, setYears] = useState(String(cp?.experienceYears ?? 0));
  const [bio, setBio] = useState(cp?.bio ?? '');
  const [certs, setCerts] = useState(cp?.certifications ?? '');

  const yearsNum = Number(years);
  const yearsValid = years.trim() !== '' && Number.isInteger(yearsNum) && yearsNum >= 0 && yearsNum <= 60;
  const dirty = specs !== initialSpecs || yearsNum !== (cp?.experienceYears ?? 0)
    || bio !== (cp?.bio ?? '') || certs !== (cp?.certifications ?? '');

  const m = useMutation({
    mutationFn: () => usersApi.updateCoachProfile(user.userId, {
      specialties: specs.split(',').map((s) => s.trim()).filter(Boolean),
      experienceYears: yearsNum,
      bio,
      certifications: certs,
    }),
    onSuccess: () => { toast('Đã lưu hồ sơ huấn luyện viên.'); invalidate(user.userId); },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  return (
    <section className="stack" style={{ ['--gap' as string]: '12px' }} aria-labelledby="ud-cp">
      <h3 id="ud-cp" className="card-title" style={{ fontSize: 16 }}>Hồ sơ chuyên môn</h3>
      <form className="form-grid" onSubmit={(e) => { e.preventDefault(); if (dirty && yearsValid && !m.isPending) m.mutate(); }}>
        <div className="field" style={{ gridColumn: '1 / -1' }}>
          <label className="label" htmlFor="cp-specs">Chuyên môn</label>
          <input id="cp-specs" className="input" value={specs} onChange={(e) => setSpecs(e.target.value)} placeholder="VD: Yoga, Pilates, Gym" />
          <span className="hint">Phân cách bằng dấu phẩy.</span>
        </div>
        <div className="field">
          <label className="label" htmlFor="cp-years">Số năm kinh nghiệm</label>
          <input id="cp-years" className="input" type="number" min={0} max={60} value={years} onChange={(e) => setYears(e.target.value)} />
          {!yearsValid && <span className="field-error">Nhập số nguyên từ 0 đến 60.</span>}
        </div>
        <div className="field" style={{ gridColumn: '1 / -1' }}>
          <label className="label" htmlFor="cp-certs">Chứng chỉ</label>
          <textarea id="cp-certs" className="input textarea" value={certs} onChange={(e) => setCerts(e.target.value)} maxLength={1000} />
        </div>
        <div className="field" style={{ gridColumn: '1 / -1' }}>
          <label className="label" htmlFor="cp-bio">Giới thiệu</label>
          <textarea id="cp-bio" className="input textarea" value={bio} onChange={(e) => setBio(e.target.value)} maxLength={2000} />
        </div>
        <div className="field" style={{ gridColumn: '1 / -1', alignItems: 'flex-end' }}>
          <button type="submit" className="btn btn-primary" disabled={!dirty || !yearsValid || m.isPending}>
            {m.isPending && <Spinner />} Lưu hồ sơ
          </button>
        </div>
      </form>
    </section>
  );
}

/* ── Xác nhận đổi trạng thái ───────────────────────────────────────────── */
const STATUS_ACTION: Record<UserStatus, { title: string; button: string; note: string; danger: boolean }> = {
  ACTIVE: { title: 'Kích hoạt lại tài khoản', button: 'Kích hoạt', note: 'Người dùng có thể đăng nhập và sử dụng dịch vụ trở lại.', danger: false },
  INACTIVE: { title: 'Vô hiệu hoá tài khoản', button: 'Vô hiệu hoá', note: 'Người dùng sẽ không đăng nhập được nữa. Dữ liệu (gói tập, lịch sử thanh toán, lịch dạy) vẫn được giữ nguyên và có thể kích hoạt lại bất cứ lúc nào.', danger: true },
  LOCKED: { title: 'Khoá tài khoản', button: 'Khoá', note: 'Dùng khi tài khoản có dấu hiệu bị lạm dụng hoặc vi phạm. Người dùng sẽ không đăng nhập được cho tới khi được kích hoạt lại.', danger: true },
};

function StatusDialog({ target, onClose }: { target?: { user: UserResponse; to: UserStatus }; onClose: () => void }) {
  const toast = useToast();
  const invalidate = useInvalidateUsers();
  const [reason, setReason] = useState('');
  const [coachWarning, setCoachWarning] = useState<string>();
  useEffect(() => { if (target) { setReason(''); setCoachWarning(undefined); } }, [target]);
  const a = target ? STATUS_ACTION[target.to] : undefined;

  const m = useMutation({
    mutationFn: () => usersApi.setStatus(target!.user.userId, target!.to, reason.trim(), !!coachWarning),
    onSuccess: (u) => {
      toast(`${u.fullName}: ${userStatus[u.status]?.[0] ?? u.status}.`);
      invalidate(u.userId);
      onClose();
    },
    onError: (e) => {
      // HLV còn buổi dạy sắp tới ⇒ hiện danh sách, bấm lần nữa để xác nhận vẫn khoá.
      if (isApiCode(e, COACH_UPCOMING_SESSIONS)) setCoachWarning(errorMessage(e));
      else toast(errorMessage(e), 'error');
    },
  });

  return (
    <Dialog open={!!target} onClose={onClose} title={a?.title ?? ''}
      actions={<>
        <button type="button" className="btn btn-ghost" onClick={onClose}>Huỷ</button>
        <button type="button" className="btn btn-primary" style={a?.danger ? { background: 'var(--danger)' } : undefined}
          disabled={m.isPending} onClick={() => m.mutate()}>
          {m.isPending && <Spinner />} {coachWarning ? `Vẫn ${a?.button.toLowerCase()}` : a?.button}
        </button>
      </>}>
      {target && a && (
        <>
          <div className={`alert ${a.danger ? 'alert-warn' : 'alert-info'}`}>
            <span><strong>{target.user.fullName}</strong> ({target.user.phone}). {a.note}</span>
          </div>
          {coachWarning && (
            <div className="alert alert-danger">
              <span>{coachWarning} <a href="/admin/classes" target="_blank" rel="noreferrer">Mở Lớp học &amp; lịch</a> để đổi HLV.
                Nếu vẫn tiếp tục, HLV sẽ bị bỏ khỏi vai trò HLV mặc định của các lớp; các buổi đã xếp giữ nguyên để bạn đổi HLV sau.</span>
            </div>
          )}
          <div className="field">
            <label className="label" htmlFor="st-reason">Lý do (lưu vào nhật ký thao tác)</label>
            <input id="st-reason" className="input" maxLength={255} value={reason} onChange={(e) => setReason(e.target.value)} />
          </div>
        </>
      )}
    </Dialog>
  );
}
