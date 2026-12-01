import { isAuthenticated, getRole } from './auth/session.js';
import { navbar } from './components/navbar.js';

const routes = new Map();
let cleanup = null;

export function registerRoutes(map) {
  for (const [path, def] of Object.entries(map)) routes.set(path, def);
}

export function navigate(path) {
  const target = path.startsWith('#') ? path : `#${path}`;
  if (location.hash === target) render();
  else location.hash = target;
}

function currentPath() {
  return location.hash.replace(/^#/, '') || '/';
}

function resolve(path) {
  return routes.get(path) || routes.get('/404');
}

export async function render() {
  const app = document.getElementById('app');
  if (!app) return;

  if (typeof cleanup === 'function') {
    try { cleanup(); } catch { /* ignore */ }
    cleanup = null;
  }

  const path = currentPath();
  const authed = isAuthenticated();
  const role = getRole();
  const isAuthPage = path === '/login' || path === '/register';

  if (path === '/') { navigate(authed ? '/dashboard' : '/login'); return; }
  if (!authed && !isAuthPage) { navigate('/login'); return; }
  if (authed && isAuthPage) { navigate('/dashboard'); return; }

  const def = resolve(path);
  if (def?.roles && !def.roles.includes(role)) { navigate('/dashboard'); return; }

  app.replaceChildren();

  if (authed && !isAuthPage) {
    const main = document.createElement('main');
    main.className = 'view';
    const layout = document.createElement('div');
    layout.className = 'layout';
    layout.append(navbar(path), main);
    app.appendChild(layout);
    cleanup = await def.render(main, { path });
  } else {
    const wrap = document.createElement('div');
    wrap.className = 'auth-layout';
    app.appendChild(wrap);
    cleanup = await def.render(wrap, { path });
  }
}
