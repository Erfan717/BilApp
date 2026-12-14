// Tegner hele rapporten fra /api/evaluate. Brukes både rett etter vurderingen og for lagrede rapporter.
// Markeringen er bevisst enkel og semantisk, med klasser og data-attributter som designet kan style.
import { mountBid } from './bid.js';

export const kr = (n) => `${Math.round(n).toLocaleString('nb-NO')} kr`;
const km = (n) => `${Math.round(n).toLocaleString('nb-NO')} km`;
const dec = (n) => Number(n).toLocaleString('nb-NO', { minimumFractionDigits: 1, maximumFractionDigits: 1 });
export const esc = (s) => String(s ?? '').replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
export const tone = (score) => (score >= 7 ? 'good' : score >= 5 ? 'warn' : 'bad');

const STATUS = { ok: 'OK', advarsel: 'Advarsel', avvik: 'Avvik', ikke_kontrollert: 'Ikke kontrollert' };
const STATUS_TONE = { ok: 'good', advarsel: 'warn', avvik: 'bad', ikke_kontrollert: 'neutral' };
const AD_KIND = {
  rodt_flagg: 'Røde flagg',
  uklar: 'Uklare formuleringer',
  dokumenter: 'Bør dokumenteres',
  positiv: 'Positive opplysninger',
  mangler: 'Mangler i annonsen',
};
const SEVERITY_TONE = { høy: 'bad', middels: 'warn', lav: 'neutral' };

function section(id, title, body, extraClass = '') {
  return `<section class="report-section ${extraClass}" id="r-${id}" aria-labelledby="r-${id}-h">
    <h2 class="section-title" id="r-${id}-h">${esc(title)}</h2>${body}</section>`;
}

function list(items) {
  return items.length ? `<ul>${items.map((i) => `<li>${esc(i)}</li>`).join('')}</ul>` : '';
}

function gauge(score) {
  const r = 54;
  const c = 2 * Math.PI * r;
  const offset = c * (1 - score / 10);
  return `
    <div class="gauge tone-${tone(score)}" role="img" aria-label="Poengsum ${dec(score)} av 10">
      <svg viewBox="0 0 132 132" aria-hidden="true">
        <circle class="track" cx="66" cy="66" r="${r}" fill="none" stroke-width="12"/>
        <circle class="bar" cx="66" cy="66" r="${r}" fill="none" stroke="currentColor" stroke-width="12"
          stroke-linecap="round" stroke-dasharray="${c}" stroke-dashoffset="${c}" data-offset="${offset}"/>
      </svg>
      <div class="value"><strong>${dec(score)}</strong><span>av 10</span></div>
    </div>`;
}

function summary(r) {
  const s = r.score;
  const car = r.car;
  return `
    <section class="report-section report-summary" aria-labelledby="r-sum-h">
      <div class="summary">
        ${gauge(s.total)}
        <div>
          <h2 class="verdict tone-${tone(s.total)}" id="r-sum-h">${esc(s.verdict)}</h2>
          <p class="report-car">${esc(car.make)} ${esc(car.model)} · ${car.year}${car.km != null ? ` · ${km(car.km)}` : ''} · ${kr(car.price)}</p>
          <p data-reliability="${esc(s.reliability)}">${esc(s.reliabilityReason)}</p>
        </div>
      </div>
      ${s.overrides.length ? `<div class="notice tone-bad" role="alert"><strong>Viktig:</strong>${list(s.overrides.map((o) => o.reason))}</div>` : ''}
      ${r.history.liens.status !== 'ok' ? `<p class="notice tone-warn" data-liens="${esc(r.history.liens.status)}"><strong>Heftelser:</strong> ${esc(r.history.liens.note ?? r.history.liens.value ?? '')}</p>` : ''}
    </section>`;
}

function scoreBreakdown(s) {
  const rows = s.categories.map((c) => `
    <tr data-key="${esc(c.key)}">
      <th scope="row">${esc(c.label)}</th>
      <td>${c.weight} %</td>
      <td>${c.score == null ? '<span class="muted">Ikke vurdert</span>' : `<span class="tone-${tone(c.score)}">${dec(c.score)}</span>`}</td>
      <td>${esc(c.explanation)}</td>
    </tr>`).join('');
  return section('poeng', 'Slik er poengsummen regnet ut', `
    <div class="table-wrap"><table class="score-table">
      <thead><tr><th scope="col">Kategori</th><th scope="col">Vekt</th><th scope="col">Poeng</th><th scope="col">Begrunnelse</th></tr></thead>
      <tbody>${rows}</tbody>
      <tfoot><tr><th scope="row">Samlet</th><td>100 %</td><td>${dec(s.total)}</td><td>${esc(s.verdict)}</td></tr></tfoot>
    </table></div>
    <p class="basis">${esc(s.explanation)}</p>`);
}

