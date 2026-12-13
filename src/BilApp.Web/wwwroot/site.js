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
