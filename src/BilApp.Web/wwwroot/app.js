import { setupReview } from './review.js';
import { renderReport, esc } from './report.js';
const form = document.getElementById('carForm');
const result = document.getElementById('result');
let vehicle = null;
const resetReview = setupReview(form, api);

async function api(path, body) {
  const res = await fetch(path, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  });
  if (res.status === 402) {
    window.location.href = '/betaling';
    throw new Error('Du har brukt opp gratisvurderingene.');
  }
  if (res.status === 401) {
    window.location.href = '/logg-inn?retur=/vurder';
    throw new Error('Du må logge inn på nytt.');
  }
  const data = await res.json().catch(() => ({}));
  if (!res.ok) throw new Error(data.error || `Feil (${res.status})`);
  return data;
}

// Samme regler som på serveren: «El + bensin» og «Ladbar hybrid» er hybrid.
function canonicalFuel(value) {
  const f = String(value || '').trim().toLowerCase();
  if (!f) return '';
  if (f.includes('hybrid') || f.includes('+') || f === 'phev' || f === 'ladbar') return 'hybrid';
  if (f.startsWith('el') || f === 'electric') return 'elektrisk';
  if (f.includes('diesel')) return 'diesel';
  if (f.includes('bensin') || f === 'petrol') return 'bensin';
  return '';
}

function canonicalGearbox(value) {
  const g = String(value || '').trim().toLowerCase();
  if (g.startsWith('auto')) return 'automat';
  if (g.startsWith('man')) return 'manuell';
  return '';
}

function setField(name, value) {
  const el = form.elements[name];
  if (!el) return;
  let v = value === null || value === undefined ? '' : String(value);
  if (name === 'fuel') v = canonicalFuel(v);
  if (name === 'gearbox') v = canonicalGearbox(v);
  el.value = v;
  el.classList.toggle('filled', v !== '');
}

function clearVehicle() {
  vehicle = null;
  status('svvStatus', '');
}

function status(id, text, kind = '') {
  const el = document.getElementById(id);
  el.textContent = text;
  el.className = `status ${kind}`;
}

async function withBusy(button, fn) {
  button.setAttribute('aria-busy', 'true');
  button.disabled = true;
  try {
    return await fn();
  } finally {
    button.removeAttribute('aria-busy');
    button.disabled = false;
  }
}

const LISTING_FIELDS = ['make', 'model', 'year', 'km', 'price', 'fuel', 'gearbox', 'regnr', 'equipment', 'description', 'comparables'];
const EXTRA_FIELDS = ['engineVariant', 'horsepower', 'drive', 'trim', 'serviceHistory', 'lastServiceKm', 'timingBeltKm', 'previousDamage', 'warranty', 'importStatus', 'sellerType', 'batteryHealth'];

const fieldNames = {
  make: 'merke', model: 'modell', year: 'årsmodell', km: 'kilometerstand',
  price: 'pris', fuel: 'drivstoff', gearbox: 'girkasse'
};

function updateChecklist() {
  const missing = [];
  for (const [key, name] of Object.entries(fieldNames)) {
    const input = form.elements[key];
    const empty = !input.value.trim() || !input.validity.valid;
    input.classList.toggle('incomplete', empty);
    if (empty) missing.push(name);
  }
  const note = document.getElementById('missing');
  note.textContent = missing.length
    ? 'Fyll inn eller korriger ' + new Intl.ListFormat('nb').format(missing) + '.'
    : 'Alle nødvendige felt er fylt ut. Sjekk opplysningene før du går videre.';
  note.classList.toggle('ready', !missing.length);
}
form.addEventListener('input', updateChecklist);
updateChecklist();

function loadListing(data) {
  if (LISTING_FIELDS.some(k => form.elements[k].value.trim()) &&
      !window.confirm('Erstatte opplysningene i skjemaet med denne annonsen?')) return false;
  resetReview();
  for (const key of [...LISTING_FIELDS, ...EXTRA_FIELDS]) setField(key, data[key]);
  clearVehicle();
  hideResult();
  updateChecklist();
  document.getElementById('bilen').scrollIntoView({ block: 'start' });
  return true;
}

document.getElementById('finnForm').addEventListener('submit', async (ev) => {
  ev.preventDefault();
  const url = document.getElementById('finnUrl').value.trim();
  if (!url) {
    status('finnStatus', 'Lim inn en lenke til en FINN-annonse først.', 'error');
    return;
  }
  status('finnStatus', 'Henter annonsen …');
  await withBusy(document.getElementById('finnBtn'), async () => {
    try {
      const d = await api('/api/finn', { url });
      status('finnStatus', loadListing(d) ? 'Annonsen er hentet.' : 'Import avbrutt.');
    } catch (e) {
      status('finnStatus', `${e.message} Du kan fylle inn feltene selv i stedet.`, 'error');
    }
  });
});

