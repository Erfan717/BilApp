const form = document.getElementById('carForm');
const result = document.getElementById('result');
let vehicle = null;

async function api(path, body) {
  const res = await fetch(path, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  });
  const data = await res.json().catch(() => ({}));
  if (!res.ok) throw new Error(data.error || `Feil (${res.status})`);
  return data;
}

function setField(name, value) {
  if (value === null || value === undefined || value === '') return;
  const el = form.elements[name];
  if (!el) return;
  if (el.tagName === 'SELECT') {
    const v = String(value).toLowerCase();
    const opt = [...el.options].find((o) => o.value && (v.startsWith(o.value.slice(0, 4)) || (o.value === 'hybrid' && v.includes('hybrid')) || (o.value === 'elektrisk' && v.startsWith('el'))));
    if (opt) el.value = opt.value;
  } else {
    el.value = value;
  }
  el.classList.add('filled');
}

function status(id, text, kind = '') {
  const el = document.getElementById(id);
  el.textContent = text;
  el.className = `status ${kind}`;
}

document.getElementById('finnBtn').addEventListener('click', async () => {
  const url = document.getElementById('finnUrl').value;
  status('finnStatus', 'Henter annonsen …');
  try {
    const d = await api('/api/finn', { url });
    for (const k of ['make', 'model', 'year', 'km', 'price', 'fuel', 'gearbox', 'regnr', 'equipment', 'description']) setField(k, d[k]);
    const missing = ['make', 'model', 'year', 'km', 'price'].filter((k) => !d[k]);
    status('finnStatus', missing.length
      ? `Hentet «${d.title || 'annonsen'}». Fyll inn det som mangler, og sjekk feltene.`
      : `Hentet «${d.title}». Sjekk at feltene stemmer.`, 'ok');
  } catch (e) {
    status('finnStatus', `${e.message} Fyll inn feltene for hånd i stedet.`, 'error');
  }
});

document.getElementById('svvBtn').addEventListener('click', async () => {
  status('svvStatus', 'Slår opp hos Statens vegvesen …');
  try {
    vehicle = await api('/api/vegvesen', { regnr: form.elements.regnr.value });
    if (!form.elements.make.value) setField('make', vehicle.make);
    if (!form.elements.model.value) setField('model', vehicle.model);
    if (!form.elements.year.value) setField('year', vehicle.year);
    if (!form.elements.fuel.value) setField('fuel', vehicle.fuel);
    const parts = [`${vehicle.make} ${vehicle.model}`.trim(), vehicle.year && `første gang registrert ${vehicle.year}`, vehicle.kontrollfrist && `EU-kontroll innen ${vehicle.kontrollfrist}`].filter(Boolean);
    status('svvStatus', `Fant: ${parts.join(', ')}.`, 'ok');
  } catch (e) {
    vehicle = null;
    status('svvStatus', e.message, 'error');
  }
});

form.elements.regnr.addEventListener('input', () => { vehicle = null; });

form.addEventListener('submit', async (ev) => {
  ev.preventDefault();
  const body = Object.fromEntries(new FormData(form));
  body.vehicle = vehicle;
  try {
    render(await api('/api/evaluate', body));
  } catch (e) {
    result.hidden = false;
    result.innerHTML = `<p class="status error">${esc(e.message)}</p>`;
  }
});

const kr = (n) => `${Math.round(n).toLocaleString('nb-NO')} kr`;
const esc = (s) => String(s).replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
const ICON = { good: '✓', bad: '✕', warn: '!', neutral: '•' };
const SEV = { 1: 'Sjekk', 2: 'Kjent problem', 3: 'Alvorlig' };

function render(r) {
  result.hidden = false;
  if (!r.ok) {
    result.innerHTML = `<p class="status error">${esc(r.message)}</p>`;
    return;
  }
  const scoreClass = r.score >= 7 ? 'good' : r.score >= 5 ? 'warn' : 'bad';
  const diff = r.price - r.fairPrice;
  result.innerHTML = `
    <div class="summary">
      <div class="score ${scoreClass}" aria-label="Poengsum ${r.score} av 10"><span>${r.score}</span><small>/10</small></div>
      <div>
        <h2>${esc(r.verdict)}</h2>
        <p>Riktig pris anslått til <strong>${kr(r.fairPrice)}</strong> (${kr(r.fairPriceRange[0])}–${kr(r.fairPriceRange[1])}).
        Prisen er ${diff > 0 ? `<strong>${kr(diff)} over</strong>` : diff < 0 ? `<strong>${kr(-diff)} under</strong>` : 'lik'} anslaget.</p>
        <p class="muted">Grunnlag: ${esc(r.priceBasis)}. Sikkerhet: ${esc(r.confidence)}.</p>
      </div>
    </div>

    <h3>Funn</h3>
    <ul class="findings">
      ${r.findings.map((f) => `<li class="${f.type}"><span class="icon">${ICON[f.type]}</span><b>${esc(f.area)}:</b> ${esc(f.text)}</li>`).join('')}
      ${r.redFlags.map((f) => `<li class="bad"><span class="icon">✕</span><b>Rødt flagg:</b> ${esc(f.text)} <span class="muted">(«${esc(f.match)}»)</span></li>`).join('')}
    </ul>

    ${r.weakPoints.length ? `
      <h3>Kjente svakheter for ${esc(r.model)}</h3>
      <ul class="findings">
        ${r.weakPoints.map((w) => `<li class="${w.severity >= 3 ? 'bad' : w.severity === 2 ? 'warn' : 'neutral'}"><span class="icon">${w.severity >= 2 ? '!' : '•'}</span><b>${SEV[w.severity]}:</b> ${esc(w.text)}</li>`).join('')}
      </ul>` : ''}

    <h3>Tips til forhandlingen</h3>
    <ol class="tips">${r.tips.map((t) => `<li>${esc(t)}</li>`).join('')}</ol>
  `;
  result.scrollIntoView({ behavior: 'smooth', block: 'start' });
}