function quality(q) {
  const missing = q.fields.filter((f) => f.status === 'mangler');
  return section('data', 'Datagrunnlag', `
    <p><strong>${q.percent} %</strong> komplett (${esc(q.level)}).</p>
    <meter min="0" max="100" low="55" high="75" optimum="100" value="${q.percent}">${q.percent} %</meter>
    ${q.improvements.length ? `<h3>Dette vil forbedre vurderingen</h3>${list(q.improvements)}` : ''}
    ${missing.length ? `<p class="muted">Mangler: ${esc(missing.map((f) => f.label.toLowerCase()).join(', '))}.</p>` : ''}`);
}

function priceBar(p) {
  const min = Math.min(p.low, p.askingPrice) * 0.85;
  const max = Math.max(p.high, p.askingPrice) * 1.12;
  const pos = (v) => `${(((v - min) / (max - min)) * 100).toFixed(1)}%`;
  return `
    <div class="pricebar" aria-hidden="true">
      <div class="range" style="left:${pos(p.low)};right:calc(100% - ${pos(p.high)})"></div>
      <span class="marker-label top" style="left:${pos(p.marketValue)}">Markedsverdi</span>
      <div class="marker fair" style="left:${pos(p.marketValue)}"></div>
      <div class="marker ask" style="left:${pos(p.askingPrice)}"></div>
      <span class="marker-label bottom" style="left:${pos(p.askingPrice)}">Annonsepris</span>
    </div>`;
}

function price(p) {
  const diff = p.diffKr > 0 ? `${kr(p.diffKr)} over` : p.diffKr < 0 ? `${kr(-p.diffKr)} under` : 'Lik';
  return section('pris', 'Markedspris og prisvurdering', `
    <p class="conclusion">${esc(p.conclusion)}</p>
    <dl class="figures">
      <div><dt>Annonsepris</dt><dd>${kr(p.askingPrice)}</dd></div>
      <div><dt>Estimert markedsverdi</dt><dd>${kr(p.marketValue)}</dd></div>
      <div><dt>Normalt prisintervall</dt><dd>${kr(p.low)}–${kr(p.high)}</dd></div>
      <div><dt>Prisavvik</dt><dd class="${p.diffKr > 0 ? 'tone-bad' : 'tone-good'}">${diff} (${p.diffPercent > 0 ? '+' : ''}${dec(p.diffPercent)} %)</dd></div>
      <div><dt>Sikkerhet</dt><dd>${esc(p.confidence)}</dd></div>
    </dl>
    ${priceBar(p)}
    <p class="basis">Grunnlag: ${esc(p.basis)}</p>
    ${list(p.notes)}`);
}

