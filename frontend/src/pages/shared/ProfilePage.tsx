import { useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { KeyRound, Mail, Phone, Save, ShieldCheck, UserRound } from 'lucide-react';
import { usersApi } from '../../api/endpoints';
import { errorMessage } from '../../api/client';
import { authStore, useAuth } from '../../auth/authStore';
import { Badge, ErrorBox, Skeleton, Spinner, useToast } from '../../components/ui';
import { dmy, initials } from '../../lib/format';
import type { RoleCode, UpdateMemberProfileRequest, UserResponse } from '../../api/types';

const ROLE_LABEL: Record<RoleCode, string> = {
  ADMIN: 'Quản trị viên hệ thống',
  CENTER_MANAGER: 'Quản lý trung tâm',
  RECEPTIONIST: 'Lễ tân',
  COACH: 'Huấn luyện viên',
  MEMBER: 'Hội viên',
};

const GENDER_OPTIONS = [
  { value: 'MALE', label: 'Nam' },
  { value: 'FEMALE', label: 'Nữ' },
  { value: 'OTHER', label: 'Khác' },
];

const GOAL_OPTIONS = [
  { value: 'WEIGHT_LOSS', label: 'Giảm cân' },
  { value: 'MUSCLE_GAIN', label: 'Tăng cơ' },
  { value: 'ENDURANCE', label: 'Sức bền' },
  { value: 'FLEXIBILITY', label: 'Dẻo dai' },
  { value: 'REHAB', label: 'Phục hồi' },
  { value: 'GENERAL_FITNESS', label: 'Thể lực chung' },
];

const LEVEL_OPTIONS = [
  { value: 'BEGINNER', label: 'Mới bắt đầu' },
  { value: 'INTERMEDIATE', label: 'Trung cấp' },
  { value: 'ADVANCED', label: 'Nâng cao' },
];

export default function ProfilePage() {
  const auth = useAuth()!;
  const me = useQuery({ queryKey: ['me'], queryFn: usersApi.me });

  return (
    <main className="page">
      <div className="page-head">
        <div>
          <h1 className="page-title">Thông tin cá nhân</h1>
          <p className="page-sub">Xem và cập nhật hồ sơ tài khoản của bạn.</p>
        </div>
      </div>

      {me.isLoading ? (
        <div className="card stack">
          <Skeleton h={28} w="40%" />
          <Skeleton h={18} w="60%" />
          <Skeleton h={120} />
        </div>
      ) : me.isError ? (
        <ErrorBox error={me.error} onRetry={() => me.refetch()} />
      ) : me.data ? (
        <>
          <ProfileSummary user={me.data} />
          <BasicInfoForm user={me.data} />
          {me.data.roleCode === 'MEMBER' && <MemberProfileForm user={me.data} />}
          <ChangePasswordForm />
        </>
      ) : null}

      <p className="small muted" style={{ margin: 0 }}>Đang đăng nhập với {auth.user.email || auth.user.phone}.</p>
    </main>
  );
}

function ProfileSummary({ user }: { user: UserResponse }) {
  return (
    <section className="card" aria-label="Tóm tắt tài khoản">
      <div className="row" style={{ ['--gap' as string]: '16px', flexWrap: 'nowrap' }}>
        <span className="avatar" style={{ width: 56, height: 56, fontSize: 20 }}>{initials(user.fullName)}</span>
        <div style={{ minWidth: 0, flex: 1 }}>
          <div className="row" style={{ ['--gap' as string]: '8px' }}>
            <span style={{ fontSize: 20, fontWeight: 800 }}>{user.fullName}</span>
            <Badge tone="info">{ROLE_LABEL[user.roleCode]}</Badge>
          </div>
          <div className="small muted" style={{ marginTop: 4 }}>
            {user.memberProfile?.memberCode ? `Mã hội viên: ${user.memberProfile.memberCode}` : `Mã người dùng: #${user.userId}`}
          </div>
        </div>
        <Badge tone={user.status === 'ACTIVE' ? 'success' : 'neutral'}>{user.status === 'ACTIVE' ? 'Đang hoạt động' : user.status}</Badge>
      </div>
      <div className="grid-auto" style={{ marginTop: 18, ['--min' as string]: '220px' }}>
        <ReadRow icon={<Phone size={16} aria-hidden="true" />} label="Số điện thoại" value={user.phone || '—'} />
        <ReadRow icon={<Mail size={16} aria-hidden="true" />} label="Email" value={user.email || 'Chưa cập nhật'} />
        <ReadRow icon={<ShieldCheck size={16} aria-hidden="true" />} label="Ngày tham gia" value={user.createdAt ? dmy(user.createdAt) : '—'} />
      </div>
    </section>
  );
}

function ReadRow({ icon, label, value }: { icon: React.ReactNode; label: string; value: string }) {
  return (
    <div className="field">
      <span className="eyebrow" style={{ display: 'flex', alignItems: 'center', gap: 6 }}>{icon} {label}</span>
      <span className="strong">{value}</span>
    </div>
  );
}

function BasicInfoForm({ user }: { user: UserResponse }) {
  const toast = useToast();
  const qc = useQueryClient();
  const [fullName, setFullName] = useState(user.fullName);
  const [email, setEmail] = useState(user.email ?? '');
  const [gender, setGender] = useState(user.gender ?? '');
  const [dateOfBirth, setDateOfBirth] = useState(user.dateOfBirth ?? '');

  const save = useMutation({
    mutationFn: () => usersApi.updateMe({
      fullName: fullName.trim(),
      email: email.trim() || null,
      gender: gender || null,
      dateOfBirth: dateOfBirth || null,
    }),
    onSuccess: (res) => {
      qc.setQueryData(['me'], res);
      const current = authStore.get();
      if (current) {
        authStore.set({ ...current, user: { ...current.user, fullName: res.fullName, email: res.email ?? current.user.email } });
      }
      toast('Đã lưu thông tin cá nhân.');
    },
  });

  function submit(e: FormEvent) {
    e.preventDefault();
    if (fullName.trim().length < 2) return toast('Họ tên cần ít nhất 2 ký tự.');
    save.mutate();
  }

  return (
    <form className="card stack" onSubmit={submit} noValidate aria-label="Thông tin cá nhân">
      <h2 className="card-title" style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
        <UserRound size={18} aria-hidden="true" /> Thông tin cơ bản
      </h2>
      {save.isError && <div className="alert alert-danger" role="alert">{errorMessage(save.error)}</div>}
      <div className="grid-auto" style={{ ['--min' as string]: '240px' }}>
        <div className="field">
          <label className="label" htmlFor="p-fullname">Họ và tên</label>
          <input id="p-fullname" className="input" value={fullName} onChange={(e) => setFullName(e.target.value)} autoComplete="name" />
        </div>
        <div className="field">
          <label className="label" htmlFor="p-email">Email</label>
          <input id="p-email" className="input" type="email" value={email} onChange={(e) => setEmail(e.target.value)} autoComplete="email" />
        </div>
        <div className="field">
          <label className="label" htmlFor="p-gender">Giới tính</label>
          <select id="p-gender" className="select" value={gender} onChange={(e) => setGender(e.target.value)}>
            <option value="">Chưa chọn</option>
            {GENDER_OPTIONS.map((o) => <option key={o.value} value={o.value}>{o.label}</option>)}
          </select>
        </div>
        <div className="field">
          <label className="label" htmlFor="p-dob">Ngày sinh</label>
          <input id="p-dob" className="input" type="date" value={dateOfBirth} onChange={(e) => setDateOfBirth(e.target.value)} />
        </div>
      </div>
      <div className="row" style={{ justifyContent: 'flex-end' }}>
        <button type="submit" className="btn btn-primary" disabled={save.isPending}>
          {save.isPending ? <Spinner /> : <Save size={18} aria-hidden="true" />} Lưu thay đổi
        </button>
      </div>
    </form>
  );
}

function MemberProfileForm({ user }: { user: UserResponse }) {
  const toast = useToast();
  const qc = useQueryClient();
  const p = user.memberProfile;
  const [fitnessGoal, setFitnessGoal] = useState(p?.fitnessGoal ?? '');
  const [experienceLevel, setExperienceLevel] = useState(p?.experienceLevel ?? '');
  const [heightCm, setHeightCm] = useState(p?.heightCm != null ? String(p.heightCm) : '');
  const [weightKg, setWeightKg] = useState(p?.weightKg != null ? String(p.weightKg) : '');
  const [emergencyContact, setEmergencyContact] = useState(p?.emergencyContact ?? '');
  const [medicalNotes, setMedicalNotes] = useState(p?.medicalNotes ?? '');

  const save = useMutation({
    mutationFn: () => {
      const body: UpdateMemberProfileRequest = {
        fitnessGoal: fitnessGoal || null,
        experienceLevel: experienceLevel || null,
        heightCm: heightCm.trim() ? Number(heightCm) : null,
        weightKg: weightKg.trim() ? Number(weightKg) : null,
        emergencyContact: emergencyContact.trim() || null,
        medicalNotes: medicalNotes.trim() || null,
      };
      return usersApi.updateMemberProfile(body);
    },
    onSuccess: (res) => {
      qc.setQueryData(['me'], res);
      toast('Đã lưu hồ sơ hội viên.');
    },
  });

  function submit(e: FormEvent) {
    e.preventDefault();
    save.mutate();
  }

  return (
    <form className="card stack" onSubmit={submit} noValidate aria-label="Hồ sơ hội viên">
      <h2 className="card-title">Hồ sơ hội viên</h2>
      <p className="small muted" style={{ margin: 0 }}>Giúp huấn luyện viên hiểu rõ mục tiêu và thể trạng của bạn hơn.</p>
      {save.isError && <div className="alert alert-danger" role="alert">{errorMessage(save.error)}</div>}
      <div className="grid-auto" style={{ ['--min' as string]: '240px' }}>
        <div className="field">
          <label className="label" htmlFor="mp-goal">Mục tiêu tập luyện</label>
          <select id="mp-goal" className="select" value={fitnessGoal} onChange={(e) => setFitnessGoal(e.target.value)}>
            <option value="">Chưa chọn</option>
            {GOAL_OPTIONS.map((o) => <option key={o.value} value={o.value}>{o.label}</option>)}
          </select>
        </div>
        <div className="field">
          <label className="label" htmlFor="mp-level">Trình độ</label>
          <select id="mp-level" className="select" value={experienceLevel} onChange={(e) => setExperienceLevel(e.target.value)}>
            <option value="">Chưa chọn</option>
            {LEVEL_OPTIONS.map((o) => <option key={o.value} value={o.value}>{o.label}</option>)}
          </select>
        </div>
        <div className="field">
          <label className="label" htmlFor="mp-height">Chiều cao (cm)</label>
          <input id="mp-height" className="input" type="number" min={50} max={260} value={heightCm} onChange={(e) => setHeightCm(e.target.value)} />
        </div>
        <div className="field">
          <label className="label" htmlFor="mp-weight">Cân nặng (kg)</label>
          <input id="mp-weight" className="input" type="number" min={20} max={300} value={weightKg} onChange={(e) => setWeightKg(e.target.value)} />
        </div>
        <div className="field">
          <label className="label" htmlFor="mp-emergency">Liên hệ khẩn cấp</label>
          <input id="mp-emergency" className="input" value={emergencyContact} onChange={(e) => setEmergencyContact(e.target.value)} />
        </div>
      </div>
      <div className="field">
        <label className="label" htmlFor="mp-notes">Lưu ý y tế</label>
        <textarea id="mp-notes" className="input" style={{ height: 'auto', minHeight: 90, paddingTop: 12, paddingBottom: 12 }}
          value={medicalNotes} onChange={(e) => setMedicalNotes(e.target.value)} />
      </div>
      <div className="row" style={{ justifyContent: 'flex-end' }}>
        <button type="submit" className="btn btn-primary" disabled={save.isPending}>
          {save.isPending ? <Spinner /> : <Save size={18} aria-hidden="true" />} Lưu hồ sơ
        </button>
      </div>
    </form>
  );
}

function ChangePasswordForm() {
  const toast = useToast();
  const [currentPassword, setCurrentPassword] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');
  const [error, setError] = useState('');

  const save = useMutation({
    mutationFn: () => usersApi.changePassword({ currentPassword, newPassword }),
    onSuccess: () => {
      setCurrentPassword(''); setNewPassword(''); setConfirmPassword(''); setError('');
      toast('Đã đổi mật khẩu thành công.');
    },
    onError: (err) => setError(errorMessage(err)),
  });

  function submit(e: FormEvent) {
    e.preventDefault();
    setError('');
    if (newPassword.length < 6) return setError('Mật khẩu mới cần ít nhất 6 ký tự.');
    if (newPassword !== confirmPassword) return setError('Mật khẩu xác nhận không khớp.');
    save.mutate();
  }

  return (
    <form className="card stack" onSubmit={submit} noValidate aria-label="Đổi mật khẩu">
      <h2 className="card-title" style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
        <KeyRound size={18} aria-hidden="true" /> Đổi mật khẩu
      </h2>
      {error && <div className="alert alert-danger" role="alert">{error}</div>}
      <div className="grid-auto" style={{ ['--min' as string]: '240px' }}>
        <div className="field">
          <label className="label" htmlFor="cp-current">Mật khẩu hiện tại</label>
          <input id="cp-current" className="input" type="password" autoComplete="current-password"
            value={currentPassword} onChange={(e) => setCurrentPassword(e.target.value)} />
        </div>
        <div className="field">
          <label className="label" htmlFor="cp-new">Mật khẩu mới</label>
          <input id="cp-new" className="input" type="password" autoComplete="new-password"
            value={newPassword} onChange={(e) => setNewPassword(e.target.value)} />
        </div>
        <div className="field">
          <label className="label" htmlFor="cp-confirm">Xác nhận mật khẩu mới</label>
          <input id="cp-confirm" className="input" type="password" autoComplete="new-password"
            value={confirmPassword} onChange={(e) => setConfirmPassword(e.target.value)} />
        </div>
      </div>
      <div className="row" style={{ justifyContent: 'flex-end' }}>
        <button type="submit" className="btn btn-primary" disabled={save.isPending}>
          {save.isPending ? <Spinner /> : <KeyRound size={18} aria-hidden="true" />} Đổi mật khẩu
        </button>
      </div>
    </form>
  );
}
