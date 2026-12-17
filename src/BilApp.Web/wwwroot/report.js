// Tegner rapporten fra /api/evaluate i fire faner: Oversikt, Verditap, Tilstand og Bud.
// Oversikten viser bare det viktigste. Detaljene ligger i trekkspill, så rapporten er kort å lese.
// Brukes rett etter vurderingen, for lagrede rapporter og for eksempelrapporten.

export const kr = (n) => `${Math.round(n).toLocaleString('nb-NO')} kr`;
const km = (n) => `${Math.round(n).toLocaleString('nb-NO')} km`;
const dec = (n) => Number(n).toLocaleString('nb-NO', { minimumFractionDigits: 0, maximumFractionDigits: 1 });
export const esc = (s) => String(s ?? '').replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
export const tone = (score) => (score >= 7 ? 'good' : score >= 5 ? 'warn' : 'bad');
const cap = (s) => (s ? s[0].toUpperCase() + s.slice(1) : '');

const STATUS = { ok: 'OK', advarsel: 'Advarsel', avvik: 'Avvik', ikke_kontrollert: 'Ikke kontrollert' };
const STATUS_TONE = { ok: 'good', advarsel: 'warn', avvik: 'bad', ikke_kontrollert: 'neutral' };
const AD_KIND = {
  rodt_flagg: 'Røde flagg',
  uklar: 'Uklare formuleringer',
  dokumenter: 'Bør dokumenteres',
  positiv: 'Positivt',
  mangler: 'Mangler i annonsen',
};
const SEVERITY = { høy: ['bad', 'Alvorlig'], middels: ['warn', 'Kjent problem'], lav: ['neutral', 'Verdt å sjekke'] };
const TABS = [['oversikt', 'Oversikt'], ['verditap', 'Verditap'], ['tilstand', 'Tilstand'], ['bud', 'Bud']];

export const CAR_ICON = `<svg viewBox="0 0 64 28" fill="none" stroke="currentColor" stroke-width="1.6" aria-hidden="true">
  <path d="M3 20v-4.5c0-1.4.9-2.6 2.2-3l8.3-2.6 7.6-6c1-.8 2.2-1.2 3.4-1.2h14.2c1.4 0 2.7.6 3.6 1.6l5.6 6.2 9 1.6c2 .4 3.4 2.1 3.4 4.1V20"/>
  <circle cx="15" cy="21" r="4.5"/><circle cx="49" cy="21" r="4.5"/><path d="M19.5 21h25M3 20h7M54 20h7M21 10.5h32"/></svg>`;

const list = (items) => (items.length ? `<ul>${items.map((i) => `<li>${esc(i)}</li>`).join('')}</ul>` : '');
const rows = (pairs, cls = '') => `<dl class="rows ${cls}">${pairs.filter(Boolean).map(([k, v, c]) =>
  `<div${c ? ` class="${c}"` : ''}><dt>${esc(k)}</dt><dd>${v}</dd></div>`).join('')}</dl>`;
const acc = (title, body, { open = false, count = '' } = {}) => `
  <details class="acc"${open ? ' open' : ''}>
    <summary>${esc(title)}${count ? `<span class="count">${esc(count)}</span>` : ''}</summary>
    <div class="acc-body">${body}</div>
  </details>`;

// --- Det viktigste: kort overskrift og punktene kjøperen bør sjekke først ---------------------

/** Kort dom over prisen, eller en advarsel hvis noe overstyrer poengsummen. */
export function headline(r) {
  if (r.score.overrides.length) return r.score.total <= 2.9 ? 'Vær forsiktig' : 'Sjekk dette først';
  const d = r.price.diffPercent;
  if (d > 8) return 'Prisen er høy';
  if (d > 3) return 'Prisen er litt høy';
  if (d < -15) return 'Prisen er uvanlig lav';
  if (d < -3) return 'Prisen er god';
  return 'Prisen er rimelig';
}

function priceSentence(p) {
  if (p.diffKr > 0) return `Selger ber om ${kr(p.diffKr)} mer enn vi anslår at bilen er verdt.`;
  if (p.diffKr < 0) return `Annonseprisen er ${kr(-p.diffKr)} under det vi anslår at bilen er verdt.`;
  return 'Annonseprisen er omtrent det vi anslår at bilen er verdt.';
}

/** Siste setning i en tekst, brukt som kort råd («Krev tilstandstest før kjøp.»). */
const lastSentence = (t) => (t ?? '').split(/(?<=[.!?])\s+/).filter(Boolean).pop() ?? '';

/**
 * Punktene kjøperen bør sjekke, viktigst først. Bare ting som allerede står i rapporten.
 * title: kort navn, text: forklaring, action: kort råd som kan stå i oversikten.
 */
