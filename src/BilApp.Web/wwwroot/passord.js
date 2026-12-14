// «Glemt passord» og «Nytt passord». Bruker endepunktene fra ASP.NET Core Identity.
const params = new URLSearchParams(location.search);

const forgot = document.getElementById('forgot-form');
if (forgot) {
  fetch('/api/me').then((r) => r.json()).then((me) => {
    if (!me.emailEnabled) document.querySelector('[data-email-off]').hidden = false;
  }).catch(() => {});
  forgot.addEventListener('submit', async (ev) => {
    ev.preventDefault();
    const email = forgot.elements.email.value.trim();
    const status = document.getElementById('forgot-status');
    if (!email) { status.textContent = 'Skriv inn e-posten din.'; return; }
    await fetch('/api/auth/forgotPassword', {
      method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ email }),
    }).catch(() => {});
    // Samme svar uansett om kontoen finnes, så ingen kan sjekke hvem som har konto.
    status.textContent = 'Hvis det finnes en konto med denne e-posten, får du en lenke om litt.';
  });
}

const reset = document.getElementById('reset-form');
if (reset) {
  reset.elements.email.value = params.get('email') ?? '';
  reset.elements.code.value = params.get('kode') ?? '';
  const error = document.getElementById('reset-error');
  reset.addEventListener('submit', async (ev) => {
    ev.preventDefault();
    error.hidden = true;
    const body = {
      email: reset.elements.email.value.trim(),
      resetCode: reset.elements.code.value,
      newPassword: reset.elements.password.value,
    };
    if (!body.resetCode) {
      error.textContent = 'Lenken mangler kode. Bruk lenken fra e-posten.';
      error.hidden = false;
      return;
    }
    const res = await fetch('/api/auth/resetPassword', {
      method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body),
    }).catch(() => null);
    if (res?.ok) {
      document.getElementById('reset-status').innerHTML = 'Passordet er endret. <a href="/logg-inn">Logg inn</a>.';
      reset.hidden = true;
    } else {
      error.textContent = 'Lenken er ugyldig eller utløpt, eller passordet er for svakt (minst 8 tegn, én liten bokstav og ett tall).';
      error.hidden = false;
    }
  });
}
