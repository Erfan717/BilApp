import { renderReport } from './report.js';

const status = document.getElementById('report-status');
try {
  const res = await fetch('/api/example-report');
  if (!res.ok) throw new Error();
  const report = await res.json();
  status.textContent = '';
  renderReport(document.getElementById('report'), report);
} catch {
  status.textContent = 'Kunne ikke hente eksempelrapporten. Prøv igjen senere.';
}