export function findings(r) {
  const out = [];
  const add = (title, text, action = text) => {
    if (text && !out.some((f) => f.title === title)) out.push({ title, text, action });
  };
  r.score.overrides.forEach((o) => add('Viktig', o.reason, ''));
  r.history.discrepancies.forEach((d) => add(`Avvik: ${d.field}`,
    `Annonsen sier «${d.inAd}», registeret sier «${d.inRegistry}».`, 'Be selger forklare avviket før du byr.'));
  r.history.checks.filter((c) => c.status === 'avvik').forEach((c) => add(c.label, c.note ?? c.value));
  const ad = r.adText.analyzed ? r.adText.findings : [];
  ad.filter((f) => f.kind === 'rodt_flagg').forEach((f) =>
    add(cap(f.topic.split(':')[0].replace(/[«»]/g, '')), f.explanation, lastSentence(f.explanation)));
  const service = r.quality.fields.find((f) => f.key === 'serviceHistory');
  if (service?.status === 'mangler' && !ad.some((f) => f.topic === 'Servicehistorikk')) {
    add('Servicehistorikk', 'Servicehistorikken er ikke oppgitt. Be om kvittering fra siste service.',
      'Be om dokumentasjon på siste service før du byr.');
  }
  r.reliability.faults.filter((f) => f.severity === 'høy').forEach((f) => add(f.title, f.whatToCheck[0] ?? f.sellerQuestions[0]));
  ad.filter((f) => f.kind === 'dokumenter').forEach((f) => add(f.topic, f.question ?? f.explanation));
  r.maintenance.next12Months.filter((i) => i.status === 'forfaller' && i.costHigh >= 2000).forEach((i) =>
    add(i.title, `${i.when}. Anslått ${kr(i.costLow)}–${kr(i.costHigh)}. Spør om det er gjort, eller ta det med i budet.`,
      `Spør om ${i.title.toLowerCase()} er gjort.`));
  r.reliability.faults.filter((f) => f.severity === 'middels').forEach((f) => add(f.title, f.whatToCheck[0] ?? f.sellerQuestions[0]));
  r.history.checks.filter((c) => c.status === 'advarsel').forEach((c) => add(c.label, c.note ?? c.value));
  if (r.history.liens.status !== 'ok') {
    add('Heftelser', r.history.liens.note ?? r.history.liens.value, 'Sjekk heftelser i Løsøreregisteret før du betaler.');
  }
  ad.filter((f) => f.kind === 'uklar' || f.kind === 'mangler').forEach((f) => add(f.topic, f.question ?? f.explanation));
  return out;
}

const findingList = (items) => `<ul class="finding-list">${items.map((f) =>
  `<li><strong>${esc(f.title)}</strong><p>${esc(f.text)}</p></li>`).join('')}</ul>`;

// --- Faner ------------------------------------------------------------------------------------

function overview(r, top) {
  const p = r.price;
  const s = r.score;
  const first = top.find((f) => f.action);
  const shown = top.slice(0, 3);
  return `
    ${s.overrides.length ? `<div class="notice tone-bad" role="alert"><strong>Viktig:</strong>${list(s.overrides.map((o) => o.reason))}</div>` : ''}
    <div class="overview">
      <div>
        <p class="score-line">Vår vurdering <strong>${dec(s.total)}/10</strong></p>
        <h2 class="headline">${esc(headline(r))}</h2>
        <p class="lead">${esc(priceSentence(p))}${first ? ` ${esc(first.action)}` : ''}</p>
        <button type="button" class="btn primary cta" data-goto="bud">Beregn et bud <span class="arrow" aria-hidden="true">→</span></button>
      </div>
      <div class="price-panel">
        ${rows([
          ['Annonsepris', kr(p.askingPrice)],
          ['Anslått verdi', kr(p.marketValue)],
          ['Prisintervall', `${kr(p.low)}–${kr(p.high)}`],
          ['Sikkerhet i anslaget', esc(cap(p.confidence))],
        ])}
        <button type="button" class="link accent-link method-link" aria-expanded="false" aria-controls="r-method">Slik er prisen beregnet</button>
        <div class="method" id="r-method" hidden>
          <p>${esc(p.conclusion)}</p>
          <p>${esc(p.basis)}</p>
          ${list(p.notes)}
        </div>
      </div>
    </div>
    <div class="overview-more">
      ${acc('Hva bør du sjekke før kjøp?', shown.length
        ? findingList(shown) + (top.length > 3 ? `<p><button type="button" class="link" data-goto="tilstand">Se alle ${top.length} punktene under Tilstand</button></p>` : '')
        : '<p>Vi fant ingen spesielle forhold å sjekke. Ta likevel en tilstandstest før du kjøper.</p>')}
      ${acc('Slik er poengsummen regnet ut', scoreBreakdown(r))}
      <div data-ai hidden>
        ${acc('Forklaring i vanlig språk (AI)', `
          <p class="hint">Skrevet av AI ut fra tallene i rapporten. AI regner ikke ut noe selv, og svar med tall som ikke står i rapporten, blir forkastet.</p>
          <button type="button" class="btn secondary small" id="ai-explain">Forklar rapporten</button>
          <p id="ai-explain-text" class="ai-text" role="status" aria-live="polite"></p>`)}
      </div>
    </div>`;
}

