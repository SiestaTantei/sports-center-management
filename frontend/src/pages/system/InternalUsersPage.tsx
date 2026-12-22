import { useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Lock, Search, ShieldCheck, Unlock, UserPlus } from 'lucide-react';
import { adminUsersApi } from '../../api/endpoints';
import { COACH_UPCOMING_SESSIONS, errorMessage, isApiCode } from '../../api/client';
import { useAuth } from '../../auth/authStore';
import type { InternalRoleCode, InternalUser, UserStatus } from '../../api/types';
import { dmyhm, initials } from '../../lib/format';
import { Pager } from '../../components/Pager';
import { Badge, Dialog, Empty, ErrorBox, SkeletonRows, Spinner, useDebounced, useToast } from '../../components/ui';
import { PageHeader } from '../../components/kit';

const INTERNAL_ROLES: { code: InternalRoleCode; label: string; tone: string }[] = [
  { code: 'CENTER_MANAGER', label: 'Quản lý trung tâm', tone: 'lime' },
  { code: 'COACH', label: 'Huấn luyện viên (Coach)', tone: 'info' },
  { code: 'RECEPTIONIST', label: 'Nhân viên Lễ tân', tone: 'neutral' },
];

const STATUS_MAP: Record<UserStatus, { label: string; tone: string }> = {
  ACTIVE: { label: 'Đang hoạt động', tone: 'success' },
  LOCKED: { label: 'Đã khoá', tone: 'danger' },
  INACTIVE: { label: 'Vô hiệu hoá', tone: 'neutral' },
};

function parseSpecialties(json?: string | null): string[] {
  if (!json) return [];
  try {
    const arr = JSON.parse(json);
    return Array.isArray(arr) ? arr.map(String) : [];
  } catch {
    return [];
  }
}

