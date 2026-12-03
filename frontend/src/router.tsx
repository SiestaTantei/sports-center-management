import { createBrowserRouter, Navigate } from 'react-router-dom';
import { MemberLayout, RequireRole, StaffLayout } from './components/layouts';
import { homeFor, useAuth } from './auth/authStore';
import LoginPage from './pages/auth/LoginPage';
import RegisterPage from './pages/auth/RegisterPage';
import MemberHome from './pages/member/MemberHome';
import MemberSchedule from './pages/member/MemberSchedule';
import MemberPlans from './pages/member/MemberPlans';
import MemberPayments from './pages/member/MemberPayments';
import InvoicePage from './pages/shared/InvoicePage';
import ProfilePage from './pages/shared/ProfilePage';
import CounterPage from './pages/desk/CounterPage';
import CheckinPage from './pages/desk/CheckinPage';
import MembersPage from './pages/desk/MembersPage';
import SupportRequestsPage from './pages/desk/SupportRequestsPage';
import PaymentsPage from './pages/shared/PaymentsPage';
import SchedulePage from './pages/shared/SchedulePage';
import Dashboard from './pages/admin/Dashboard';
import ClassesPage from './pages/admin/ClassesPage';
import CoachSchedule from './pages/coach/CoachSchedule';
import NotFound from './pages/shared/NotFound';

const ALL_STAFF = ['CENTER_MANAGER', 'RECEPTIONIST'] as const;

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
      { path: 'profile', element: <ProfilePage /> },
      { path: 'invoices/:paymentId', element: <InvoicePage /> },
    ],
  },
  {
    path: '/admin',
    element: <RequireRole roles={['CENTER_MANAGER']}><StaffLayout /></RequireRole>,
    children: [
      { index: true, element: <Dashboard /> },
      { path: 'payments', element: <PaymentsPage /> },
      { path: 'classes', element: <ClassesPage /> },
      { path: 'profile', element: <ProfilePage /> },
      { path: 'invoices/:paymentId', element: <InvoicePage /> },
    ],
  },
  {
    path: '/coach',
    element: <RequireRole roles={['COACH']}><StaffLayout /></RequireRole>,
    children: [
      { index: true, element: <CoachSchedule /> },
      { path: 'profile', element: <ProfilePage /> },
    ],
  },
  { path: '*', element: <NotFound /> },
]);