function scoreBreakdown(r) {
  const s = r.score;
  const q = r.quality;
  const body = s.categories.map((c) => `
    <tr data-key="${esc(c.key)}">
      <th scope="row">${esc(c.label)}</th>
      <td>${c.weight} %</td>
      <td>${c.score == null ? '<span class="muted">Ikke vurdert</span>' : `<span class="tone-${tone(c.score)}">${dec(c.score)}</span>`}</td>
      <td>${esc(c.explanation)}</td>
    </tr>`).join('');
  return `
    <p>${esc(s.verdict)}. ${esc(s.reliabilityReason)}</p>
    <div class="table-wrap"><table class="score-table">
      <thead><tr><th scope="col">Del</th><th scope="col">Vekt</th><th scope="col">Poeng</th><th scope="col">Begrunnelse</th></tr></thead>
      <tbody>${body}</tbody>
    </table></div>
    <p class="basis">${esc(s.explanation)}</p>
    <p class="basis">Datagrunnlaget er ${q.percent} % komplett.${q.improvements.length ? ` ${esc(q.improvements.join(' '))}` : ''}</p>`;
}

function depreciationChart(d, years) {
  const w = 640, h = 260, padL = 8, padR = 120, padT = 20, padB = 36;
  const pts = [{ years: 0, value: d.startValue, low: d.startValue, high: d.startValue }, ...d.points.slice(0, years)];
  const maxV = Math.max(...pts.map((p) => p.high)) * 1.04;
  const minV = Math.min(...pts.map((p) => p.low)) * 0.94;
  const x = (t) => padL + (t / years) * (w - padL - padR);
  const y = (v) => padT + (1 - (v - minV) / (maxV - minV)) * (h - padT - padB);
  const f = (n) => n.toFixed(1);
  const line = pts.map((p, i) => `${i ? 'L' : 'M'}${f(x(p.years))},${f(y(p.value))}`).join(' ');
  const band = [...pts.map((p) => `${f(x(p.years))},${f(y(p.high))}`), ...pts.slice().reverse().map((p) => `${f(x(p.years))},${f(y(p.low))}`)].join(' ');
  const end = pts[pts.length - 1];
  const ticks = pts.map((p) => `<text x="${f(x(p.years))}" y="${h - 8}" text-anchor="${p.years === 0 ? 'start' : 'middle'}">${p.years === 0 ? 'I dag' : `${p.years} år`}</text>`).join('');
  return `
    <svg class="dep-chart" viewBox="0 0 ${w} ${h}" role="img" aria-label="Forventet verdi faller fra ${kr(d.startValue)} i dag til ${kr(end.value)} om ${end.years} år">
      <line class="dep-grid" x1="${padL}" x2="${w - padR + 20}" y1="${h - padB}" y2="${h - padB}"/>
      <polygon class="dep-band" points="${band}"/>
      <path class="dep-line" d="${line}"/>
      <circle class="dep-point" cx="${f(x(end.years))}" cy="${f(y(end.value))}" r="5"/>
      <text class="dep-end" x="${f(x(end.years) + 14)}" y="${f(y(end.value) + 6)}">${kr(end.value)}</text>
      <g class="dep-axis">${ticks}</g>
    </svg>`;
}

function depreciation(d) {
  const years = Math.min(3, d.points.length);
  const p = d.points[years - 1];
  return `
    <div class="panel-narrow">
      <h2>Verdi om tre år</h2>
      ${rows([['Anslått verdi i dag', kr(d.startValue)]])}
      ${depreciationChart(d, years)}
      ${rows([
        ['Forventet verditap', kr(p.lossKr)],
        ['Tap ved kjøp til annonsepris', kr(p.lossFromAsking)],
      ], 'no-top')}
      <div class="overview-more">
        ${acc('Se alle fem årene', `
          <div class="table-wrap"><table class="dep-table">
            <caption class="sr-only">Forventet verdi per år</caption>
            <thead><tr><th scope="col">År</th><th scope="col">Forventet verdi</th><th scope="col">Intervall</th><th scope="col">Verditap</th><th scope="col">Per måned</th></tr></thead>
            <tbody>${d.points.map((x) => `<tr><th scope="row">${x.years}</th><td>${kr(x.value)}</td><td>${kr(x.low)}–${kr(x.high)}</td><td>${kr(x.lossKr)} (${dec(x.lossPercent)} %)</td><td>${kr(x.monthlyLoss)}</td></tr>`).join('')}</tbody>
          </table></div>`)}
        ${acc('Slik er verditapet beregnet', `<p>${esc(d.explanation)}</p><p>${esc(d.uncertainty)}</p><p>Vi regner med ${km(d.assumedKmPerYear)} i året.</p>`)}
      </div>
    </div>`;
}