function depreciationChart(d) {
  const w = 600, h = 240, padL = 70, padR = 16, padT = 16, padB = 32;
  const pts = [{ years: 0, value: d.startValue, low: d.startValue, high: d.startValue }, ...d.points];
  const maxV = Math.max(d.askingPrice, ...pts.map((p) => p.high)) * 1.05;
  const minV = Math.min(...pts.map((p) => p.low)) * 0.9;
  const x = (t) => padL + (t / 5) * (w - padL - padR);
  const y = (v) => padT + (1 - (v - minV) / (maxV - minV)) * (h - padT - padB);
  const line = pts.map((p, i) => `${i ? 'L' : 'M'}${x(p.years).toFixed(1)},${y(p.value).toFixed(1)}`).join(' ');
  const band = [...pts.map((p) => `${x(p.years).toFixed(1)},${y(p.high).toFixed(1)}`),
    ...pts.slice().reverse().map((p) => `${x(p.years).toFixed(1)},${y(p.low).toFixed(1)}`)].join(' ');
  const ticks = [0, 1, 2, 3, 4, 5].map((t) => `<text x="${x(t)}" y="${h - 8}" text-anchor="middle">${t === 0 ? 'I dag' : `${t} år`}</text>`).join('');
  const yTicks = [minV, (minV + maxV) / 2, maxV].map((v) => `<text x="${padL - 8}" y="${y(v) + 4}" text-anchor="end">${Math.round(v / 1000)}k</text>`).join('');
  return `
    <svg class="dep-chart" viewBox="0 0 ${w} ${h}" role="img" aria-label="Graf over forventet verdi de neste fem årene">
      <polygon class="dep-band" points="${band}"/>
      <line class="dep-asking" x1="${padL}" x2="${w - padR}" y1="${y(d.askingPrice)}" y2="${y(d.askingPrice)}"/>
      <text class="dep-asking-label" x="${w - padR}" y="${y(d.askingPrice) - 6}" text-anchor="end">Annonsepris</text>
      <path class="dep-line" d="${line}" fill="none"/>
      ${pts.map((p) => `<circle class="dep-point" data-year="${p.years}" cx="${x(p.years)}" cy="${y(p.value)}" r="4"/>`).join('')}
      <g class="dep-axis">${ticks}${yTicks}</g>
    </svg>`;
}

function depreciation(d) {
  return section('verditap', 'Verditap og fremtidig salgsverdi', `
    ${depreciationChart(d)}
    <div class="dep-control">
      <label for="dep-years">Tidshorisont: <output id="dep-years-out">3 år</output></label>
      <input type="range" id="dep-years" min="1" max="5" step="1" value="3">
    </div>
    <dl class="figures" id="dep-figures" aria-live="polite"></dl>
    <details class="explain"><summary>Slik er det beregnet</summary>
      <p>${esc(d.explanation)}</p><p>${esc(d.uncertainty)}</p>
      <p>Standard kjørelengde: ${km(d.assumedKmPerYear)} i året.</p>
    </details>
    <div class="table-wrap"><table class="dep-table">
      <caption class="sr-only">Forventet verdi per år</caption>
      <thead><tr><th scope="col">År</th><th scope="col">Forventet verdi</th><th scope="col">Intervall</th><th scope="col">Naturlig verditap</th><th scope="col">Tap ved kjøp til annonsepris</th></tr></thead>
      <tbody>${d.points.map((p) => `<tr><th scope="row">${p.years}</th><td>${kr(p.value)}</td><td>${kr(p.low)}–${kr(p.high)}</td><td>${kr(p.lossKr)} (${dec(p.lossPercent)} %)</td><td>${kr(p.lossFromAsking)}</td></tr>`).join('')}</tbody>
    </table></div>`);
}

function mountDepreciation(root, d) {
  const input = root.querySelector('#dep-years');
  if (!input) return;
  const update = () => {
    const p = d.points[input.valueAsNumber - 1];
    root.querySelector('#dep-years-out').textContent = `${p.years} år`;
    root.querySelector('#dep-figures').innerHTML = `
      <div><dt>Estimert salgsverdi</dt><dd>${kr(p.value)} <small>(${kr(p.low)}–${kr(p.high)})</small></dd></div>
      <div><dt>Naturlig verditap</dt><dd>${kr(p.lossKr)} (${dec(p.lossPercent)} %)</dd></div>
      <div><dt>Per måned</dt><dd>${kr(p.monthlyLoss)}</dd></div>
      <div><dt>Tap ved kjøp til annonsepris</dt><dd>${kr(p.lossFromAsking)}</dd></div>`;
    root.querySelectorAll('.dep-point').forEach((c) => c.classList.toggle('active', Number(c.dataset.year) === p.years));
  };
  input.addEventListener('input', update);
  update();
}

