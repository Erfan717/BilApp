import { renderReport } from './report.js';

const status = document.getElementById('report-status');
try {
  const res = await fetch('/api/example-report');
  if (!res.ok) throw new Error();
  const report = await res.json();
  status.hidden = true;
  renderReport(document.getElementById('report'), report, { back: { href: '/', label: 'Til forsiden' } });
} catch {
  status.textContent = 'Kunne ikke hente eksempelrapporten. Prøv igjen senere.';
}