function faults(rel) {
  if (!rel.hasModelData) {
    return `<p>Vi har ikke kvalitetssikrede data om denne modellen ennå. Derfor viser vi ingen kjente feil, i stedet for å gjette.</p>
      <p class="basis">${esc(rel.disclaimer)}</p>`;
  }
  const items = rel.faults.map((f) => {
    const [t, label] = SEVERITY[f.severity] ?? SEVERITY.lav;
    return `
    <article class="fault" data-severity="${esc(f.severity)}">
      <p class="tag tone-${t}">${label}</p>
      <h3>${esc(f.title)}</h3>
      <p>${esc(f.description)}</p>
      ${f.occurrence || f.typicalKm || f.repairCost ? `<dl class="fault-facts">
        ${f.occurrence ? `<div><dt>Forekomst</dt><dd>${esc(f.occurrence)}</dd></div>` : ''}
        ${f.typicalKm ? `<div><dt>Typisk km</dt><dd>${esc(f.typicalKm)}</dd></div>` : ''}
        ${f.repairCost ? `<div><dt>Reparasjon</dt><dd>${kr(f.repairCost[0])}–${kr(f.repairCost[1])}</dd></div>` : ''}
      </dl>` : ''}
      ${f.whatToCheck.length ? `<h4>Sjekk</h4>${list(f.whatToCheck)}` : ''}
      ${f.sellerQuestions.length ? `<h4>Spør selger</h4>${list(f.sellerQuestions)}` : ''}
      <p class="source">${f.sources.length ? `Kilder: ${esc(f.sources.join(', '))}` : 'Kilde mangler.'} ${f.verified ? '' : '<span class="unverified">Ikke kvalitetssikret</span>'}</p>
    </article>`;
  }).join('');
  const strengths = rel.strengths.map((s) => `<li><strong>${esc(s.title)}:</strong> ${esc(s.description)}${s.verified ? '' : ' <span class="unverified">Ikke kvalitetssikret</span>'}</li>`).join('');
  return `
    ${rel.faults.length ? items : `<p>Ingen kjente svakheter i vår database for ${esc(rel.matchedModel)} i denne årsmodellen.</p>`}
    <h4>Kjente styrker</h4>
    ${strengths ? `<ul>${strengths}</ul>` : '<p class="muted">Ingen dokumenterte styrker registrert for modellen ennå.</p>'}
    <p class="basis">${esc(rel.disclaimer)}</p>`;
}

function maintenance(m) {
  const items = m.next24Months.length ? m.next24Months : m.next12Months;
  const body = items.map((i) => `
    <tr data-status="${esc(i.status)}">
      <th scope="row">${esc(i.title)}${i.status === 'betinget' ? ' <span class="muted">(gjelder kanskje)</span>' : ''}</th>
      <td>${esc(i.when)}</td><td>${kr(i.costLow)}–${kr(i.costHigh)}</td>
    </tr>`).join('');
  return `
    ${rows([
      ['Neste 12 måneder', `${kr(m.total12[0])}–${kr(m.total12[1])}`],
      ['Neste 24 måneder', `${kr(m.total24[0])}–${kr(m.total24[1])}`],
    ])}
    ${body ? `<div class="table-wrap"><table class="maint-table">
      <thead><tr><th scope="col">Hva</th><th scope="col">Når</th><th scope="col">Pris</th></tr></thead>
      <tbody>${body}</tbody></table></div>` : '<p class="muted">Ingenting planlagt de neste 24 månedene.</p>'}
    <p class="basis">${esc(m.disclaimer)}</p>`;
}

