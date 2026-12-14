import { mountBid } from './bid.js';

const demo = document.getElementById('demo-bid');
if (demo) {
  const setBid = mountBid(demo, 599000, [580000, 640000]);
  document.getElementById('try-bid').addEventListener('click', () => setBid(585000));
}

// Felles for alle sider: viser innloggingsstatus i menyen, logg ut og «legg til på hjemskjerm».

async function loadUser() {
  try {
    const res = await fetch('/api/me', { credentials: 'same-origin' });
    return res.ok ? await res.json() : { loggedIn: false };
  } catch {
    return { loggedIn: false };
  }
}

const user = await loadUser();
if (user.aiEnabled) document.querySelectorAll('[data-ai]').forEach(el => el.hidden = false);
if (user.finnEnabled) {
  for (const el of document.querySelectorAll('[data-finn]')) el.hidden = false;
  document.querySelectorAll('[data-manual]').forEach(el => el.hidden = true);
}
document.documentElement.dataset.auth = user.loggedIn ? 'in' : 'out';
for (const el of document.querySelectorAll('[data-auth]')) {
  el.hidden = el.dataset.auth !== (user.loggedIn ? 'in' : 'out');
}
for (const el of document.querySelectorAll('[data-email]')) el.textContent = user.email ?? '';

for (const btn of document.querySelectorAll('[data-logout]')) {
  btn.addEventListener('click', async () => {
    await fetch('/api/auth/logout', { method: 'POST', credentials: 'same-origin' });
    window.location.href = '/';
  });
}

if ('serviceWorker' in navigator) {
  navigator.serviceWorker.register('/sw.js').catch(() => {});
}
