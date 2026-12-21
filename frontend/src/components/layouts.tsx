import { useEffect, useRef, useState, type ReactNode, type RefObject } from 'react';
import { Link, NavLink, Navigate, Outlet, useLocation, useNavigate } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import {
  BarChart3, Bell, CalendarCheck2, CalendarDays, ChevronDown, ChevronRight, ClipboardList, CreditCard, Dumbbell, FileText, Home,
  LayoutGrid, LifeBuoy, LogOut, Menu, Package, QrCode, Receipt, ShieldCheck, Sparkles, TrendingUp, Trophy, UserRound, Users,
  Wallet, X, type LucideIcon,
} from 'lucide-react';
import { authStore, homeFor, useAuth } from '../auth/authStore';
import { authApi, notificationsApi } from '../api/endpoints';
import type { RoleCode } from '../api/types';
import { BrandMark } from './ui';
import SupportChatWidget from './SupportChatWidget';
import { initials } from '../lib/format';

type NavItem = { to: string; label: string; icon: LucideIcon; end?: boolean };
type NavGroup = { title?: string; items: NavItem[] };
type ShellConfig = { title: string; groups: NavGroup[]; notifTo?: string; profileTo: string };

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

const STAFF_NAV: Record<Exclude<RoleCode, 'MEMBER'>, ShellConfig> = {
  ADMIN: {
    title: 'System Admin',
    profileTo: '/system/profile',
    groups: [
      { title: 'Hệ thống', items: [
        { to: '/system', label: 'Tài khoản nội bộ', icon: ShieldCheck, end: true },
        { to: '/system/audit-logs', label: 'Nhật ký hệ thống', icon: FileText },
      ] },
      { title: 'Cá nhân', items: [{ to: '/system/profile', label: 'Tài khoản cá nhân', icon: UserRound }] },
    ],
  },
  CENTER_MANAGER: {
    title: 'Quản lý',
    notifTo: '/admin/notifications',
    profileTo: '/admin/profile',
    groups: [
      { items: [{ to: '/admin', label: 'Tổng quan', icon: BarChart3, end: true }] },
      { title: 'Vận hành quầy', items: [
        { to: '/desk/checkin', label: 'Điểm danh HLV & Check-in', icon: QrCode },
        { to: '/desk', label: 'Thu tiền tại quầy', icon: Wallet, end: true },
        { to: '/desk/members', label: 'Hội viên & gói tập', icon: Users },
        { to: '/desk/schedule', label: 'Lịch & Đặt lớp', icon: CalendarCheck2 },
        { to: '/desk/support', label: 'Yêu cầu hỗ trợ', icon: LifeBuoy },
      ] },
      { title: 'Quản lý', items: [
        { to: '/admin/payments', label: 'Giao dịch & hoàn tiền', icon: Receipt },
        { to: '/admin/plans', label: 'Gói thành viên', icon: Package },
        { to: '/admin/sports', label: 'Bộ môn', icon: Trophy },
        { to: '/admin/classes', label: 'Lớp học & lịch', icon: CalendarDays },
        { to: '/admin/members', label: 'Hội viên', icon: Users },
        { to: '/admin/coaches', label: 'Huấn luyện viên', icon: Dumbbell },
      ] },
      { title: 'Hệ thống', items: [
        { to: '/admin/notifications', label: 'Thông báo', icon: Bell },
        { to: '/admin/internal-users', label: 'Tài khoản nội bộ', icon: ShieldCheck },
        { to: '/admin/audit-logs', label: 'Nhật ký hệ thống', icon: FileText },
        { to: '/admin/profile', label: 'Tài khoản', icon: UserRound },
      ] },
    ],
  },
  RECEPTIONIST: {
    title: 'Lễ tân',
    notifTo: '/desk/notifications',
    profileTo: '/desk/profile',
    groups: [
      { title: 'Quầy', items: [
        { to: '/desk/checkin', label: 'Điểm danh HLV & Check-in', icon: ClipboardList },
        { to: '/desk/members', label: 'Hội viên & Gói tập', icon: Users },
        { to: '/desk/schedule', label: 'Lịch & Đặt lớp', icon: CalendarDays },
      ] },
      { title: 'Thu ngân', items: [
        { to: '/desk', label: 'Thu tiền & Hoá đơn', icon: Wallet, end: true },
        { to: '/desk/payments', label: 'Giao dịch đã thu', icon: Receipt },
      ] },
      { title: 'Khác', items: [
        { to: '/desk/support', label: 'Yêu cầu hỗ trợ', icon: LifeBuoy },
        { to: '/desk/notifications', label: 'Thông báo', icon: Bell },
        { to: '/desk/profile', label: 'Tài khoản', icon: UserRound },
      ] },
    ],
  },
  COACH: {
    title: 'HLV',
    notifTo: '/coach/notifications',
    profileTo: '/coach/profile',
    groups: [
      { title: 'Giảng dạy', items: [
        { to: '/coach', label: 'Lịch dạy', icon: CalendarDays, end: true },
        { to: '/coach/roster', label: 'Lớp & học viên', icon: Users },
        { to: '/coach/teaching', label: 'Điểm danh & kết quả', icon: ClipboardList },
        { to: '/coach/workout-plans', label: 'Kế hoạch tập', icon: Dumbbell },
        { to: '/coach/ai', label: 'AI gợi ý tập', icon: Sparkles },
      ] },
      { title: 'Khác', items: [
        { to: '/coach/notifications', label: 'Thông báo', icon: Bell },
        { to: '/coach/profile', label: 'Tài khoản', icon: UserRound },
      ] },
    ],
  },
};