function registry(h) {
  const checked = (at) => (at ? `, kontrollert ${new Date(at).toLocaleString('nb-NO')}` : '');
  const row = (c) => `
    <tr data-status="${esc(c.status)}">
      <th scope="row">${esc(c.label)}</th>
      <td><span class="tag tone-${STATUS_TONE[c.status] ?? 'neutral'}">${esc(STATUS[c.status] ?? c.status)}</span></td>
      <td>${esc(c.value ?? '–')}${c.note ? `<br><small class="muted">${esc(c.note)}</small>` : ''}<br><small class="muted">Kilde: ${esc(c.source)}${checked(c.checkedAt)}</small></td>
    </tr>`;
  const allUnchecked = h.checks.every((c) => c.status === 'ikke_kontrollert');
  return `
    ${h.discrepancies.length ? `<div class="notice tone-bad"><strong>Avvik mellom annonsen og registeret</strong>
      <ul>${h.discrepancies.map((d) => `<li>${esc(d.field)}: annonsen sier «${esc(d.inAd)}», registeret sier «${esc(d.inRegistry)}».</li>`).join('')}</ul></div>` : ''}
    ${allUnchecked ? '<p>Bilen er ikke slått opp hos Statens vegvesen. Legg inn registreringsnummeret for å kontrollere EU-kontroll, import og tekniske data.</p>' : ''}
    <div class="table-wrap"><table class="history-table">
      <thead><tr><th scope="col">Opplysning</th><th scope="col">Status</th><th scope="col">Verdi</th></tr></thead>
      <tbody>${h.checks.map(row).join('')}</tbody>
    </table></div>
    <h4>Heftelser</h4>
    <p data-status="${esc(h.liens.status)}"><span class="tag tone-${STATUS_TONE[h.liens.status] ?? 'neutral'}">${esc(STATUS[h.liens.status] ?? h.liens.status)}</span>
      ${esc(h.liens.value ?? '')} ${esc(h.liens.note ?? '')}${h.liens.checkedAt ? ` <small>Kontrollert ${new Date(h.liens.checkedAt).toLocaleString('nb-NO')}.</small>` : ''}</p>`;
}

function adText(a) {
  if (!a.analyzed) return `<p class="muted">${esc(a.note)}</p>`;
  const groups = Object.entries(AD_KIND).map(([kind, title]) => {
    const items = a.findings.filter((f) => f.kind === kind);
    if (!items.length) return '';
    return `<h4 data-kind="${kind}">${esc(title)}</h4>
      <ul class="ad-findings">${items.map((f) => `
        <li data-kind="${kind}">
          <strong>${esc(f.topic)}</strong>
          ${f.quote ? `<blockquote>«${esc(f.quote)}»</blockquote>` : ''}
          <p>${esc(f.explanation)}</p>
          ${f.question ? `<p class="question">Spør selger: ${esc(f.question)}</p>` : ''}
        </li>`).join('')}</ul>`;
  }).join('');
  return `${groups}<p class="basis">${esc(a.note)}</p>`;
}

function condition(r, top) {
  const [first, ...rest] = top;
  const flagged = r.history.checks.filter((c) => c.status === 'avvik' || c.status === 'advarsel').length + r.history.discrepancies.length;
  return `
    <div class="panel-narrow">
      <h2>Hva bør du sjekke?</h2>
      ${first ? `<div class="check-first"><h3>${esc(first.title)}</h3><p>${esc(first.text)}</p></div>` : '<p>Vi fant ingen spesielle forhold. Ta likevel en tilstandstest før du kjøper.</p>'}
      ${rest.length ? acc('Flere ting å sjekke', findingList(rest), { count: `${rest.length}` }) : ''}
      ${acc('Kjente feil og styrker', faults(r.reliability), { count: r.reliability.hasModelData ? `${r.reliability.faults.length}` : '' })}
      ${acc('Planlagt vedlikehold', maintenance(r.maintenance))}
      ${acc('EU-kontroll og heftelser', registry(r.history), { count: flagged ? `${flagged} avvik` : '' })}
      ${acc('Annonsetekst', adText(r.adText), { count: r.adText.analyzed ? `${r.adText.findings.length}` : '' })}
    </div>`;
}

function bid(r) {
  const n = r.negotiation;
  return `
    <div class="panel-narrow">
      <div class="bid-step" id="bid-step">
        <h2>Hva vil du by?</h2>
        <label class="sr-only" for="bid-range">Ditt bud</label>
        <output class="bid-amount" id="bid-out" for="bid-range"></output>
        <input type="range" class="bid-slider" id="bid-range">
        <p class="bid-diff" id="bid-diff" aria-live="polite"></p>
        ${rows([
          ['Anslått verdi', kr(r.price.marketValue)],
          ['Vårt forslag til startbud', `<button type="button" class="link" id="bid-reset">${kr(n.startBid)}</button>`],
          ['Høyeste pris vi anbefaler', kr(n.maxPrice)],
        ])}
        <button type="button" class="link accent-link" id="to-message">Lag forslag til melding <span aria-hidden="true">→</span></button>
        <div class="overview-more">
          ${acc('Argumenter du kan bruke', list(n.arguments))}
        </div>
      </div>
      <div class="message-step" id="message-step" hidden>
        <h2 tabindex="-1">Melding til selger</h2>
        <label class="sr-only" for="seller-message">Melding til selger</label>
        <textarea id="seller-message" rows="12"></textarea>
        <div class="copy-row">
          <button type="button" class="btn primary" id="copy-message">Kopier melding</button>
          <button type="button" class="btn secondary" id="ai-message" data-ai hidden>Gjør meldingen mer naturlig (AI)</button>
          <span id="copy-status" role="status" class="status"></span>
        </div>
        <p class="hint">Du sender meldingen selv. Ingenting sendes fra BilApp.</p>
        <p><button type="button" class="link" id="back-to-bid">← Tilbake til budet</button></p>
      </div>
    </div>`;
}

