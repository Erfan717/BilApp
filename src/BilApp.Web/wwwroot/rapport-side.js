import { call } from './http.js';
import { renderReport } from './report.js';

const id = new URLSearchParams(location.search).get('id');
const status = document.getElementById('report-status');
const actions = document.querySelector('.report-actions');

async function load() {
  if (!id) {
    status.innerHTML = 'Mangler rapport. <a href="/mine-rapporter">Gå til Mine rapporter</a>.';
    return;
  }
  try {
    const data = await call('GET', `/api/reports/${encodeURIComponent(id)}`);
    status.textContent = '';
    renderReport(document.getElementById('report'), { ...data.report, id: data.id });
    document.title = `${data.report.car.make} ${data.report.car.model} – BilApp`;
    actions.hidden = false;
  } catch (e) {
    status.textContent = e.message;
  }
}

document.querySelector('[data-print]').addEventListener('click', () => window.print());
document.querySelector('[data-delete]').addEventListener('click', async () => {
  if (!window.confirm('Slette rapporten for godt?')) return;
  try {
    await call('DELETE', `/api/reports/${encodeURIComponent(id)}`);
    location.href = '/mine-rapporter';
  } catch (e) {
    status.textContent = e.message;
  }
});

load();