const MEMBER_NAV: ShellConfig = {
  title: 'Hội viên',
  notifTo: '/app/notifications',
  profileTo: '/app/profile',
  groups: [
    { items: [
      { to: '/app', label: 'Tổng quan', icon: Home, end: true },
      { to: '/app/schedule', label: 'Lịch lớp', icon: CalendarDays },
      { to: '/app/plans', label: 'Gói tập', icon: LayoutGrid },
      { to: '/app/progress', label: 'Tiến độ tập', icon: TrendingUp },
      { to: '/app/coaches', label: 'Huấn luyện viên', icon: Dumbbell },
    ] },
    { title: 'Tài khoản', items: [
      { to: '/app/payments', label: 'Lịch sử mua hàng', icon: CreditCard },
      { to: '/app/notifications', label: 'Thông báo', icon: Bell },
      { to: '/app/profile', label: 'Tài khoản', icon: UserRound },
    ] },
  ],
};

/** Thanh tab dưới cho hội viên trên mobile — 5 mục chính; các trang còn lại mở qua nút menu trên topbar. */
const MEMBER_TABS: NavItem[] = [
  { to: '/app', label: 'Tổng quan', icon: Home, end: true },
  { to: '/app/schedule', label: 'Lịch lớp', icon: CalendarDays },
  { to: '/app/plans', label: 'Gói tập', icon: LayoutGrid },
  { to: '/app/progress', label: 'Tiến độ', icon: TrendingUp },
  { to: '/app/profile', label: 'Tài khoản', icon: UserRound },
];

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

/** Mục menu khớp với URL hiện tại (khớp dài nhất) — dùng cho breadcrumb. */
function findActive(groups: NavGroup[], path: string) {
  let best: { group?: string; item: NavItem } | undefined;
  for (const g of groups) {
    for (const it of g.items) {
      const hit = path === it.to || (!it.end && path.startsWith(it.to + '/'));
      if (hit && (!best || it.to.length > best.item.to.length)) best = { group: g.title, item: it };
    }
  }
  return best;
}

/** Trang con ⇒ { cha (link), trang hiện tại }. Trang cấp 1 ⇒ undefined (không hiện breadcrumb, chỉ cần H1). */
function subpageCrumbs(config: ShellConfig, path: string, active?: NavItem) {
  if (path.includes('/invoices/')) {
    const parent = config.groups.flatMap((g) => g.items).find((it) => /\/payments$/.test(it.to)) ?? active;
    return parent ? { parent: { to: parent.to, label: parent.label }, current: 'Hoá đơn' } : undefined;
  }
  return undefined;
}