function faults(rel) {
  if (!rel.hasModelData) {
    return section('feil', 'Kjente feil, svakheter og styrker', `
      <p>Vi har ikke kvalitetssikrede data om denne modellen ennå. Vi viser derfor ingen kjente feil, i stedet for å gjette.</p>
      <p class="basis">${esc(rel.disclaimer)}</p>`);
  }
  const faultHtml = rel.faults.map((f) => `
    <article class="fault" data-severity="${esc(f.severity)}">
      <h3><span class="tag tone-${SEVERITY_TONE[f.severity]}">${esc(f.severity === 'høy' ? 'Alvorlig' : f.severity === 'middels' ? 'Kjent problem' : 'Verdt å sjekke')}</span> ${esc(f.title)}</h3>
      <p>${esc(f.description)}</p>
      <dl class="fault-facts">
        <div><dt>Dokumentert forekomst</dt><dd>${esc(f.occurrence ?? 'Ikke dokumentert')}</dd></div>
        <div><dt>Typisk kilometerstand</dt><dd>${esc(f.typicalKm ?? 'Ikke dokumentert')}</dd></div>
        <div><dt>Reparasjonskostnad</dt><dd>${f.repairCost ? `${kr(f.repairCost[0])}–${kr(f.repairCost[1])}` : 'Ikke dokumentert'}</dd></div>
      </dl>
      ${f.symptoms.length ? `<h4>Vanlige symptomer</h4>${list(f.symptoms)}` : ''}
      ${f.whatToCheck.length ? `<h4>Hva du bør undersøke</h4>${list(f.whatToCheck)}` : ''}
      <h4>Spørsmål til selger</h4>${list(f.sellerQuestions)}
      <p class="source">${f.sources.length ? `Kilder: ${esc(f.sources.join(', '))}` : 'Kilde mangler.'} ${f.verified ? '' : '<span class="unverified">Ikke kvalitetssikret</span>'}</p>
    </article>`).join('');
  const strengths = rel.strengths.map((s) => `<li><strong>${esc(s.title)}:</strong> ${esc(s.description)}${s.verified ? '' : ' <span class="unverified">Ikke kvalitetssikret</span>'}</li>`).join('');
  return section('feil', 'Kjente feil, svakheter og styrker', `
    <p class="basis">${esc(rel.disclaimer)}</p>
    ${rel.faults.length ? faultHtml : `<p>Ingen kjente svakheter i vår database for ${esc(rel.matchedModel)} i denne årsmodellen.</p>`}
    <h3>Kjente styrker</h3>
    ${strengths ? `<ul>${strengths}</ul>` : '<p class="muted">Ingen dokumenterte styrker registrert for modellen ennå.</p>'}`);
}

function maintenance(m) {
  const rows = (items) => items.map((i) => `
    <tr data-status="${esc(i.status)}">
      <th scope="row">${esc(i.title)}</th><td>${esc(i.when)}</td><td>${kr(i.costLow)}–${kr(i.costHigh)}</td>
      <td>${esc(i.status === 'betinget' ? 'Gjelder kanskje' : i.status === 'forfaller' ? 'Forfaller' : 'Ukjent om utført')}</td>
      <td class="muted">${esc(i.basis)}</td>
    </tr>`).join('');
  const table = (items, caption) => items.length ? `
    <div class="table-wrap"><table class="maint-table">
      <caption>${esc(caption)}</caption>
      <thead><tr><th scope="col">Hva</th><th scope="col">Når</th><th scope="col">Pris</th><th scope="col">Status</th><th scope="col">Grunnlag</th></tr></thead>
      <tbody>${rows(items)}</tbody>
    </table></div>` : `<p class="muted">${esc(caption)}: ingenting planlagt.</p>`;
  const later = m.next24Months.filter((i) => !m.next12Months.includes(i) && !m.next12Months.some((n) => n.title === i.title));
  return section('vedlikehold', 'Vedlikeholdskostnader', `
    <dl class="figures">
      <div><dt>Neste 12 måneder</dt><dd>${kr(m.total12[0])}–${kr(m.total12[1])}</dd></div>
      <div><dt>Neste 24 måneder</dt><dd>${kr(m.total24[0])}–${kr(m.total24[1])}</dd></div>
    </dl>
    ${table(m.next12Months, 'Neste 12 måneder')}
    ${table(later, 'Mellom 12 og 24 måneder')}
    <p class="basis">${esc(m.disclaimer)}</p>`);
}

