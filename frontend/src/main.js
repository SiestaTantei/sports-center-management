import './styles/main.css';

import { registerRoutes, render } from './router.js';
import { isAuthenticated } from './auth/session.js';

import login from './pages/login.js';
import register from './pages/register.js';
import dashboard from './pages/dashboard.js';
import profile from './pages/profile.js';
import users from './pages/users.js';
import plans from './pages/plans.js';
import subscriptions from './pages/subscriptions.js';
import mySubscription from './pages/my-subscription.js';
import auditLogs from './pages/audit-logs.js';
import notFound from './pages/notfound.js';

const STAFF = ['CENTER_MANAGER', 'RECEPTIONIST'];

registerRoutes({
  '/login': login,
  '/register': register,
  '/dashboard': dashboard,
  '/profile': profile,
  '/users': { ...users, roles: STAFF },
  '/plans': plans,
  '/subscriptions': { ...subscriptions, roles: STAFF },
  '/my-subscription': mySubscription,
  '/audit-logs': auditLogs,
  '/404': notFound,
});

window.addEventListener('hashchange', () => render());

if (!location.hash) {
  location.hash = isAuthenticated() ? '#/dashboard' : '#/login';
}

render();