function ProfileMenu({ name, role, profileTo, onLogout }: { name: string; role: string; profileTo: string; onLogout: () => void }) {
  const [open, setOpen] = useState(false);
  const ref = useRef<HTMLDivElement>(null);
  const btn = useRef<HTMLButtonElement>(null);
  useEffect(() => {
    if (!open) return;
    const onDown = (e: MouseEvent) => { if (!ref.current?.contains(e.target as Node)) setOpen(false); };
    const onKey = (e: KeyboardEvent) => { if (e.key === 'Escape') { setOpen(false); btn.current?.focus(); } };
    document.addEventListener('mousedown', onDown);
    document.addEventListener('keydown', onKey);
    ref.current?.querySelector<HTMLElement>('.menu-item')?.focus();
    return () => { document.removeEventListener('mousedown', onDown); document.removeEventListener('keydown', onKey); };
  }, [open]);
  return (
    <div className="profile" ref={ref}>
      <button ref={btn} type="button" className="profile-btn" aria-haspopup="true" aria-expanded={open} onClick={() => setOpen((v) => !v)}
        aria-label={`Tài khoản: ${name}`}>
        <span className="avatar" aria-hidden="true">{initials(name)}</span>
        <span className="pn" aria-hidden="true"><b>{name}</b><span>{role}</span></span>
        <ChevronDown size={16} aria-hidden="true" style={{ color: 'var(--muted)' }} />
      </button>
      {open && (
        <div className="menu">
          <div className="menu-head"><b>{name}</b><span className="small muted">{role}</span></div>
          <Link to={profileTo} className="menu-item" onClick={() => setOpen(false)}><UserRound size={18} aria-hidden="true" /> Tài khoản của tôi</Link>
          <button type="button" className="menu-item danger" onClick={onLogout}><LogOut size={18} aria-hidden="true" /> Đăng xuất</button>
        </div>
      )}
    </div>
  );
}

/**
 * Gắn data-label (tên cột) cho từng ô của mọi `.table` trong vùng nội dung, và class `stacked`.
 * CSS dùng nó để biến bảng thành danh sách thẻ trên điện thoại ⇒ không phải kéo ngang.
 * Chỉ quan sát childList/characterData nên việc set attribute không gây vòng lặp.
 */
function useStackedTables(root: RefObject<HTMLElement>) {
  useEffect(() => {
    const el = root.current;
    if (!el) return;
    let frame = 0;
    const label = () => {
      frame = 0;
      el.querySelectorAll<HTMLTableElement>('table.table:not(.no-stack)').forEach((table) => {
        const heads: string[] = [];
        table.tHead?.rows[0]?.querySelectorAll('th, td').forEach((h) => {
          const text = (h.textContent ?? '').trim();
          for (let i = 0; i < ((h as HTMLTableCellElement).colSpan || 1); i++) heads.push(text);
        });
        if (!heads.length) return;
        // Đo bề rộng tự nhiên (bỏ class tạm thời, cùng 1 frame nên không nháy) rồi quyết định có xếp thẻ hay không.
        table.classList.remove('stacked');
        const box = table.parentElement ?? el;
        const tooWide = table.scrollWidth > box.clientWidth + 1;
        table.classList.toggle('stacked', tooWide || window.innerWidth < 768);
        Array.from(table.tBodies).forEach((tb) => Array.from(tb.rows).forEach((row) => {
          let col = 0;
          Array.from(row.cells).forEach((cell) => {
            const name = cell.colSpan === 1 && cell.tagName === 'TD' ? heads[col] : '';
            if (name) { if (cell.dataset.label !== name) cell.dataset.label = name; }
            else if (cell.dataset.label) delete cell.dataset.label;
            col += cell.colSpan || 1;
          });
        }));
      });
    };
    const schedule = () => { if (!frame) frame = requestAnimationFrame(label); };
    schedule();
    const mo = new MutationObserver(schedule);
    mo.observe(el, { childList: true, subtree: true, characterData: true });
    const ro = new ResizeObserver(schedule);
    ro.observe(el);
    return () => { mo.disconnect(); ro.disconnect(); if (frame) cancelAnimationFrame(frame); };
  }, [root]);
}

