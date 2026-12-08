import { useEffect, useState, type CSSProperties, type ReactNode } from 'react';
import { Link, NavLink, Navigate, Outlet, useLocation, useNavigate } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import {
  BarChart3, Bell, CalendarCheck2, CalendarDays, ClipboardList, CreditCard, Dumbbell, FileText, Home, LayoutGrid, LifeBuoy,
  LogOut, Menu, Package, QrCode, Receipt, ShieldCheck, Trophy, UserRound, Users, Wallet, X, type LucideIcon,
} from 'lucide-react';
import { authStore, homeFor, useAuth } from '../auth/authStore';
import { authApi, notificationsApi } from '../api/endpoints';
import type { RoleCode } from '../api/types';
import { BrandMark } from './ui';
import { initials } from '../lib/format';

type NavItem = { to: string; label: string; icon: LucideIcon; end?: boolean };

const NOTIF_BADGE_STYLE: CSSProperties = {
  marginLeft: 6, minWidth: 18, height: 18, padding: '0 5px', borderRadius: 9,
  background: '#e41e3f', color: '#fff', fontSize: 11, fontWeight: 800, lineHeight: '18px',
  textAlign: 'center', display: 'inline-block',
};

function UnreadBadge({ count }: { count: number }) {
  if (count <= 0) return null;
  return <span style={NOTIF_BADGE_STYLE} aria-label={`${count} thông báo chưa đọc`}>{count > 99 ? '99+' : count}</span>;
}

function useUnreadCount(enabled: boolean) {
  const q = useQuery({
    queryKey: ['unread-notifs'],
    queryFn: notificationsApi.unreadCount,
    enabled,
    refetchInterval: 20000,
    refetchOnWindowFocus: true,
    retry: false,
  });
  return q.data ?? 0;
}

const NOTIF_PATHS = new Set(['/coach/notifications', '/desk/notifications', '/admin/notifications']);

const STAFF_NAV: Record<Exclude<RoleCode, 'MEMBER'>, { title: string; items: NavItem[] }> = {
  ADMIN: {
    title: 'System Admin',
    items: [
      { to: '/system', label: 'Tài khoản nội bộ', icon: ShieldCheck, end: true },
      { to: '/system/audit-logs', label: 'Nhật ký hệ thống', icon: FileText },
      { to: '/system/profile', label: 'Tài khoản cá nhân', icon: UserRound },
    ],
  },
  CENTER_MANAGER: {
    title: 'Quản lý',
    items: [
      { to: '/admin', label: 'Tổng quan', icon: BarChart3, end: true },
      { to: '/admin/payments', label: 'Giao dịch & hoàn tiền', icon: Receipt },
      { to: '/admin/plans', label: 'Gói thành viên', icon: Package },
      { to: '/admin/sports', label: 'Bộ môn', icon: Trophy },
      { to: '/admin/classes', label: 'Lớp học & lịch', icon: CalendarDays },
      { to: '/admin/members', label: 'Hội viên', icon: Users },
      { to: '/admin/coaches', label: 'Huấn luyện viên', icon: Dumbbell },
      { to: '/desk/checkin', label: 'Điểm danh quầy', icon: QrCode },
      { to: '/desk/members', label: 'Hội viên & gói tập', icon: Users },
      { to: '/desk', label: 'Thu tiền tại quầy', icon: Wallet, end: true },
      { to: '/desk/schedule', label: 'Đặt chỗ & điểm danh', icon: CalendarCheck2 },
      { to: '/desk/support', label: 'Yêu cầu hỗ trợ', icon: LifeBuoy },
      { to: '/admin/notifications', label: 'Thông báo', icon: Bell },
      { to: '/admin/audit-logs', label: 'Nhật ký hệ thống', icon: FileText },
      { to: '/admin/profile', label: 'Tài khoản', icon: UserRound },
    ],
  },
  RECEPTIONIST: {
    title: 'Lễ tân',
    items: [
      { to: '/desk/checkin', label: 'Điểm danh Check-in', icon: QrCode },
      { to: '/desk/members', label: 'Hội viên & Gói tập', icon: Users },
      { to: '/desk/schedule', label: 'Lịch & Đặt lớp', icon: CalendarDays },
      { to: '/desk', label: 'Thu tiền & Hoá đơn', icon: Wallet, end: true },
      { to: '/desk/payments', label: 'Giao dịch đã thu', icon: Receipt },
      { to: '/desk/support', label: 'Yêu cầu hỗ trợ', icon: LifeBuoy },
      { to: '/desk/notifications', label: 'Thông báo', icon: Bell },
      { to: '/desk/profile', label: 'Tài khoản', icon: UserRound },
    ],
  },
  COACH: {
    title: 'HLV',
    items: [
      { to: '/coach', label: 'Lịch dạy', icon: CalendarDays, end: true },
      { to: '/coach/roster', label: 'Lớp & học viên', icon: Users },
      { to: '/coach/teaching', label: 'Điểm danh & kết quả', icon: ClipboardList },
      { to: '/coach/workout-plans', label: 'Kế hoạch tập', icon: Dumbbell },
      { to: '/coach/notifications', label: 'Thông báo', icon: Bell },
      { to: '/coach/profile', label: 'Tài khoản', icon: UserRound },
    ],
  },
};

const ROLE_LABEL: Record<RoleCode, string> = {
  ADMIN: 'Quản trị viên hệ thống',
  CENTER_MANAGER: 'Quản lý trung tâm',
  RECEPTIONIST: 'Lễ tân',
  COACH: 'Huấn luyện viên',
  MEMBER: 'Hội viên',
};

