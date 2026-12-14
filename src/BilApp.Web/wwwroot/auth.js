const form = document.getElementById('authForm');
const errorBox = document.getElementById('authError');
const button = document.getElementById('authBtn');
const params = new URLSearchParams(window.location.search);
let mode = params.get('modus') === 'registrer' ? 'register' : 'login';

// Send bare videre til sider på vårt eget nettsted.
// Adressen tolkes slik nettleseren gjør, og må ende på samme nettsted.
function returnTo() {
  const r = params.get('retur');
  if (!r || !r.startsWith('/') || r.startsWith('//') || r.includes('\\')) return '/vurder';
  try {
    const url = new URL(r, window.location.origin);
    if (url.origin !== window.location.origin) return '/vurder';
    return url.pathname + url.search + url.hash;
  } catch {
    return '/vurder';
  }
}

const TEXT = {
  login: { title: 'Logg inn', lead: '', photo: '/img/inngang.jpg', button: 'Logg inn', switchText: 'Har du ikke konto?', switchLink: 'Opprett konto', other: 'register', autocomplete: 'current-password' },
  register: { title: 'Opprett konto', lead: 'Rapportene dine lagres på kontoen, så du kan åpne dem igjen senere.', photo: '/img/speil.jpg', button: 'Opprett konto', switchText: 'Har du allerede konto?', switchLink: 'Logg inn', other: 'login', autocomplete: 'new-password' },
};

// Identity svarer med engelske feilkoder. Disse er de vanligste.
const ERRORS = {
  DuplicateUserName: 'Det finnes allerede en konto med denne e-posten.',
  DuplicateEmail: 'Det finnes allerede en konto med denne e-posten.',
  InvalidEmail: 'E-postadressen ser ikke riktig ut.',
  InvalidUserName: 'E-postadressen ser ikke riktig ut.',
  PasswordTooShort: 'Passordet må ha minst 8 tegn.',
  PasswordRequiresDigit: 'Passordet må ha minst ett tall.',
  PasswordRequiresLower: 'Passordet må ha minst én liten bokstav.',
};

function setMode(next) {
  mode = next;
  const t = TEXT[mode];
  document.getElementById('authTitle').textContent = t.title;
  document.getElementById('authLead').textContent = t.lead;
  document.getElementById('authLead').hidden = !t.lead;
  document.getElementById('authPhoto').src = t.photo;
  document.getElementById('forgotLink').hidden = mode === 'register';
  button.textContent = t.button;
  form.elements.password.autocomplete = t.autocomplete;
  document.getElementById('pwHint').hidden = mode !== 'register';
  const sw = document.getElementById('authSwitch');
  sw.innerHTML = '';
  sw.append(`${t.switchText} `);
  const link = Object.assign(document.createElement('button'), { type: 'button', className: 'link', textContent: t.switchLink });
  link.addEventListener('click', () => setMode(t.other));
  sw.append(link);
  for (const tab of document.querySelectorAll('[role=tab]')) tab.setAttribute('aria-selected', String(tab.dataset.mode === mode));
  showError('');
}

function showError(text) {
  errorBox.textContent = text;
  errorBox.hidden = !text;
}

async function post(url, body) {
  const res = await fetch(url, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    credentials: 'same-origin',
    body: JSON.stringify(body),
  });
  const data = await res.json().catch(() => null);
  return { ok: res.ok, status: res.status, data };
}

function registerError(data) {
  const codes = Object.keys(data?.errors ?? {});
  const messages = [...new Set(codes.map((c) => ERRORS[c]).filter(Boolean))];
  return messages.length ? messages.join(' ') : 'Kunne ikke opprette konto. Sjekk feltene og prøv igjen.';
}

for (const tab of document.querySelectorAll('[role=tab]')) tab.addEventListener('click', () => setMode(tab.dataset.mode));

form.addEventListener('submit', async (ev) => {
  ev.preventDefault();
  const email = form.elements.email.value.trim();
  const password = form.elements.password.value;
  if (!email || !password) {
    showError('Fyll inn e-post og passord.');
    return;
  }
  showError('');
  button.setAttribute('aria-busy', 'true');
  button.disabled = true;
  try {
    if (mode === 'register') {
      const reg = await post('/api/auth/register', { email, password });
      if (!reg.ok) {
        showError(registerError(reg.data));
        return;
      }
    }
    const login = await post('/api/auth/login?useCookies=true', { email, password });
    if (!login.ok) {
      showError(login.data?.detail === 'LockedOut'
        ? 'For mange forsøk. Vent noen minutter og prøv igjen.'
        : 'Feil e-post eller passord.');
      return;
    }
    window.location.href = returnTo();
  } catch {
    showError('Noe gikk galt. Sjekk nettforbindelsen og prøv igjen.');
  } finally {
    button.removeAttribute('aria-busy');
    button.disabled = false;
  }
});

setMode(mode);

// Google-knappen vises bare når Google-innlogging er satt opp på serveren.
fetch('/api/me').then((r) => r.json()).then((me) => {
  if (!me.googleEnabled) return;
  document.querySelector('[data-google]').hidden = false;
  document.getElementById('googleBtn').href = `/api/auth/google?retur=${encodeURIComponent(returnTo())}`;
}).catch(() => {});
if (params.get('feil') === 'google') showError('Innlogging med Google mislyktes. Prøv igjen, eller bruk e-post og passord.');
if (params.get('feil') === 'google-konto') showError('Det finnes allerede en konto med denne e-posten. Logg inn med e-post og passord.');
