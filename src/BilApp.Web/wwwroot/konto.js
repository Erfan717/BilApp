import { call, billingText } from './http.js';

call('GET', '/api/billing')
  .then((b) => { document.getElementById('billing').textContent = billingText(b); })
  .catch((e) => { document.getElementById('billing').textContent = e.message; });

const form = document.getElementById('delete-form');
const error = document.getElementById('delete-error');
form.addEventListener('submit', async (ev) => {
  ev.preventDefault();
  error.hidden = true;
  if (!form.elements.confirm.checked) {
    error.textContent = 'Kryss av for at du forstår at alt slettes.';
    error.hidden = false;
    return;
  }
  try {
    await call('POST', '/api/account/delete', { password: form.elements.password.value });
    location.href = '/?slettet=1';
  } catch (e) {
    error.textContent = e.message;
    error.hidden = false;
  }
});

const pwForm = document.getElementById('password-form');
pwForm.addEventListener('submit', async (ev) => {
  ev.preventDefault();
  const status = document.getElementById('password-status');
  try {
    await call('POST', '/api/account/password', {
      currentPassword: pwForm.elements.current.value, newPassword: pwForm.elements.next.value,
    });
    pwForm.reset();
    status.textContent = 'Passordet er byttet.';
  } catch (e) {
    status.textContent = e.message;
  }
});
