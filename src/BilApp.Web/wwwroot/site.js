// Felles for alle sider: meny på mobil, innloggingsstatus i menyen, logg ut og «legg til på hjemskjerm».

const menuBtn = document.querySelector('.menu-btn');
if (menuBtn) {
  const nav = document.getElementById(menuBtn.getAttribute('aria-controls'));
  menuBtn.addEventListener('click', () => {
    const open = nav.classList.toggle('open');
    menuBtn.setAttribute('aria-expanded', String(open));
  });
}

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
