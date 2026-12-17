import { setupReview } from './review.js';
import { renderReport, esc, CAR_ICON } from './report.js';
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
  price: 'annonsepris', fuel: 'drivstoff', gearbox: 'girkasse'
};
const definite = {
  merke: 'merket', modell: 'modellen', årsmodell: 'årsmodellen', kilometerstand: 'kilometerstanden',
  annonsepris: 'annonseprisen', drivstoff: 'drivstoffet', girkasse: 'girkassen'
};
let showErrors = false;

function updateChecklist() {
  const missing = [];
  for (const [key, name] of Object.entries(fieldNames)) {
    const input = form.elements[key];
    const empty = !input.value.trim() || !input.validity.valid;
    const error = input.closest('label').querySelector('.field-error');
    const show = empty && showErrors;
    input.setAttribute('aria-invalid', String(show));
    error.hidden = !show;
    error.textContent = show ? `Fyll inn ${name}` : '';
    if (empty) missing.push(name);
  }
  const note = document.getElementById('missing');
  const filled = Object.keys(fieldNames).some((k) => form.elements[k].value.trim());
  note.textContent = !filled
    ? 'Fyll inn bilen, eller slå opp registreringsnummeret. Du kan endre alle feltene.'
    : missing.length
      ? `Vi mangler ${new Intl.ListFormat('nb').format(missing.map((m) => definite[m]))}. Resten kan du endre om nødvendig.`
      : 'Alt er fylt ut. Sjekk at opplysningene stemmer.';
  const car = `${form.elements.make.value} ${form.elements.model.value}`.trim();
  document.getElementById('panel-car').textContent = car || 'Bilen din';
  return missing;
}
form.addEventListener('input', updateChecklist);
form.addEventListener('change', updateChecklist);
document.getElementById('panel-thumb').innerHTML = CAR_ICON;
updateChecklist();

function loadListing(data) {
  if (LISTING_FIELDS.some(k => form.elements[k].value.trim()) &&
      !window.confirm('Erstatte opplysningene i skjemaet med denne annonsen?')) return false;
  resetReview();
  for (const key of [...LISTING_FIELDS, ...EXTRA_FIELDS]) setField(key, data[key]);
  clearVehicle();
  hideResult();
  updateChecklist();
  document.getElementById('bilen').focus();
  return true;
}

document.getElementById('finnBtn').addEventListener('click', async () => {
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
  if (loadListing(example)) status('finnStatus', 'Fiktiv bil fylt inn. Legg inn kilometerstand og girkasse.');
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
  showErrors = true;
  if (updateChecklist().length) {
    form.querySelector('[aria-invalid="true"]')?.focus();
    return;
  }
  const body = Object.fromEntries(new FormData(form));
  // Send bare oppslaget hvis det gjelder registreringsnummeret som står i skjemaet nå.
  body.vehicle = vehicle && plate(vehicle.regnr) === plate(body.regnr) ? vehicle : null;
  await withBusy(document.getElementById('submitBtn'), async () => {
    const progress = showAnalyzing(body);
    try {
      const r = await api('/api/evaluate', body);
      await progress.finish();
      render(r);
    } catch (e) {
      progress.stop();
      showNotice(e.message);
    }
  });
});

// «Vi vurderer bilen»: fremdrift mens rapporten lages. Stegene er de samme som rapporten består av.
const STEPS = ['Beregner markedsverdi', 'Beregner verditap', 'Ser etter kjente feil', 'Kontrollerer offentlige opplysninger', 'Leser annonseteksten', 'Lager forslag til bud'];
function showAnalyzing(body) {
  formView.hidden = true;
  result.hidden = false;
  result.innerHTML = `
    <section class="analyzing" aria-busy="true">
      <h1 tabindex="-1">Vi vurderer bilen</h1>
      <p class="meta"><span>${esc(`${body.make} ${body.model}`.trim())}</span><span>${esc(body.year)}</span></p>
      <div class="progress">
        <div class="track" role="progressbar" aria-label="Fremdrift" aria-valuemin="0" aria-valuemax="100"><div class="fill"></div></div>
        <output>0 %</output>
      </div>
      <p class="progress-step" aria-live="polite">${STEPS[0]}</p>
    </section>`;
  result.querySelector('h1').focus();
  window.scrollTo({ top: 0 });
  const bar = result.querySelector('[role="progressbar"]');
  let pct = 0;
  const set = (v) => {
    pct = v;
    bar.querySelector('.fill').style.width = `${v}%`;
    bar.setAttribute('aria-valuenow', String(v));
    result.querySelector('output').textContent = `${v} %`;
    result.querySelector('.progress-step').textContent = STEPS[Math.min(STEPS.length - 1, Math.floor((v / 100) * STEPS.length))];
  };
  const timer = setInterval(() => set(Math.min(92, pct + 4)), 90);
  return {
    stop: () => clearInterval(timer),
    finish: async () => {
      clearInterval(timer);
      set(100);
      await new Promise((res) => setTimeout(res, 250));
    },
  };
}

const formView = document.getElementById('form-view');

function hideResult() {
  result.hidden = true;
  result.innerHTML = '';
  formView.hidden = false;
}

function showNotice(message) {
  formView.hidden = false;
  result.hidden = false;
  result.innerHTML = `<p class="notice" role="alert">${esc(message)}</p>`;
  result.scrollIntoView({ behavior: 'smooth', block: 'start' });
}

function render(r) {
  if (!r.ok) {
    showNotice(r.message);
    return;
  }
  // Lagrede rapporter åpnes på egen side, så adressen kan deles og bokmerkes.
  if (r.id) {
    window.location.href = `/rapport?id=${encodeURIComponent(r.id)}`;
    return;
  }
  renderReport(result, r, {
    actions: '<p><button type="button" class="link" id="editBtn">Endre opplysningene</button></p>',
  });
  document.getElementById('editBtn').addEventListener('click', hideResult);
}

// FINN-lenke eller registreringsnummer fra forsiden: fyll inn og hent automatisk.
const startParams = new URLSearchParams(window.location.search);
const finnFromStart = startParams.get('finn');
const fromStart = startParams.get('regnr');
if (finnFromStart) {
  document.getElementById('finnUrl').value = finnFromStart;
  document.getElementById('finnBtn').click();
} else if (fromStart) {
  form.elements.regnr.value = fromStart.toUpperCase();
  document.getElementById('svvBtn').click();
}
