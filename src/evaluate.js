import { findModel, brandNewPrice, brandResidual, DEFAULT_NEW_PRICE } from './models.js';
import { findRedFlags } from './redflags.js';

export const NORMAL_KM_PER_YEAR = 13000;

const FUELS = {
  bensin: 'bensin', petrol: 'bensin', gasoline: 'bensin',
  diesel: 'diesel',
  el: 'elektrisk', elektrisk: 'elektrisk', elbil: 'elektrisk', electric: 'elektrisk', 'el-bil': 'elektrisk',
  hybrid: 'hybrid', 'plug-in hybrid': 'hybrid', ladbar: 'hybrid', 'ladbar hybrid': 'hybrid', phev: 'hybrid',
  'el + bensin': 'hybrid', 'el + diesel': 'hybrid', 'bensin + el': 'hybrid', 'diesel + el': 'hybrid',
};

export function normalizeFuel(fuel) {
  const f = String(fuel || '').trim().toLowerCase();
  if (!f) return '';
  if (FUELS[f]) return FUELS[f];
  if (f.includes('hybrid') || f.includes('+')) return 'hybrid';
  if (f.startsWith('el')) return 'elektrisk';
  if (f.includes('diesel')) return 'diesel';
  if (f.includes('bensin')) return 'bensin';
  return f;
}

export function normalizeGearbox(g) {
  const s = String(g || '').trim().toLowerCase();
  if (!s) return '';
  if (s.startsWith('auto')) return 'automat';
  if (s.startsWith('man')) return 'manuell';
  return s;
}

function toNumber(v) {
  if (v === null || v === undefined || v === '') return null;
  const n = Number(String(v).replace(/[\s ,.]/g, '').replace(/kr|km/gi, ''));
  return Number.isFinite(n) ? n : null;
}

const clamp = (x, lo, hi) => Math.min(hi, Math.max(lo, x));
const roundTo = (x, step) => Math.round(x / step) * step;

function median(values) {
  const s = [...values].sort((a, b) => a - b);
  const mid = Math.floor(s.length / 2);
  return s.length % 2 ? s[mid] : (s[mid - 1] + s[mid]) / 2;
}

// Andel av nypris som er igjen etter `age` år (grov kurve: ~15 % første år,
// deretter ~9 % i året). Eldre elbiler faller litt raskere pga. batteri.
export function retention(age, isEv) {
  if (age <= 0) return 0.9;
  let r = 0.85 * Math.pow(0.91, age - 1);
  if (isEv && age > 5) r *= Math.pow(0.95, age - 5);
  return Math.max(r, 0.06);
}

const EQUIPMENT_BONUS = [
  /hengerfeste/i, /4x4|firehjul|awd|4motion|quattro|xdrive/i, /skinn/i, /panorama/i,
  /adaptiv cruise|acc\b/i, /varmepumpe/i, /ryggekamera|360/i, /navi/i, /vinterhjul|vinterdekk/i,
];

export function parseComparables(input) {
  if (Array.isArray(input)) return input.map(toNumber).filter((n) => n && n > 1000);
  return String(input || '')
    .split(/[\n;,]+/)
    .map(toNumber)
    .filter((n) => n && n > 1000);
}

/**
 * Vurderer en bruktbil.
 * @param {object} car  make, model, year, km, price, fuel, gearbox, equipment,
 *                      description (annonsetekst), comparables (priser på lignende biler),
 *                      vehicle (data fra Statens vegvesen, valgfritt)
 * @param {Date} [now]
 */