export default function InternalUsersPage() {
  const auth = useAuth()!;
  const qc = useQueryClient();
  const toast = useToast();

  const [keyword, setKeyword] = useState('');
  const [role, setRole] = useState<InternalRoleCode | ''>('');
  const [status, setStatus] = useState<UserStatus | ''>('');
  const [page, setPage] = useState(1);
  const kw = useDebounced(keyword.trim(), 280);

  const [creating, setCreating] = useState(false);
  const [statusTarget, setStatusTarget] = useState<{ user: InternalUser; nextStatus: UserStatus }>();
  const [reason, setReason] = useState('');
  const [coachWarning, setCoachWarning] = useState<string>();
  const closeStatus = () => { setStatusTarget(undefined); setReason(''); setCoachWarning(undefined); };

  const list = useQuery({
    queryKey: ['admin-internal-users', kw, role, status, page],
    queryFn: () => adminUsersApi.list({ keyword: kw || undefined, role, status, page, pageSize: 15 }),
    placeholderData: (p) => p,
  });

  const updateStatus = useMutation({
    mutationFn: () => adminUsersApi.setStatus(statusTarget!.user.userId, statusTarget!.nextStatus, reason.trim() || undefined, !!coachWarning),
    onSuccess: (u) => {
      toast(`Đã chuyển trạng thái ${u.fullName} sang ${u.status}`);
      closeStatus();
      qc.invalidateQueries({ queryKey: ['admin-internal-users'] });
    },
    onError: (e) => {
      if (isApiCode(e, COACH_UPCOMING_SESSIONS)) setCoachWarning(errorMessage(e));
      else toast(errorMessage(e), 'error');
    },
  });

  return (
    <main className="page">
      <PageHeader
        title="Quản lý Tài khoản Nội bộ"
        description={<>Tạo & quản lý tài khoản nhân sự (Quản lý, HLV, Lễ tân) · đang đăng nhập: <strong>{auth.user.fullName}</strong> (#{auth.user.userId}).</>}
        actions={<button type="button" className="btn btn-primary" onClick={() => setCreating(true)}>
          <UserPlus size={18} aria-hidden="true" /> Tạo tài khoản nội bộ
        </button>}
      />

      <div className="row">
        <div style={{ position: 'relative', flex: '1 1 280px' }}>
          <Search size={18} aria-hidden="true" style={{ position: 'absolute', left: 14, top: 14, color: 'var(--muted)' }} />
          <input
            className="input"
            style={{ paddingLeft: 42 }}
            placeholder="Tìm theo họ tên, email hoặc số điện thoại…"
            value={keyword}
            onChange={(e) => { setKeyword(e.target.value); setPage(1); }}
          />
        </div>

        <select
          className="select"
          style={{ width: 'auto' }}
          value={role}
          onChange={(e) => { setRole(e.target.value as InternalRoleCode | ''); setPage(1); }}
        >
          <option value="">Tất cả vai trò nội bộ</option>
          {INTERNAL_ROLES.map((r) => (
            <option key={r.code} value={r.code}>{r.label} ({r.code})</option>
          ))}
        </select>

        <div className="segmented" role="group" aria-label="Trạng thái tài khoản">
          {([
            ['', 'Tất cả'],
            ['ACTIVE', 'Hoạt động'],
            ['LOCKED', 'Đã khoá'],
            ['INACTIVE', 'Vô hiệu'],
          ] as const).map(([v, l]) => (
            <button key={l} type="button" aria-pressed={status === v} onClick={() => { setStatus(v); setPage(1); }}>
              {l}
            </button>
          ))}
        </div>
      </div>

      <section className="card card-tight" aria-label="Danh sách tài khoản nội bộ">
        {list.isLoading ? <div style={{ padding: 16 }}><SkeletonRows rows={5} /></div>
          : list.isError ? <div style={{ padding: 16 }}><ErrorBox error={list.error} onRetry={() => list.refetch()} /></div>
          : !list.data?.items.length ? (
            <Empty title="Không có tài khoản nội bộ khớp bộ lọc" icon={<ShieldCheck size={36} aria-hidden="true" />} />
          ) : (
            <>
              <div className="table-wrap">
                <table className="table">
                  <thead>
                    <tr>
                      <th>Tài khoản</th>
                      <th>Vai trò</th>
                      <th>Hồ sơ chuyên môn (Coach)</th>
                      <th>Người tạo (CreatedBy)</th>
                      <th>Ngày tạo</th>
                      <th>Trạng thái</th>
                      <th className="right">Kiểm soát</th>
                    </tr>
                  </thead>
                  <tbody>
                    {list.data.items.map((u) => {
                      const roleMeta = INTERNAL_ROLES.find((r) => r.code === u.roleCode);
                      const stMeta = STATUS_MAP[u.status] ?? { label: u.status, tone: 'neutral' };
                      const isSelf = u.userId === auth.user.userId;
                      const specs = parseSpecialties(u.coachProfile?.specialties);

                      return (
                        <tr key={u.userId}>
                          <td>
                            <div className="row" style={{ ['--gap' as string]: '12px', flexWrap: 'nowrap' }}>
                              <span className="avatar avatar-soft" style={{ width: 34, height: 34, fontSize: 12 }}>
                                {initials(u.fullName)}
                              </span>
                              <div>
                                <div className="strong">
                                  {u.fullName} <span className="mono muted small">#{u.userId}</span>
                                </div>
                                <div className="small muted">{u.email} · {u.phone}</div>
                              </div>
                            </div>
                          </td>
                          <td>
                            <Badge tone={roleMeta?.tone ?? 'neutral'}>{roleMeta?.label ?? u.roleCode}</Badge>
                          </td>
                          <td>
                            {u.roleCode === 'COACH' && u.coachProfile ? (
                              <div className="small">
                                <div>
                                  <strong>{u.coachProfile.experienceYears} năm KN</strong>
                                  {specs.length > 0 && ` · ${specs.join(', ')}`}
                                </div>
                                {u.coachProfile.bio && (
                                  <div className="muted" style={{ maxWidth: 220, overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>
                                    {u.coachProfile.bio}
                                  </div>
                                )}
                              </div>
                            ) : (
                              <span className="muted small">—</span>
                            )}
                          </td>
                          <td>
                            {u.createdBy ? (
                              <div className="small">
                                <div className="strong">{u.createdByName ?? `#${u.createdBy}`}</div>
                                {u.createdByEmail && <div className="muted">{u.createdByEmail}</div>}
                              </div>
                            ) : (
                              <span className="badge badge-neutral">Root / Seed gốc</span>
                            )}
                          </td>
                          <td className="small muted nowrap">{dmyhm(u.createdAt)}</td>
                          <td>
                            <Badge tone={stMeta.tone}>{stMeta.label}</Badge>
                          </td>
                          <td className="right">
                            {isSelf ? (
                              <span className="small muted">Tài khoản của bạn</span>
                            ) : u.status === 'ACTIVE' ? (
                              <button
                                type="button"
                                className="btn btn-sm btn-outline"
                                onClick={() => setStatusTarget({ user: u, nextStatus: 'LOCKED' })}
                              >
                                <Lock size={14} /> Khoá TK
                              </button>
                            ) : (
                              <button
                                type="button"
                                className="btn btn-sm btn-primary"
                                onClick={() => setStatusTarget({ user: u, nextStatus: 'ACTIVE' })}
                              >
                                <Unlock size={14} /> Mở khoá
                              </button>
                            )}
                          </td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </div>
              <div style={{ padding: '8px 16px 16px' }}>
                <Pager page={page} totalPages={list.data.pagination.totalPages} onPage={setPage} />
              </div>
            </>
          )}
      </section>

      {creating && (
        <CreateInternalUserDialog
          onClose={() => setCreating(false)}
          onCreated={(created) => {
            setCreating(false);
            toast(`Đã tạo tài khoản ${created.roleCode}: ${created.fullName} (${created.email})`);
            qc.invalidateQueries({ queryKey: ['admin-internal-users'] });
            qc.invalidateQueries({ queryKey: ['audit-logs'] });
          }}
        />
      )}

      {statusTarget && (
        <Dialog
          open
          onClose={closeStatus}
          title={
            statusTarget.nextStatus === 'LOCKED'
              ? `Khoá tài khoản · ${statusTarget.user.fullName}`
              : `Mở khoá tài khoản · ${statusTarget.user.fullName}`
          }
          actions={
            <>
              <button type="button" className="btn btn-ghost" onClick={closeStatus}>
                Huỷ
              </button>
              <button
                type="button"
                className="btn btn-primary"
                disabled={updateStatus.isPending}
                onClick={() => updateStatus.mutate()}
              >
                {updateStatus.isPending && <Spinner />} {coachWarning ? 'Vẫn khoá' : 'Xác nhận'}
              </button>
            </>
          }
        >
          <div className="stack" style={{ ['--gap' as string]: '12px' }}>
            {coachWarning && (
              <div className="alert alert-danger">
                <span>{coachWarning} <a href="/admin/classes" target="_blank" rel="noreferrer">Mở Lớp học &amp; lịch</a> để đổi HLV.
                  Nếu vẫn khoá, HLV sẽ bị bỏ khỏi vai trò HLV mặc định của các lớp.</span>
              </div>
            )}
            <p className="small muted" style={{ margin: 0 }}>
              {statusTarget.nextStatus === 'LOCKED'
                ? 'Tài khoản bị khoá sẽ lập tức bị chặn đăng nhập và không thể làm mới JWT token.'
                : 'Tài khoản sẽ được khôi phục trạng thái ACTIVE và có thể đăng nhập lại ngay.'}
            </p>
            <div className="field">
              <label className="label" htmlFor="st-reason">Lý do (lưu vào Audit Log)</label>
              <input
                id="st-reason"
                className="input"
                placeholder="VD: Tạm khoá bảo mật / Kích hoạt lại nhân sự…"
                value={reason}
                onChange={(e) => setReason(e.target.value)}
              />
            </div>
          </div>
        </Dialog>
      )}
    </main>
  );
}

function CreateInternalUserDialog({
  onClose,
  onCreated,
}: {
  onClose: () => void;
  onCreated: (u: InternalUser) => void;
}) {
  const toast = useToast();
  const [role, setRole] = useState<InternalRoleCode>('COACH');
  const [fullName, setFullName] = useState('');
  const [email, setEmail] = useState('');
  const [phone, setPhone] = useState('');
  const [password, setPassword] = useState('Password@123');
  const [gender, setGender] = useState('MALE');
  const [dateOfBirth, setDateOfBirth] = useState('');

  // Dữ liệu riêng của Coach (lưu 1-1 trong cùng transaction)
  const [specialtiesText, setSpecialtiesText] = useState('');
  const [experienceYears, setExperienceYears] = useState(2);
  const [certifications, setCertifications] = useState('');
  const [bio, setBio] = useState('');

  const create = useMutation({
    mutationFn: () => {
      const specialties = specialtiesText
        .split(',')
        .map((s) => s.trim())
        .filter(Boolean);

      return adminUsersApi.create({
        fullName: fullName.trim(),
        email: email.trim(),
        phone: phone.trim(),
        password,
        role,
        gender,
        dateOfBirth: dateOfBirth || undefined,
        coachProfile: role === 'COACH'
          ? {
              specialties,
              experienceYears: Number(experienceYears) || 0,
              certifications: certifications.trim() || undefined,
              bio: bio.trim() || undefined,
            }
          : undefined,
      });
    },
    onSuccess: onCreated,
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const submit = (e: FormEvent) => {
    e.preventDefault();
    if (!fullName.trim() || !email.trim() || !phone.trim() || !password) {
      toast('Vui lòng điền đầy đủ Họ tên, Email, SĐT và Mật khẩu.', 'error');
      return;
    }
    create.mutate();
  };

  return (
    <Dialog
      open
      onClose={onClose}
      title="Tạo tài khoản nội bộ mới"
      actions={
        <>
          <button type="button" className="btn btn-ghost" onClick={onClose}>Huỷ</button>
          <button type="submit" form="internal-user-form" className="btn btn-primary" disabled={create.isPending}>
            {create.isPending && <Spinner />} Tạo tài khoản
          </button>
        </>
      }
    >
      <form id="internal-user-form" onSubmit={submit} className="stack" style={{ ['--gap' as string]: '12px' }}>
        <div className="field">
          <span className="label">Vai trò cần cấp quyền *</span>
          <div className="grid-auto" style={{ ['--min' as string]: '160px', gap: 8 }}>
            {INTERNAL_ROLES.map((r) => (
              <button
                key={r.code}
                type="button"
                className="choice"
                aria-pressed={role === r.code}
                onClick={() => setRole(r.code)}
              >
                <span className="strong">{r.label}</span>
                <span className="mono small muted">{r.code}</span>
              </button>
            ))}
          </div>
        </div>

        <div className="row" style={{ ['--gap' as string]: '12px' }}>
          <div className="field" style={{ flex: '1 1 200px' }}>
            <label className="label" htmlFor="iu-name">Họ và tên *</label>
            <input id="iu-name" className="input" required value={fullName} onChange={(e) => setFullName(e.target.value)} placeholder="VD: Trần Quản Trị" />
          </div>
          <div className="field" style={{ flex: '1 1 160px' }}>
            <label className="label" htmlFor="iu-phone">Số điện thoại (Unique) *</label>
            <input id="iu-phone" className="input" required value={phone} onChange={(e) => setPhone(e.target.value)} placeholder="0908111222" />
          </div>
        </div>

        <div className="row" style={{ ['--gap' as string]: '12px' }}>
          <div className="field" style={{ flex: '1 1 220px' }}>
            <label className="label" htmlFor="iu-email">Email đăng nhập (Unique) *</label>
            <input id="iu-email" className="input" type="email" required value={email} onChange={(e) => setEmail(e.target.value)} placeholder="admin2@nexussport.vn" />
          </div>
          <div className="field" style={{ flex: '1 1 160px' }}>
            <label className="label" htmlFor="iu-pass">Mật khẩu khởi tạo *</label>
            <input id="iu-pass" className="input" type="text" required minLength={6} value={password} onChange={(e) => setPassword(e.target.value)} />
          </div>
        </div>

        <div className="row" style={{ ['--gap' as string]: '12px' }}>
          <div className="field" style={{ flex: 1 }}>
            <label className="label" htmlFor="iu-gender">Giới tính</label>
            <select id="iu-gender" className="select" value={gender} onChange={(e) => setGender(e.target.value)}>
              <option value="MALE">Nam</option>
              <option value="FEMALE">Nữ</option>
              <option value="OTHER">Khác</option>
            </select>
          </div>
          <div className="field" style={{ flex: 1 }}>
            <label className="label" htmlFor="iu-dob">Ngày sinh</label>
            <input id="iu-dob" className="input" type="date" value={dateOfBirth} onChange={(e) => setDateOfBirth(e.target.value)} />
          </div>
        </div>

        {role === 'COACH' && (
          <div className="stack" style={{ ['--gap' as string]: '12px', padding: 12, borderRadius: 10, background: 'var(--surface-2)', border: '1px solid var(--line)' }}>
            <span className="strong small">Hồ sơ Huấn luyện viên (Lưu nguyên tử 1-1 cùng Transaction với Users)</span>
            <div className="row" style={{ ['--gap' as string]: '12px' }}>
              <div className="field" style={{ flex: '2 1 200px' }}>
                <label className="label" htmlFor="cp-spec">Chuyên môn (cách nhau dấu phẩy)</label>
                <input id="cp-spec" className="input" value={specialtiesText} onChange={(e) => setSpecialtiesText(e.target.value)} placeholder="VD: Yoga, Pilates, HIIT" />
              </div>
              <div className="field" style={{ flex: '1 1 110px' }}>
                <label className="label" htmlFor="cp-exp">Số năm KN</label>
                <input id="cp-exp" className="input" type="number" min={0} max={60} value={experienceYears} onChange={(e) => setExperienceYears(Number(e.target.value))} />
              </div>
            </div>
            <div className="field">
              <label className="label" htmlFor="cp-cert">Chứng chỉ</label>
              <input id="cp-cert" className="input" value={certifications} onChange={(e) => setCertifications(e.target.value)} placeholder="VD: NASM-CPT, RYT-200" />
            </div>
            <div className="field">
              <label className="label" htmlFor="cp-bio">Giới thiệu / Mô tả HLV</label>
              <textarea
                id="cp-bio"
                className="input"
                style={{ minHeight: 68, paddingTop: 8 }}
                value={bio}
                onChange={(e) => setBio(e.target.value)}
                placeholder="Kinh nghiệm giảng dạy và thế mạnh chuyên môn…"
              />
            </div>
          </div>
        )}
      </form>
    </Dialog>
  );
}