function AppShell({ config, roleLabel, homeTo, tabs }: { config: ShellConfig; roleLabel: string; homeTo: string; tabs?: NavItem[] }) {
  const auth = useAuth()!;
  const logout = useLogout();
  const unread = useUnreadCount(!!config.notifTo);
  const [open, setOpen] = useState(false);
  const loc = useLocation();
  const burger = useRef<HTMLButtonElement>(null);
  const sidebar = useRef<HTMLElement>(null);
  const main = useRef<HTMLDivElement>(null);
  useStackedTables(main);
  useEffect(() => setOpen(false), [loc.pathname]);
  useEffect(() => {
    if (!open) return;
    sidebar.current?.querySelector<HTMLElement>('a, button')?.focus();
    const onKey = (e: KeyboardEvent) => { if (e.key === 'Escape') { setOpen(false); burger.current?.focus(); } };
    document.addEventListener('keydown', onKey);
    return () => document.removeEventListener('keydown', onKey);
  }, [open]);
  const active = findActive(config.groups, loc.pathname);
  const crumbs = subpageCrumbs(config, loc.pathname, active?.item);

  return (
    <div className={`shell${tabs ? ' has-tabbar' : ''}`}>
      <div className={`scrim${open ? ' open' : ''}`} onClick={() => setOpen(false)} aria-hidden="true" />
      <nav ref={sidebar} className={`sidebar${open ? ' open' : ''}`} aria-label={`Điều hướng ${config.title}`}>
        <div className="sb-head">
          <Link to={homeTo} className="brand"><BrandMark size={30} /> Nexus Sports</Link>
        </div>
        <div className="sb-nav">
          {config.groups.map((g, gi) => (
            <div key={g.title ?? gi} style={{ display: 'contents' }}>
              {g.title && <div className="nav-group-title">{g.title}</div>}
              {g.items.map((it) => (
                <NavLink key={it.to} to={it.to} end={it.end} className={({ isActive }) => `nav-link${isActive ? ' active' : ''}`}>
                  <it.icon size={18} aria-hidden="true" /> {it.label}
                  {it.to === config.notifTo && unread > 0 && <span className="nav-badge" aria-label={`${unread} chưa đọc`}>{unread > 99 ? '99+' : unread}</span>}
                </NavLink>
              ))}
            </div>
          ))}
        </div>
      </nav>

      <div className="shell-main" ref={main}>
        <header className="topbar">
          <button ref={burger} type="button" className="icon-btn burger" aria-label={open ? 'Đóng menu' : 'Mở menu'} aria-expanded={open}
            onClick={() => setOpen((v) => !v)}>
            {open ? <X size={20} /> : <Menu size={20} />}
          </button>
          <Link to={homeTo} className="brand top-brand" aria-label="Nexus Sports — trang chủ"><BrandMark size={28} /></Link>
          {crumbs && (
            <nav className="crumbs" aria-label="Breadcrumb">
              <Link to={crumbs.parent.to}>{crumbs.parent.label}</Link>
              <ChevronRight size={14} aria-hidden="true" /><span aria-current="page">{crumbs.current}</span>
            </nav>
          )}
          <div className="top-actions">
            {config.notifTo && (
              <Link to={config.notifTo} className="icon-btn" aria-label={unread > 0 ? `Thông báo, ${unread} chưa đọc` : 'Thông báo'}>
                <Bell size={20} aria-hidden="true" />
                {unread > 0 && <span className="dot-count" aria-hidden="true">{unread > 99 ? '99+' : unread}</span>}
              </Link>
            )}
            <ProfileMenu name={auth.user.fullName} role={roleLabel} profileTo={config.profileTo} onLogout={logout} />
          </div>
        </header>
        <Outlet />
      </div>

      {tabs && (
        <nav className="tabbar" aria-label="Điều hướng nhanh">
          {tabs.map((it) => (
            <NavLink key={it.to} to={it.to} end={it.end} className={({ isActive }) => (isActive ? 'active' : '')}>
              <it.icon size={22} aria-hidden="true" />{it.label}
              {it.to === config.notifTo && unread > 0 && <span className="dot-count" aria-label={`${unread} chưa đọc`}>{unread > 99 ? '99+' : unread}</span>}
            </NavLink>
          ))}
        </nav>
      )}
    </div>
  );
}

export function StaffLayout() {
  const auth = useAuth()!;
  const role = auth.user.roleCode as Exclude<RoleCode, 'MEMBER'>;
  const config = STAFF_NAV[role] ?? STAFF_NAV.RECEPTIONIST;
  return <AppShell config={config} roleLabel={ROLE_LABEL[role]} homeTo={homeFor(role)} />;
}

export function MemberLayout() {
  return (
    <>
      <AppShell config={MEMBER_NAV} roleLabel={ROLE_LABEL.MEMBER} homeTo="/app" tabs={MEMBER_TABS} />
      <SupportChatWidget />
    </>
  );
}