// --- Oppkobling -------------------------------------------------------------------------------

/** Bytter beløpet i meldingen fra serveren (laget med startbudet) med budet brukeren har valgt. */
export function messageFor(n, value) {
  const digits = String(n.startBid).replace(/\B(?=(\d{3})+(?!\d))/g, '[\\s\\u00a0\\u202f.]?');
  return n.sellerMessage.replace(new RegExp(`${digits} kr`), kr(value));
}

function mountBid(root, r) {
  const n = r.negotiation;
  const asking = r.price.askingPrice;
  const step = asking >= 50000 ? 1000 : 100;
  const min = Math.floor((Math.min(n.startBid, r.price.low) * 0.85) / step) * step;
  const slider = root.querySelector('#bid-range');
  Object.assign(slider, { min, max: asking, step });
  const update = (v) => {
    slider.value = v;
    const value = slider.valueAsNumber;
    const diff = asking - value;
    root.querySelector('#bid-out').textContent = kr(value);
    const text = diff > 0 ? `${kr(diff)} under annonseprisen.` : 'Samme som annonseprisen.';
    root.querySelector('#bid-diff').textContent = text;
    slider.setAttribute('aria-valuetext', `${kr(value)}, ${text}`);
    slider.style.setProperty('--fill', `${((value - min) / (asking - min)) * 100}%`);
  };
  update(n.startBid);
  slider.addEventListener('input', () => update(slider.valueAsNumber));
  root.querySelector('#bid-reset').addEventListener('click', () => update(n.startBid));

  const field = root.querySelector('#seller-message');
  const bidStep = root.querySelector('#bid-step');
  const msgStep = root.querySelector('#message-step');
  root.querySelector('#to-message').addEventListener('click', () => {
    field.value = messageFor(n, slider.valueAsNumber);
    bidStep.hidden = true;
    msgStep.hidden = false;
    msgStep.querySelector('h2').focus();
  });
  root.querySelector('#back-to-bid').addEventListener('click', () => {
    msgStep.hidden = true;
    bidStep.hidden = false;
  });
  root.querySelector('#copy-message').addEventListener('click', async () => {
    const status = root.querySelector('#copy-status');
    try {
      await navigator.clipboard.writeText(field.value);
      status.textContent = 'Kopiert.';
    } catch {
      field.select();
      status.textContent = 'Merk teksten og kopier den selv.';
    }
  });
}

function mountShort(root, r) {
  const shortView = root.querySelector('#short-view');
  const full = root.querySelector('#full-view');
  root.showFull = (show) => {
    shortView.hidden = show;
    full.hidden = !show;
    if (!show) window.history.replaceState(window.history.state, '', `${location.pathname}${location.search}`);
  };
  root.querySelector('#show-full').addEventListener('click', () => {
    root.showFull(true);
    root.querySelector('.tablist').scrollIntoView({ block: 'start' });
    root.querySelector('[role="tab"][aria-selected="true"]').focus();
  });
  root.querySelector('#show-short').addEventListener('click', () => {
    root.showFull(false);
    root.querySelector('#show-full').focus();
  });
  root.querySelector('#short-copy').addEventListener('click', async () => {
    const status = root.querySelector('#short-status');
    try {
      await navigator.clipboard.writeText(r.negotiation.sellerMessage);
      status.textContent = 'Kopiert. Du sender meldingen selv.';
    } catch {
      status.textContent = 'Kunne ikke kopiere. Åpne hele vurderingen og velg Bud.';
    }
  });
}

function mountTabs(root) {
  const tabs = [...root.querySelectorAll('[role="tab"]')];
  const select = (id, focus = false) => {
    for (const t of tabs) {
      const on = t.dataset.tab === id;
      t.setAttribute('aria-selected', String(on));
      t.tabIndex = on ? 0 : -1;
      root.querySelector(`#panel-${t.dataset.tab}`).hidden = !on;
      if (on && focus) t.focus();
    }
    window.history.replaceState(window.history.state, '', `${location.pathname}${location.search}#${id}`);
  };
  tabs.forEach((t, i) => {
    t.addEventListener('click', () => select(t.dataset.tab));
    t.addEventListener('keydown', (e) => {
      const d = { ArrowRight: 1, ArrowLeft: -1 }[e.key];
      if (d) select(tabs[(i + d + tabs.length) % tabs.length].dataset.tab, true);
    });
  });
  root.querySelectorAll('[data-goto]').forEach((b) => b.addEventListener('click', () => {
    select(b.dataset.goto);
    root.querySelector('.tablist').scrollIntoView({ behavior: 'smooth', block: 'start' });
  }));
  const start = location.hash.slice(1);
  if (TABS.some(([id]) => id === start)) {
    root.showFull(true);
    select(start);
  }
}