document.getElementById('exampleBtn').addEventListener('click', () => {
  const example = {
    make: 'Volkswagen', model: 'Golf 1.4 TSI', year: '2016', km: '185 000', price: '139 000',
    fuel: 'bensin', gearbox: 'automat', regnr: '', equipment: 'Ryggekamera, vinterhjul',
    description: 'Pen og velholdt bil med nye vinterdekk. Selges som den står.',
    comparables: '125 000\n119 000\n135 000',
  };
  // Demonstrer en ufullstendig annonse uten å starte vurderingen.
  example.km = '';
  example.gearbox = '';
  if (loadListing(example)) status('finnStatus', 'Fiktiv eksempelannonse lastet.');
});

document.getElementById('svvBtn').addEventListener('click', async (ev) => {
  status('svvStatus', 'Slår opp hos Statens vegvesen …');
  await withBusy(ev.currentTarget, async () => {
    try {
      vehicle = await api('/api/vegvesen', { regnr: form.elements.regnr.value });
      if (!form.elements.make.value) setField('make', vehicle.make);
      if (!form.elements.model.value) setField('model', vehicle.model);
      if (!form.elements.year.value) setField('year', vehicle.year);
      if (!form.elements.fuel.value) setField('fuel', vehicle.fuel);
      if (!form.elements.gearbox.value) setField('gearbox', vehicle.gearbox);
      if (!form.elements.importStatus.value) setField('importStatus', vehicle.imported ? 'importert' : 'norsk');
      if (!form.elements.horsepower.value && vehicle.horsepower) setField('horsepower', vehicle.horsepower);
      updateChecklist();
      const parts = [`${vehicle.make} ${vehicle.model}`.trim(), vehicle.year && `første gang registrert ${vehicle.year}`, vehicle.inspectionDeadline && `EU-kontroll innen ${vehicle.inspectionDeadline}`].filter(Boolean);
      status('svvStatus', `Fant: ${parts.join(', ')}.`, 'ok');
    } catch (e) {
      vehicle = null;
      status('svvStatus', e.message, 'error');
    }
  });
});

form.elements.regnr.addEventListener('input', clearVehicle);

form.addEventListener('reset', () => {
  setTimeout(() => {
    for (const el of form.elements) el.classList?.remove('filled');
    clearVehicle();
    hideResult();
    updateChecklist();
    status('finnStatus', '');
  });
});

const plate = (s) => String(s || '').replace(/[\s-]/g, '').toUpperCase();

form.addEventListener('submit', async (ev) => {
  ev.preventDefault();
  const body = Object.fromEntries(new FormData(form));
  // Send bare oppslaget hvis det gjelder registreringsnummeret som står i skjemaet nå.
  body.vehicle = vehicle && plate(vehicle.regnr) === plate(body.regnr) ? vehicle : null;
  await withBusy(document.getElementById('submitBtn'), async () => {
    try {
      showAnalyzing();
      render(await api('/api/evaluate', body));
    } catch (e) {
      showNotice(e.message);
    }
  });
});

// «Analyse pågår»: vises mens rapporten lages.
function showAnalyzing() {
  result.hidden = false;
  result.innerHTML = `
    <section class="analyzing" aria-live="polite" aria-busy="true">
      <h2>Analyserer bilen …</h2>
      <progress aria-label="Analyse pågår"></progress>
      <ul class="analyzing-steps">
        <li>Beregner markedsverdi og verditap</li>
        <li>Ser etter kjente feil for modellen</li>
        <li>Kontrollerer offentlige opplysninger</li>
        <li>Leser annonseteksten</li>
      </ul>
    </section>`;
  result.scrollIntoView({ behavior: 'smooth', block: 'start' });
}

function hideResult() {
  result.hidden = true;
  result.innerHTML = '';
}

function showNotice(message) {
  result.hidden = false;
  result.innerHTML = `<div class="card"><p class="notice">${esc(message)}</p></div>`;
  result.scrollIntoView({ behavior: 'smooth', block: 'start' });
}

function render(r) {
  if (!r.ok) {
    showNotice(r.message);
    return;
  }
  result.hidden = false;
  renderReport(result, r);
  const actions = document.createElement('div');
  actions.className = 'result-actions';
  actions.innerHTML = `
    ${r.id ? `<p class="saved-note">Lagret i <a href="/rapport?id=${esc(r.id)}">Mine rapporter</a>.</p>` : ''}
    <button type="button" class="btn secondary" id="printBtn">Last ned som PDF</button>
    <button type="button" class="btn secondary" id="editBtn">Endre opplysninger</button>
    <button type="button" class="btn ghost" id="newBtn">Vurder en annen bil</button>`;
  result.append(actions);
  document.getElementById('printBtn').addEventListener('click', () => window.print());
  document.getElementById('editBtn').addEventListener('click', () => document.getElementById('bilen').scrollIntoView({ behavior: 'smooth' }));
  document.getElementById('newBtn').addEventListener('click', () => {
    form.reset();
    document.getElementById('finnUrl').value = '';
    window.scrollTo({ top: 0, behavior: 'smooth' });
    document.getElementById('finnUrl').focus({ preventScroll: true });
  });
  result.scrollIntoView({ behavior: 'smooth', block: 'start' });
}