export function evaluate(car, now = new Date()) {
  const thisYear = now.getFullYear();
  const year = toNumber(car.year);
  const km = toNumber(car.km);
  const price = toNumber(car.price);
  const gearbox = normalizeGearbox(car.gearbox);
  const modelInfo = findModel(car.make, car.model);
  let fuel = normalizeFuel(car.fuel);
  if (!fuel && modelInfo?.ev) fuel = 'elektrisk';
  const isEv = fuel === 'elektrisk' || Boolean(modelInfo?.ev);

  const missing = [];
  if (!car.make) missing.push('merke');
  if (!car.model) missing.push('modell');
  if (!year) missing.push('årsmodell');
  if (km === null) missing.push('kilometerstand');
  if (!price) missing.push('pris');
  if (!year || !price) {
    return { ok: false, missing, message: `Mangler ${missing.join(', ')}. Fyll inn feltene og prøv igjen.` };
  }

  const age = Math.max(0, thisYear - year + (now.getMonth() >= 6 ? 0.5 : 0));
  const findings = [];
  const tips = [];
  let score = 7;

  // --- Verditap og rettferdig pris ---------------------------------------
  let newPrice = modelInfo?.newPrice ?? brandNewPrice(car.make) ?? DEFAULT_NEW_PRICE;
  let confidence = modelInfo ? 'middels' : brandNewPrice(car.make) ? 'lav' : 'svært lav';
  let modelValue = newPrice * retention(age, isEv) * brandResidual(car.make);

  const expectedKm = Math.max(age, 0.5) * NORMAL_KM_PER_YEAR;
  const kmPerYear = km !== null ? Math.round(km / Math.max(age, 0.5)) : null;
  if (km !== null) {
    const diff = (km - expectedKm) / 10000;
    const kmFactor = clamp(diff > 0 ? 1 - diff * 0.025 : 1 - diff * 0.02, 0.8, 1.15);
    modelValue *= kmFactor;
  }
  if (gearbox === 'automat' && !isEv) modelValue *= 1.03;
  if (fuel === 'diesel' && year >= 2015) modelValue *= 0.95;
  const equipText = `${car.equipment || ''} ${car.description || ''}`;
  const equipHits = EQUIPMENT_BONUS.filter((re) => re.test(equipText)).length;
  modelValue *= 1 + Math.min(equipHits, 5) * 0.01;

  const comparables = parseComparables(car.comparables);
  let fairPrice = modelValue;
  let priceBasis = `modellberegning (nypris ca. ${fmt(newPrice)} kr, ${age.toFixed(1)} år gammel)`;
  if (comparables.length >= 3) {
    const med = median(comparables);
    fairPrice = 0.7 * med + 0.3 * modelValue;
    priceBasis = `median av ${comparables.length} lignende biler (${fmt(med)} kr), justert med modellberegning`;
    confidence = 'god';
  } else if (comparables.length > 0) {
    const med = median(comparables);
    fairPrice = 0.5 * med + 0.5 * modelValue;
    priceBasis = `${comparables.length} lignende bil(er) (${fmt(med)} kr) og modellberegning`;
    if (confidence !== 'middels') confidence = 'lav';
  }
  fairPrice = roundTo(fairPrice, 1000);

  // --- Pris vs. rettferdig pris ------------------------------------------
  const priceDiff = (fairPrice - price) / fairPrice; // positiv = billig
  score += clamp(priceDiff * 12, -3, 2.5);
  if (priceDiff > 0.1) {
    findings.push({ type: 'good', area: 'Pris', text: `Prisen er ca. ${pct(priceDiff)} under det vi anslår som riktig pris.` });
  } else if (priceDiff < -0.1) {
    findings.push({ type: 'bad', area: 'Pris', text: `Prisen er ca. ${pct(-priceDiff)} over det vi anslår som riktig pris.` });
    tips.push(`Prisen ligger over vårt anslag på ${fmt(fairPrice)} kr. Vis selger lignende biler som er billigere, og bruk dem som argument.`);
  } else {
    findings.push({ type: 'neutral', area: 'Pris', text: 'Prisen ligger nær det vi anslår som riktig pris.' });
  }
  if (priceDiff > 0.25) {
    findings.push({ type: 'warn', area: 'Pris', text: 'Prisen er uvanlig lav. Det kan være et kupp, men sjekk ekstra nøye for skjulte feil eller svindel.' });
  }

  // --- Kilometer ---------------------------------------------------------
  if (kmPerYear !== null) {
    if (kmPerYear > 25000) {
      score -= 1.5;
      findings.push({ type: 'bad', area: 'Kilometer', text: `${fmt(kmPerYear)} km i året er svært mye (normalt ca. ${fmt(NORMAL_KM_PER_YEAR)}).` });
      tips.push('Høy kilometerstand gir mer slitasje. Bruk det til å presse prisen, og sjekk dekk, bremser og understell.');
    } else if (kmPerYear > 19000) {
      score -= 0.75;
      findings.push({ type: 'warn', area: 'Kilometer', text: `${fmt(kmPerYear)} km i året er over snittet (normalt ca. ${fmt(NORMAL_KM_PER_YEAR)}).` });
      tips.push('Kilometerstanden er over snittet. Det er et greit argument for et lavere bud.');
    } else if (kmPerYear < 5000 && age > 3) {
      findings.push({ type: 'warn', area: 'Kilometer', text: `Svært lite kjørt (${fmt(kmPerYear)} km i året). Sjekk at km-stand stemmer med EU-kontroll og service.` });
    } else if (kmPerYear > 15500) {
      findings.push({ type: 'neutral', area: 'Kilometer', text: `${fmt(kmPerYear)} km i året er litt over snittet (ca. ${fmt(NORMAL_KM_PER_YEAR)}).` });
    } else {
      score += 0.25;
      findings.push({ type: 'good', area: 'Kilometer', text: `${fmt(kmPerYear)} km i året er normalt.` });
    }
  }
  const valueLossYear = Math.round(fairPrice * (1 - retention(age + 1, isEv) / retention(age, isEv)) / 1000) * 1000;
  findings.push({ type: 'neutral', area: 'Verditap', text: `Forventet verditap neste år: ca. ${fmt(valueLossYear)} kr.` });

  // --- Kjente svakheter --------------------------------------------------
  const weakPoints = [];
  if (modelInfo) {
    for (const issue of modelInfo.issues) {
      if (year < issue.years[0] || year > issue.years[1]) continue;
      if (issue.fuel && fuel && !issue.fuel.includes(fuel)) continue;
      if (issue.gearbox && gearbox && issue.gearbox !== gearbox) continue;
      weakPoints.push(issue);
    }
    const penalty = weakPoints.reduce((s, i) => s + (i.severity === 3 ? 1 : i.severity === 2 ? 0.5 : 0), 0);
    score -= Math.min(penalty, 2);
    for (const wp of weakPoints) {
      const topic = wp.text.includes(':') ? wp.text.split(':')[0] : wp.text.split('. ')[0].replace(/\.$/, '');
      if (wp.severity >= 2) tips.push(`Kjent svakhet (${topic}): spør om dokumentasjon på at det er sjekket eller utbedret. Mangler det, bør prisen ned med det det koster å fikse.`);
    }
  } else {
    findings.push({ type: 'neutral', area: 'Svakheter', text: 'Vi har ikke data om kjente svakheter for denne modellen ennå.' });
  }

  // --- Røde flagg i annonseteksten --------------------------------------
  const { flags, positives } = findRedFlags(car.description || '');
  for (const f of flags) {
    score -= f.weight;
    if (f.tip) tips.push(f.tip);
  }
  for (const p of positives) {
    score += p.weight;
    findings.push({ type: 'good', area: 'Annonsetekst', text: p.text });
  }
  if (car.description && flags.length === 0) {
    findings.push({ type: 'good', area: 'Annonsetekst', text: 'Fant ingen røde flagg i annonseteksten.' });
  }

  // --- Statens vegvesen --------------------------------------------------
  const vehicle = car.vehicle || null;
  if (vehicle) {
    if (vehicle.kontrollfrist) {
      const deadline = new Date(vehicle.kontrollfrist);
      const daysLeft = Math.round((deadline - now) / 86400000);
      if (daysLeft < 0) {
        score -= 1;
        findings.push({ type: 'bad', area: 'EU-kontroll', text: `Fristen for EU-kontroll gikk ut ${vehicle.kontrollfrist}.` });
        tips.push('EU-kontrollen har gått ut. Krev at selger tar den før salget, eller trekk fra forventede reparasjoner.');
      } else if (daysLeft < 90) {
        score -= 0.5;
        findings.push({ type: 'warn', area: 'EU-kontroll', text: `EU-kontroll må tas innen ${vehicle.kontrollfrist} (${daysLeft} dager).` });
        tips.push('EU-kontroll forfaller snart. Be selger ta den før salget, eller trekk fra kostnaden.');
      } else {
        findings.push({ type: 'good', area: 'EU-kontroll', text: `Neste EU-kontroll: ${vehicle.kontrollfrist}.` });
      }
    }
    if (vehicle.year && Math.abs(vehicle.year - year) > 1) {
      score -= 1;
      findings.push({ type: 'bad', area: 'Vegvesen', text: `Årsmodellen i annonsen (${year}) stemmer ikke med registeret (${vehicle.year}).` });
    }
    if (vehicle.make && car.make && !String(vehicle.make).toLowerCase().includes(String(car.make).toLowerCase().slice(0, 3))) {
      score -= 1;
      findings.push({ type: 'bad', area: 'Vegvesen', text: `Merket i registeret (${vehicle.make}) stemmer ikke med annonsen.` });
    }
    if (vehicle.importert) {
      findings.push({ type: 'warn', area: 'Vegvesen', text: 'Bilen er bruktimportert. Sjekk historikk fra utlandet.' });
    }
  }

  // --- Generelle tips ----------------------------------------------------
  const opening = roundTo(Math.min(price, fairPrice) * 0.93, 1000);
  tips.push(`Start budet rundt ${fmt(opening)} kr, og ha ${fmt(Math.min(price, fairPrice))} kr som smertegrense.`);
  tips.push('Be om en uavhengig tilstandstest (for eksempel NAF-test) før du kjøper. Ved privatkjøp gjelder færre rettigheter enn hos forhandler.');
  if (!vehicle) tips.push('Slå opp registreringsnummeret hos Statens vegvesen for å sjekke EU-kontroll og tekniske data.');

  score = Math.round(clamp(score, 1, 10));

  return {
    ok: true,
    score,
    verdict: verdict(score),
    price,
    fairPrice,
    fairPriceRange: [roundTo(fairPrice * 0.92, 1000), roundTo(fairPrice * 1.08, 1000)],
    priceBasis,
    confidence,
    kmPerYear,
    model: modelInfo ? `${modelInfo.make} ${modelInfo.model}` : null,
    findings,
    weakPoints: weakPoints.map((w) => ({ severity: w.severity, text: w.text })),
    redFlags: flags.map((f) => ({ text: f.text, match: f.match, weight: f.weight })),
    tips: [...new Set(tips)],
    missing,
  };
}

function verdict(score) {
  if (score >= 9) return 'Svært godt kjøp';
  if (score >= 7) return 'Godt kjøp';
  if (score >= 5) return 'Greit, men forhandle';
  if (score >= 3) return 'Tvilsomt';
  return 'Hold deg unna';
}

function fmt(n) {
  return Math.round(n).toLocaleString('nb-NO').replace(/ /g, ' ');
}

function pct(x) {
  return `${Math.round(x * 100)} %`;
}