function history(h) {
  const row = (c) => `
    <tr data-status="${esc(c.status)}">
      <th scope="row">${esc(c.label)}</th>
      <td><span class="tag tone-${STATUS_TONE[c.status] ?? 'neutral'}">${esc(STATUS[c.status] ?? c.status)}</span></td>
      <td>${esc(c.value ?? '–')}</td>
      <td class="muted">${esc(c.note ?? '')} <small>Kilde: ${esc(c.source)}${c.checkedAt ? `, kontrollert ${new Date(c.checkedAt).toLocaleString('nb-NO')}` : ''}</small></td>
    </tr>`;
  return section('historikk', 'Kjøretøyhistorikk og offentlige opplysninger', `
    ${h.discrepancies.length ? `<div class="notice tone-bad"><strong>Avvik mellom annonsen og registeret</strong>
      <ul>${h.discrepancies.map((d) => `<li>${esc(d.field)}: annonsen sier «${esc(d.inAd)}», registeret sier «${esc(d.inRegistry)}».</li>`).join('')}</ul></div>` : ''}
    <div class="table-wrap"><table class="history-table">
      <thead><tr><th scope="col">Opplysning</th><th scope="col">Status</th><th scope="col">Verdi</th><th scope="col">Merknad</th></tr></thead>
      <tbody>${h.checks.map(row).join('')}</tbody>
    </table></div>
    <h3>Heftelser</h3>
    <p data-status="${esc(h.liens.status)}"><span class="tag tone-${STATUS_TONE[h.liens.status] ?? 'neutral'}">${esc(STATUS[h.liens.status] ?? h.liens.status)}</span> ${esc(h.liens.value ?? '')} ${esc(h.liens.note ?? '')}${h.liens.checkedAt ? ` <small>Kontrollert ${new Date(h.liens.checkedAt).toLocaleString('nb-NO')}.</small>` : ''}</p>
    <p class="basis">Heftelser gir ikke poengtrekk, men vises som egen advarsel.</p>`);
}

function adText(a) {
  if (!a.analyzed) return section('annonse', 'Analyse av annonsetekst', `<p class="muted">${esc(a.note)}</p>`);
  const groups = Object.entries(AD_KIND).map(([kind, title]) => {
    const items = a.findings.filter((f) => f.kind === kind);
    if (!items.length) return '';
    return `<h3 data-kind="${kind}">${esc(title)} <span class="count">${items.length}</span></h3>
      <ul class="ad-findings">${items.map((f) => `
        <li data-kind="${kind}">
          <strong>${esc(f.topic)}</strong>
          ${f.quote ? `<blockquote>«${esc(f.quote)}»</blockquote>` : ''}
          <p>${esc(f.explanation)}</p>
          ${f.question ? `<p class="question">Spør selger: ${esc(f.question)}</p>` : ''}
        </li>`).join('')}</ul>`;
  }).join('');
  return section('annonse', 'Analyse av annonsetekst', `${groups}<p class="basis">${esc(a.note)}</p>`);
}

function negotiation(n, p) {
  return section('forhandling', 'Forhandling og anbefalt kjøpspris', `
    <dl class="figures">
      <div><dt>Anbefalt startbud</dt><dd>${kr(n.startBid)}</dd></div>
      <div><dt>Anbefalt kjøpspris</dt><dd>${kr(n.targetPrice)}</dd></div>
      <div><dt>Anbefalt makspris</dt><dd>${kr(n.maxPrice)}</dd></div>
      <div><dt>Potensiell besparelse</dt><dd>${kr(n.potentialSaving)}</dd></div>
    </dl>
    <h3>Forhandlingsargumenter</h3>
    ${list(n.arguments)}
    <h3>Budkalkulator</h3>
    <div id="report-bid" class="bid"></div>
    <h3>Melding til selger</h3>
    <p class="hint">Rediger meldingen før du kopierer den. Ingenting sendes fra BilApp.</p>
    <label class="sr-only" for="seller-message">Melding til selger</label>
    <textarea id="seller-message" rows="12">${esc(n.sellerMessage)}</textarea>
    <div class="row">
      <button type="button" class="btn secondary" id="copy-message">Kopier meldingen</button>
      <button type="button" class="btn ghost" id="ai-message" data-ai hidden>Gjør meldingen mer naturlig (AI)</button>
      <span id="copy-status" role="status" class="status"></span>
    </div>`);
}

let mePromise;
const me = () => (mePromise ??= fetch('/api/me', { credentials: 'same-origin' }).then((x) => x.json()).catch(() => ({})));

async function postAi(path, body) {
  const res = await fetch(path, {
    method: 'POST', credentials: 'same-origin',
    headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body),
  });
  const data = await res.json().catch(() => ({}));
  if (!res.ok) throw new Error(data.error || `Feil (${res.status})`);
  return data.text;
}

