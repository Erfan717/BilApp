import { setupReview } from './review.js';
import { mountBid } from './bid.js';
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
  for (const key of LISTING_FIELDS) setField(key, data[key]);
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
      render(await api('/api/evaluate', body));
    } catch (e) {
      showNotice(e.message);
    }
  });
});

function hideResult() {
  result.hidden = true;
  result.innerHTML = '';
}

function showNotice(message) {
  result.hidden = false;
  result.innerHTML = `<div class="card"><p class="notice">${esc(message)}</p></div>`;
  result.scrollIntoView({ behavior: 'smooth', block: 'start' });
}

const kr = (n) => `${Math.round(n).toLocaleString('nb-NO')} kr`;
const esc = (s) => String(s ?? '').replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
const ICON = { good: '✓', bad: '✕', warn: '!', neutral: 'i' };
const SEV = { 1: 'Sjekk', 2: 'Kjent problem', 3: 'Alvorlig' };
const tone = (score) => (score >= 7 ? 'good' : score >= 5 ? 'warn' : 'bad');

function gauge(score) {
  const r = 54;
  const c = 2 * Math.PI * r;
  const offset = c * (1 - score / 10);
  return `
    <div class="gauge tone-${tone(score)}" role="img" aria-label="Poengsum ${score} av 10">
      <svg viewBox="0 0 132 132" aria-hidden="true">
        <circle class="track" cx="66" cy="66" r="${r}" fill="none" stroke-width="12"/>
        <circle class="bar" cx="66" cy="66" r="${r}" fill="none" stroke="currentColor" stroke-width="12"
          stroke-linecap="round" stroke-dasharray="${c}" stroke-dashoffset="${c}" data-offset="${offset}"/>
      </svg>
      <div class="value"><strong>${score}</strong><span>av 10</span></div>
    </div>`;
}

function priceBar(r) {
  const [lo, hi] = r.fairPriceRange;
  const min = Math.min(lo, r.price) * 0.85;
  const max = Math.max(hi, r.price) * 1.12;
  const pos = (v) => `${(((v - min) / (max - min)) * 100).toFixed(1)}%`;
  return `
    <div class="pricebar" aria-hidden="true">
      <div class="range" style="left:${pos(lo)};right:calc(100% - ${pos(hi)})"></div>
      <span class="marker-label top" style="left:${pos(r.fairPrice)}">Riktig pris</span>
      <div class="marker fair" style="left:${pos(r.fairPrice)}"></div>
      <div class="marker ask" style="left:${pos(r.price)}"></div>
      <span class="marker-label bottom" style="left:${pos(r.price)}">Prisen i annonsen</span>
    </div>`;
}

function item(type, title, text, extra = '') {
  return `<li class="item ${type}"><span class="ic" aria-hidden="true">${ICON[type]}</span><div><b>${esc(title)}:</b> ${esc(text)}${extra}</div></li>`;
}

function render(r) {
  if (!r.ok) {
    showNotice(r.message);
    return;
  }
  const diff = r.price - r.fairPrice;
  const diffText = diff > 0 ? `${kr(diff)} over anslaget` : diff < 0 ? `${kr(-diff)} under anslaget` : 'Lik anslaget';
  const problems = [
    ...r.redFlags.map((f) => item('bad', 'Rødt flagg', f.text, ` <span class="quote">(«${esc(f.match)}»)</span>`)),
    ...r.weakPoints.map((w) => item(w.severity >= 3 ? 'bad' : w.severity === 2 ? 'warn' : 'neutral', SEV[w.severity], w.text)),
  ];

  result.hidden = false;
  result.innerHTML = `
    <div class="card">
      <div class="summary">
        ${gauge(r.score)}
        <div>
          <h2 class="verdict tone-${tone(r.score)}">${esc(r.verdict)}</h2>
          <p>${r.model ? `${esc(r.model)}. ` : ''}Riktig pris anslått til <strong>${kr(r.fairPrice)}</strong>.</p>
          <p class="muted">Sikkerhet på prisanslaget: ${esc(r.confidence)}.</p>
        </div>
      </div>
      <div class="pricebox">
        <div class="price-figures">
          <div class="figure"><small>Prisen i annonsen</small><strong>${kr(r.price)}</strong></div>
          <div class="figure"><small>Vårt anslag</small><strong>${kr(r.fairPriceRange[0])}–${kr(r.fairPriceRange[1])}</strong></div>
          <div class="figure"><small>Forskjell</small><strong class="${diff > 0 ? 'tone-bad' : 'tone-good'}">${diffText}</strong></div>
        </div>
        ${priceBar(r)}
        <p class="basis">Grunnlag: ${esc(r.priceBasis)}.</p>
        <div id="report-bid"></div>
      </div>
    </div>

    ${problems.length ? `
    <div class="card">
      <h3 class="section-title">Dette bør du sjekke <span class="count">${problems.length}</span></h3>
      <ul class="items">${problems.join('')}</ul>
    </div>` : ''}

    <div class="card">
      <h3 class="section-title">Funn</h3>
      <ul class="items">${r.findings.map((f) => item(f.type, f.area, f.text)).join('')}</ul>
    </div>

    <div class="card">
      <h3 class="section-title">Tips til forhandlingen</h3>
      <ol class="tips">${r.tips.map((t) => `<li><span>${esc(t)}</span></li>`).join('')}</ol>
    </div>

    <div class="result-actions">
      <button type="button" class="btn secondary" id="editBtn">Endre opplysninger</button>
      <button type="button" class="btn ghost" id="newBtn">Vurder en annen bil</button>
    </div>
  `;

  mountBid(document.getElementById('report-bid'), r.price, r.fairPriceRange);
  document.getElementById('editBtn').addEventListener('click', () => document.getElementById('bilen').scrollIntoView({ behavior: 'smooth' }));
  document.getElementById('newBtn').addEventListener('click', () => {
    form.reset();
    document.getElementById('finnUrl').value = '';
    window.scrollTo({ top: 0, behavior: 'smooth' });
    document.getElementById('finnUrl').focus({ preventScroll: true });
  });

  result.scrollIntoView({ behavior: 'smooth', block: 'start' });
  // Fyll måleren etter at den er tegnet, så animasjonen synes.
  requestAnimationFrame(() => requestAnimationFrame(() => {
    const bar = result.querySelector('.gauge .bar');
    if (bar) bar.style.strokeDashoffset = bar.dataset.offset;
  }));
}

