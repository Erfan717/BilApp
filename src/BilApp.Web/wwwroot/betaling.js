import { call, billingText } from './http.js';

call('GET', '/api/billing')
  .then((b) => { document.getElementById('billing').textContent = billingText(b); })
  .catch(() => {});

const form = document.getElementById('checkout-form');
const status = document.getElementById('checkout-status');
form.addEventListener('submit', async (ev) => {
  ev.preventDefault();
  status.textContent = 'Starter betaling …';
  try {
    const result = await call('POST', '/api/billing/checkout', { plan: form.elements.plan.value });
    if (result?.redirectUrl) window.location.href = result.redirectUrl;
  } catch (e) {
    status.textContent = `${e.message} Ingen penger er trukket.`;
  }
});
