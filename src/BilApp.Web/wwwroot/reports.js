import { call } from './http.js';
import { CAR_ICON } from './report.js';

const list = document.getElementById('reports');
const status = document.getElementById('reports-status');
const template = document.getElementById('report-row');
const date = (d) => new Date(d).toLocaleDateString('nb-NO', { day: 'numeric', month: 'short', year: 'numeric' });

async function load() {
  try {
    const rows = await call('GET', '/api/reports');
    list.replaceChildren();
    if (!rows.length) {
      status.innerHTML = 'Du har ingen rapporter ennå. <a href="/vurder">Vurder en bil</a>.';
      return;
    }
    status.textContent = '';
    for (const r of rows) {
      const li = template.content.firstElementChild.cloneNode(true);
      li.dataset.id = r.id;
      li.querySelector('.thumb').innerHTML = CAR_ICON;
      const link = li.querySelector('.report-link');
      link.href = `/rapport?id=${encodeURIComponent(r.id)}`;
      link.textContent = r.title;
      li.querySelector('[data-meta]').textContent = [date(r.createdAt), r.regnr].filter(Boolean).join(' · ');
      li.querySelector('[data-score]').textContent = `${Number(r.score).toLocaleString('nb-NO')}/10`;
      li.querySelector('[data-score]').title = r.verdict;
      li.querySelector('[data-delete]').setAttribute('aria-label', `Slett rapporten for ${r.title}`);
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
    await call('DELETE', `/api/reports/${encodeURIComponent(r.id)}`);
    li.remove();
    status.textContent = 'Rapporten er slettet.';
  } catch (e) {
    status.textContent = e.message;
  }
}

load();