// Ved utskrift (PDF) vises alle faner, og alle trekkspill åpnes.
let printHooked = false;
function hookPrint() {
  if (printHooked) return;
  printHooked = true;
  let closed = [];
  window.addEventListener('beforeprint', () => {
    closed = [...document.querySelectorAll('.report details:not([open])')];
    closed.forEach((d) => { d.open = true; });
  });
  window.addEventListener('afterprint', () => closed.forEach((d) => { d.open = false; }));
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

const OPINION = {
  rimelig: 'Prisanslaget vårt virker rimelig.',
  for_hoyt: 'AI mener prisanslaget vårt trolig er for høyt.',
  for_lavt: 'AI mener prisanslaget vårt trolig er for lavt.',
  usikker: 'AI er usikker på om prisanslaget stemmer.',
};

function aiAssessmentHtml(a) {
  return `
    <p>${esc(a.summary)}</p>
    <p><strong>${esc(OPINION[a.priceOpinion] ?? OPINION.usikker)}</strong> ${esc(a.priceReason)}</p>
    ${a.concerns.length ? `<ul class="finding-list">${a.concerns.map((c) => `<li><strong>${esc(c.title)}</strong><p>${esc(c.reason)}</p></li>`).join('')}</ul>` : ''}
    ${a.questions.length ? `<details class="acc"><summary>Spørsmål til selger</summary><div class="acc-body">${list(a.questions)}</div></details>` : ''}`;
}

// AI sin vurdering hentes automatisk én gang per rapport og huskes i nettleserøkten.
async function mountAiAssessment(root, r) {
  const box = root.querySelector('#ai-box');
  const body = root.querySelector('#ai-box-body');
  const key = `ai-vurdering-${r.id}`;
  box.hidden = false;
  try {
    const cached = sessionStorage.getItem(key);
    const res = cached ? JSON.parse(cached) : await fetch('/api/ai/assessment', {
      method: 'POST', credentials: 'same-origin',
      headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ reportId: r.id }),
    }).then(async (x) => {
      const data = await x.json().catch(() => ({}));
      if (!x.ok) throw new Error(data.error || 'AI er utilgjengelig akkurat nå.');
      return data;
    });
    if (!cached) sessionStorage.setItem(key, JSON.stringify(res));
    body.innerHTML = aiAssessmentHtml(res);
  } catch (e) {
    body.innerHTML = `<p class="muted">${esc(e.message)} Resten av rapporten virker som vanlig.</p>`;
  }
}

// AI-knappene vises bare når AI er slått på og rapporten er lagret (AI leser rapporten fra serveren).
async function mountAi(root, r) {
  if (!r.id || !(await me()).aiEnabled) return;
  root.querySelectorAll('[data-ai]').forEach((el) => { el.hidden = false; });
  mountAiAssessment(root, r);
  const run = async (btn, status, work) => {
    btn.disabled = true;
    try { await work(); } catch (e) { status.textContent = e.message; } finally { btn.disabled = false; }
  };
  const explainBtn = root.querySelector('#ai-explain');
  const out = root.querySelector('#ai-explain-text');
  explainBtn.addEventListener('click', () => run(explainBtn, out, async () => {
    out.textContent = 'Skriver forklaring …';
    out.textContent = await postAi('/api/ai/explain', { reportId: r.id });
  }));
  const msgBtn = root.querySelector('#ai-message');
  const field = root.querySelector('#seller-message');
  const status = root.querySelector('#copy-status');
  msgBtn.addEventListener('click', () => run(msgBtn, status, async () => {
    status.textContent = 'Skriver om meldingen …';
    field.value = await postAi('/api/ai/seller-message', { reportId: r.id, draft: field.value });
    status.textContent = 'Meldingen er skrevet om. Les gjennom før du sender.';
  }));
}

// --- Kort vurdering: det første kjøperen ser. Resten ligger under «Se hele vurderingen». ---

