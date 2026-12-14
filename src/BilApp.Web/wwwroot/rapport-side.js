import { call } from './http.js';
import { renderReport } from './report.js';

const id = new URLSearchParams(location.search).get('id');
const status = document.getElementById('report-status');
const root = document.getElementById('report');

async function load() {
  if (!id) {
    status.innerHTML = 'Mangler rapport. <a href="/mine-rapporter">Gå til Mine rapporter</a>.';
    return;
  }
  try {
    const data = await call('GET', `/api/reports/${encodeURIComponent(id)}`);
    status.textContent = '';
    status.hidden = true;
    renderReport(root, { ...data.report, id: data.id }, {
      back: { href: '/mine-rapporter', label: 'Mine rapporter' },
      actions: '<p><button type="button" class="link" data-delete>Slett rapporten</button></p>',
    });
    document.title = `${data.report.car.make} ${data.report.car.model} – BilApp`;
    root.querySelector('[data-delete]').addEventListener('click', remove);
  } catch (e) {
    status.textContent = e.message;
  }
}

async function remove() {
  if (!window.confirm('Slette rapporten for godt?')) return;
  try {
    await call('DELETE', `/api/reports/${encodeURIComponent(id)}`);
    location.href = '/mine-rapporter';
  } catch (e) {
    status.hidden = false;
    status.textContent = e.message;
  }
}

load();