// AI-knappene vises bare når AI er slått på og rapporten er lagret (AI leser rapporten fra serveren).
async function mountAi(root, r) {
  if (!r.id || !(await me()).aiEnabled) return;
  root.querySelectorAll('[data-ai]').forEach((el) => { el.hidden = false; });
  const explainBtn = root.querySelector('#ai-explain');
  const out = root.querySelector('#ai-explain-text');
  explainBtn.addEventListener('click', async () => {
    explainBtn.disabled = true;
    out.textContent = 'Skriver forklaring …';
    try {
      out.textContent = await postAi('/api/ai/explain', { reportId: r.id });
    } catch (e) {
      out.textContent = e.message;
    } finally {
      explainBtn.disabled = false;
    }
  });
  const msgBtn = root.querySelector('#ai-message');
  const field = root.querySelector('#seller-message');
  const status = root.querySelector('#copy-status');
  msgBtn.addEventListener('click', async () => {
    msgBtn.disabled = true;
    status.textContent = 'Skriver om meldingen …';
    try {
      field.value = await postAi('/api/ai/seller-message', { reportId: r.id, draft: field.value });
      status.textContent = 'Meldingen er skrevet om. Les gjennom før du sender.';
    } catch (e) {
      status.textContent = e.message;
    } finally {
      msgBtn.disabled = false;
    }
  });
}

/** Tegner rapporten i <paramref name="root"/>. Returnerer ingenting; knapper kobles til her. */
export function renderReport(root, r) {
  root.innerHTML = `
    <article class="report" data-version="${esc(r.version)}">
      ${summary(r)}
      <nav class="report-toc" aria-label="Innhold i rapporten">
        <a href="#r-poeng">Poengsum</a> <a href="#r-pris">Pris</a> <a href="#r-verditap">Verditap</a>
        <a href="#r-feil">Kjente feil</a> <a href="#r-vedlikehold">Vedlikehold</a> <a href="#r-historikk">Historikk</a>
        <a href="#r-annonse">Annonsetekst</a> <a href="#r-forhandling">Forhandling</a> <a href="#r-data">Datagrunnlag</a>
      </nav>
      <section class="report-section ai-explain" id="r-ai" aria-labelledby="r-ai-h" data-ai hidden>
        <h2 class="section-title" id="r-ai-h">Forklaring i vanlig språk</h2>
        <p class="hint">Skrevet av AI ut fra tallene over. AI regner ikke ut noe selv, og svar med tall som ikke står i rapporten, blir forkastet.</p>
        <button type="button" class="btn secondary" id="ai-explain">Forklar rapporten</button>
        <p id="ai-explain-text" class="ai-text" role="status" aria-live="polite"></p>
      </section>
      ${scoreBreakdown(r.score)}
      ${price(r.price)}
      ${depreciation(r.depreciation)}
      ${faults(r.reliability)}
      ${maintenance(r.maintenance)}
      ${history(r.history)}
      ${adText(r.adText)}
      ${negotiation(r.negotiation, r.price)}
      ${quality(r.quality)}
      <p class="report-footnote muted">Rapporten er laget ${new Date(r.createdAt).toLocaleString('nb-NO')} med modellversjon ${esc(r.version)}.
        Tall og anslag er beregnet av BilApp og er ikke fasit. Ta alltid en uavhengig tilstandstest før du kjøper.</p>
    </article>`;

  mountDepreciation(root, r.depreciation);
  mountBid(root.querySelector('#report-bid'), r.price.askingPrice, [r.price.low, r.price.high]);
  const copy = root.querySelector('#copy-message');
  copy.addEventListener('click', async () => {
    const text = root.querySelector('#seller-message').value;
    const status = root.querySelector('#copy-status');
    try {
      await navigator.clipboard.writeText(text);
      status.textContent = 'Kopiert.';
    } catch {
      root.querySelector('#seller-message').select();
      status.textContent = 'Merk teksten og kopier den selv.';
    }
  });
  mountAi(root, r);
  // Fyll måleren etter at den er tegnet, så animasjonen synes.
  requestAnimationFrame(() => requestAnimationFrame(() => {
    const bar = root.querySelector('.gauge .bar');
    if (bar) bar.style.strokeDashoffset = bar.dataset.offset;
  }));
}
