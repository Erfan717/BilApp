import { call, billingText } from './http.js';

const list = document.getElementById('reports');
const status = document.getElementById('reports-status');
const template = document.getElementById('report-row');
const kr = (n) => `${Math.round(n).toLocaleString('nb-NO')} kr`;

async function load() {
  try {
    const [rows, billing] = await Promise.all([call('GET', '/api/reports'), call('GET', '/api/billing')]);
    document.getElementById('billing').textContent = billingText(billing);
    list.replaceChildren();
    if (!rows.length) {
      status.innerHTML = 'Du har ingen rapporter ennå. <a href="/vurder">Vurder en bil</a>.';
      return;
    }
    status.textContent = `${rows.length} rapport${rows.length === 1 ? '' : 'er'}.`;
    for (const r of rows) {
      const li = template.content.firstElementChild.cloneNode(true);
      li.dataset.id = r.id;
      li.querySelector('.report-link').href = `/rapport?id=${r.id}`;
      li.querySelector('[data-title]').textContent = r.title;
      li.querySelector('[data-meta]').textContent = [
        new Date(r.createdAt).toLocaleDateString('nb-NO'), r.regnr, kr(r.askingPrice),
      ].filter(Boolean).join(' · ');
      li.querySelector('[data-score]').textContent = `${r.score.toLocaleString('nb-NO')} av 10 · ${r.verdict}`;
      li.querySelector('[data-delete]').addEventListener('click', () => remove(r, li));
      list.append(li);
    }
  } catch (e) {
    status.textContent = e.message;
  }
}

async function remove(r, li) {
  if (!window.confirm(`Slette rapporten for ${r.title}?`)) return;
  try {
    await call('DELETE', `/api/reports/${r.id}`);
    li.remove();
    status.textContent = 'Rapporten er slettet.';
  } catch (e) {
    status.textContent = e.message;
  }
}

load();