function useLogout() {
  const navigate = useNavigate();
  return async () => {
    const rt = authStore.get()?.refreshToken;
    authStore.clear();
    navigate('/login', { replace: true });
    if (rt) authApi.logout(rt).catch(() => {});
  };
}

/** Chặn route theo vai trò; chưa đăng nhập ⇒ về /login rồi quay lại đúng trang. */
export function RequireRole({ roles, children }: { roles: RoleCode[]; children: ReactNode }) {
  const auth = useAuth();
  const loc = useLocation();
  if (!auth) return <Navigate to="/login" replace state={{ from: loc.pathname + loc.search }} />;
  if (!roles.includes(auth.user.roleCode)) return <Navigate to={homeFor(auth.user.roleCode)} replace />;
  return <>{children}</>;
}

export function StaffLayout() {
  const auth = useAuth()!;
  const role = auth.user.roleCode as Exclude<RoleCode, 'MEMBER'>;
  const nav = STAFF_NAV[role] ?? STAFF_NAV.RECEPTIONIST;
  const logout = useLogout();
  const unread = useUnreadCount(true);
  const [open, setOpen] = useState(false);
  const loc = useLocation();
  useEffect(() => setOpen(false), [loc.pathname]);

  return (
    <div className="shell">
      {open && <div className="scrim" onClick={() => setOpen(false)} aria-hidden="true" />}
      <nav className={`sidebar${open ? ' open' : ''}`} aria-label={`Điều hướng ${nav.title}`}>
        <Link to={homeFor(role)} className="brand"><BrandMark /> Nexus · {nav.title}</Link>
        {nav.items.map((it) => (
          <NavLink key={it.to} to={it.to} end={it.end} className={({ isActive }) => `nav-link${isActive ? ' active' : ''}`}>
            <it.icon size={18} aria-hidden="true" /> {it.label}
            {NOTIF_PATHS.has(it.to) && <UnreadBadge count={unread} />}
          </NavLink>
        ))}
        <div className="sidebar-foot">
          <div className="row" style={{ ['--gap' as string]: '10px', flexWrap: 'nowrap' }}>
            <span className="avatar">{initials(auth.user.fullName)}</span>
            <div style={{ minWidth: 0 }}>
              <div className="strong" style={{ color: '#fff', overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>{auth.user.fullName}</div>
              <div className="small">{ROLE_LABEL[role]}</div>
            </div>
          </div>
          <button type="button" className="btn btn-sm btn-on-dark" onClick={logout}><LogOut size={16} aria-hidden="true" /> Đăng xuất</button>
        </div>
      </nav>
      <div className="shell-main">
        <header className="topbar-mobile">
          <button type="button" className="icon-btn" style={{ background: 'transparent', borderColor: '#44685a', color: '#fff' }}
            aria-label={open ? 'Đóng menu' : 'Mở menu'} aria-expanded={open} onClick={() => setOpen((v) => !v)}>
            {open ? <X size={20} /> : <Menu size={20} />}
          </button>
          <span className="strong">Nexus · {nav.title}</span>
          <span className="avatar" aria-hidden="true">{initials(auth.user.fullName)}</span>
        </header>
        <Outlet />
      </div>
    </div>
  );
}

const MEMBER_NAV: NavItem[] = [
  { to: '/app', label: 'Tổng quan', icon: Home, end: true },
  { to: '/app/schedule', label: 'Lịch lớp', icon: CalendarDays },
  { to: '/app/plans', label: 'Gói tập', icon: LayoutGrid },
  { to: '/app/notifications', label: 'Thông báo', icon: Bell },
  { to: '/app/progress', label: 'Tiến độ tập', icon: Dumbbell },
  { to: '/app/payments', label: 'Thanh toán', icon: CreditCard },
  { to: '/app/profile', label: 'Tài khoản', icon: UserRound },
];

export function MemberLayout() {
  const auth = useAuth()!;
  const logout = useLogout();
  const unread = useUnreadCount(true);
  return (
    <div style={{ minHeight: '100%' }}>
      <header className="topbar">
        <div className="topbar-inner">
          <Link to="/app" className="row" style={{ ['--gap' as string]: '10px', textDecoration: 'none', color: 'var(--ink)', flexWrap: 'nowrap' }}>
            <BrandMark dark size={34} /> <span style={{ fontWeight: 800, fontSize: 17 }}>Nexus Sports</span>
          </Link>
          <nav className="topnav" aria-label="Điều hướng hội viên">
            {MEMBER_NAV.map((it) => (
              <NavLink key={it.to} to={it.to} end={it.end} className={({ isActive }) => (isActive ? 'active' : '')}>
                {it.label}
                {it.to === '/app/notifications' && <UnreadBadge count={unread} />}
              </NavLink>
            ))}
          </nav>
          <div className="row" style={{ ['--gap' as string]: '10px', marginLeft: 'auto', flexWrap: 'nowrap' }}>
            <Link to="/app/profile" className="avatar" title="Thông tin cá nhân" aria-label="Thông tin cá nhân">{initials(auth.user.fullName)}</Link>
            <button type="button" className="icon-btn" aria-label="Đăng xuất" title="Đăng xuất" onClick={logout}><LogOut size={18} /></button>
          </div>
        </div>
      </header>
      <Outlet />
      <nav className="tabbar" aria-label="Điều hướng nhanh">
        {MEMBER_NAV.map((it) => (
          <NavLink key={it.to} to={it.to} end={it.end} className={({ isActive }) => (isActive ? 'active' : '')}>
            <it.icon size={22} aria-hidden="true" />{it.label}
            {it.to === '/app/notifications' && <UnreadBadge count={unread} />}
          </NavLink>
        ))}
      </nav>
    </div>
  );
}
