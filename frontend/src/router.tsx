import { createBrowserRouter, Navigate } from 'react-router-dom';
import { MemberLayout, RequireRole, StaffLayout } from './components/layouts';
import { homeFor, useAuth } from './auth/authStore';
import LoginPage from './pages/auth/LoginPage';
import RegisterPage from './pages/auth/RegisterPage';
import MemberHome from './pages/member/MemberHome';
import MemberSchedule from './pages/member/MemberSchedule';
import MemberPlans from './pages/member/MemberPlans';
import MemberPayments from './pages/member/MemberPayments';
import MemberNotifications from './pages/member/MemberNotifications';
import MemberProgress from './pages/member/MemberProgress';
import MemberCoaches from './pages/member/MemberCoaches';
import MemberAiAssistant from './pages/member/MemberAiAssistant';
import InvoicePage from './pages/shared/InvoicePage';
import ProfilePage from './pages/shared/ProfilePage';
import CounterPage from './pages/desk/CounterPage';
import CheckinPage from './pages/desk/CheckinPage';
import MembersPage from './pages/desk/MembersPage';
import SupportRequestsPage from './pages/desk/SupportRequestsPage';
import PaymentsPage from './pages/shared/PaymentsPage';
import SchedulePage from './pages/shared/SchedulePage';
import Dashboard from './pages/admin/Dashboard';
import MembershipPlansPage from './pages/admin/MembershipPlansPage';
import ClassesPage from './pages/admin/ClassesPage';
import UsersPage from './pages/admin/UsersPage';
import SportsPage from './pages/admin/SportsPage';
import CoachSchedule from './pages/coach/CoachSchedule';
import CoachRoster from './pages/coach/CoachRoster';
import CoachTeaching from './pages/coach/CoachTeaching';
import CoachWorkoutPlans from './pages/coach/CoachWorkoutPlans';
import CoachAiWorkout from './pages/coach/CoachAiWorkout';
import CoachNotifications from './pages/coach/CoachNotifications';
import StaffNotifications from './pages/staff/StaffNotifications';
import InternalUsersPage from './pages/system/InternalUsersPage';
import AuditLogsPage from './pages/system/AuditLogsPage';
import NotFound from './pages/shared/NotFound';

const ALL_STAFF = ['ADMIN', 'CENTER_MANAGER', 'RECEPTIONIST'] as const;

function RootRedirect() {
  const auth = useAuth();
  return <Navigate to={homeFor(auth?.user.roleCode)} replace />;
}

export const router = createBrowserRouter([
  { path: '/', element: <RootRedirect /> },
  { path: '/login', element: <LoginPage /> },
  { path: '/register', element: <RegisterPage /> },
  {
    path: '/app',
    element: <RequireRole roles={['MEMBER']}><MemberLayout /></RequireRole>,
    children: [
      { index: true, element: <MemberHome /> },
      { path: 'schedule', element: <MemberSchedule /> },
      { path: 'plans', element: <MemberPlans /> },
      { path: 'payments', element: <MemberPayments /> },
      { path: 'notifications', element: <MemberNotifications /> },
      { path: 'progress', element: <MemberProgress /> },
      { path: 'coaches', element: <MemberCoaches /> },
      { path: 'ai', element: <MemberAiAssistant /> },
      { path: 'profile', element: <ProfilePage /> },
      { path: 'invoices/:paymentId', element: <InvoicePage /> },
    ],
  },
  {
    path: '/desk',
    element: <RequireRole roles={[...ALL_STAFF]}><StaffLayout /></RequireRole>,
    children: [
      { index: true, element: <CounterPage /> },
      { path: 'checkin', element: <CheckinPage /> },
      { path: 'members', element: <MembersPage /> },
      { path: 'payments', element: <PaymentsPage /> },
      { path: 'schedule', element: <SchedulePage /> },
      { path: 'support', element: <SupportRequestsPage /> },
      { path: 'notifications', element: <StaffNotifications /> },
      { path: 'profile', element: <ProfilePage /> },
      { path: 'invoices/:paymentId', element: <InvoicePage /> },
    ],
  },
  {
    path: '/system',
    element: <RequireRole roles={['ADMIN']}><StaffLayout /></RequireRole>,
    children: [
      { index: true, element: <InternalUsersPage /> },
      { path: 'audit-logs', element: <AuditLogsPage /> },
      { path: 'profile', element: <ProfilePage /> },
    ],
  },
  {
    path: '/admin',
    element: <RequireRole roles={['CENTER_MANAGER', 'ADMIN']}><StaffLayout /></RequireRole>,
    children: [
      { index: true, element: <Dashboard /> },
      { path: 'payments', element: <PaymentsPage /> },
      { path: 'plans', element: <MembershipPlansPage /> },
      { path: 'classes', element: <ClassesPage /> },
      { path: 'sports', element: <SportsPage /> },
      { path: 'members', element: <UsersPage key="members" role="MEMBER" /> },
      { path: 'coaches', element: <UsersPage key="coaches" role="COACH" /> },
      { path: 'notifications', element: <StaffNotifications /> },
      { path: 'internal-users', element: <InternalUsersPage /> },
      { path: 'audit-logs', element: <AuditLogsPage /> },
      { path: 'profile', element: <ProfilePage /> },
      { path: 'invoices/:paymentId', element: <InvoicePage /> },
    ],
  },
  {
    path: '/coach',
    element: <RequireRole roles={['COACH']}><StaffLayout /></RequireRole>,
    children: [
      { index: true, element: <CoachSchedule /> },
      { path: 'roster', element: <CoachRoster /> },
      { path: 'teaching', element: <CoachTeaching /> },
      { path: 'workout-plans', element: <CoachWorkoutPlans /> },
      { path: 'ai', element: <CoachAiWorkout /> },
      { path: 'notifications', element: <CoachNotifications /> },
      { path: 'profile', element: <ProfilePage /> },
    ],
  },
  { path: '*', element: <NotFound /> },
]);