function shortView(r, top) {
  const p = r.price;
  const n = r.negotiation;
  const loss = r.depreciation.points[Math.min(3, r.depreciation.points.length) - 1];
  const priceText = p.diffKr > 0 ? `${kr(p.diffKr)} over anslått verdi`
    : p.diffKr < 0 ? `${kr(-p.diffKr)} under anslått verdi` : 'Som anslått verdi';
  const first = top.find((f) => f.title !== 'Viktig') ?? top[0];
  return `
    ${r.score.overrides.length ? `<div class="notice tone-bad" role="alert"><strong>Viktig:</strong>${list(r.score.overrides.map((o) => o.reason))}</div>` : ''}
    <div class="short">
      <p class="score-line">Vår vurdering <strong>${dec(r.score.total)}/10</strong></p>
      <h2 class="headline">${esc(headline(r))}</h2>
      ${rows([
        ['Pris', esc(priceText)],
        [`Verditap på ${loss.years} år`, `ca. ${kr(loss.lossKr)}`],
        first ? ['Sjekk først', `<span class="check-text">${esc(first.title)}<small>${esc(first.action || first.text)}</small></span>`] : null,
      ], 'short-rows')}
      <section class="ai-box" id="ai-box" aria-labelledby="ai-box-h" aria-live="polite" hidden>
        <h3 id="ai-box-h">AI sin vurdering</h3>
        <div id="ai-box-body"><p class="muted">AI ser på bilen …</p></div>
        <p class="hint">Skrevet av AI som en andre mening. Den kan ta feil, og den endrer ikke tallene over.</p>
      </section>
      <div class="short-bid">
        <p class="label">Vårt budforslag</p>
        <p class="bid-amount">${kr(n.startBid)}</p>
        <div class="copy-row">
          <button type="button" class="btn primary" id="short-copy">Kopier melding til selger</button>
          <span class="status" role="status" id="short-status"></span>
        </div>
      </div>
      <button type="button" class="link accent-link more-link" id="show-full">Se hele vurderingen <span aria-hidden="true">→</span></button>
    </div>`;
}

/**
 * Tegner rapporten i root.
 * options.back: { href, label } gir en tilbakelenke øverst.
 * options.actions: ekstra HTML under rapporten (f.eks. slett-knapp).
 */
export function renderReport(root, r, options = {}) {
  const c = r.car;
  const top = findings(r);
  const gear = c.gearbox ? cap(c.gearbox) : '';
  root.innerHTML = `
    <article class="report" data-version="${esc(r.version)}">
      ${options.back ? `<a class="back" href="${esc(options.back.href)}"><span aria-hidden="true">←</span> ${esc(options.back.label)}</a>` : ''}
      <header class="report-head">
        <div class="thumb">${CAR_ICON}</div>
        <div>
          <h1>${esc(c.make)} ${esc(c.model)}</h1>
          <p class="meta"><span>${c.year}</span>${c.km != null ? `<span>${km(c.km)}</span>` : ''}${gear ? `<span>${esc(gear)}</span>` : ''}</p>
        </div>
        <button type="button" class="pdf" data-print>Last ned PDF <span aria-hidden="true">↓</span></button>
      </header>
      <section class="short-view" id="short-view" aria-label="Kort vurdering">${shortView(r, top)}</section>
      <div class="full-view" id="full-view" hidden>
      <p><button type="button" class="link back-short" id="show-short">← Tilbake til kort vurdering</button></p>
      <div class="tablist" role="tablist" aria-label="Deler av rapporten">
        ${TABS.map(([id, label], i) => `<button type="button" role="tab" id="tab-${id}" data-tab="${id}" aria-controls="panel-${id}" aria-selected="${i === 0}" tabindex="${i === 0 ? 0 : -1}">${label}</button>`).join('')}
      </div>
      <section class="tabpanel" role="tabpanel" id="panel-oversikt" aria-labelledby="tab-oversikt" tabindex="0">${overview(r, top)}</section>
      <section class="tabpanel" role="tabpanel" id="panel-verditap" aria-labelledby="tab-verditap" tabindex="0" hidden>${depreciation(r.depreciation)}</section>
      <section class="tabpanel" role="tabpanel" id="panel-tilstand" aria-labelledby="tab-tilstand" tabindex="0" hidden>${condition(r, top)}</section>
      <section class="tabpanel" role="tabpanel" id="panel-bud" aria-labelledby="tab-bud" tabindex="0" hidden>${bid(r)}</section>
      </div>
      <footer class="report-footnote">
        <p>Laget ${new Date(r.createdAt).toLocaleString('nb-NO')}, modellversjon ${esc(r.version)}.
          Tallene er anslag beregnet av BilApp, ikke fasit. Ta alltid en uavhengig tilstandstest før du kjøper.</p>
        ${options.actions ?? ''}
      </footer>
    </article>`;

  mountShort(root, r);
  mountTabs(root);
  mountBid(root, r);
  const methodBtn = root.querySelector('.method-link');
  methodBtn.addEventListener('click', () => {
    const m = root.querySelector('#r-method');
    m.hidden = !m.hidden;
    methodBtn.setAttribute('aria-expanded', String(!m.hidden));
  });
  root.querySelector('[data-print]').addEventListener('click', () => window.print());
  hookPrint();
  mountAi(root, r);
}
