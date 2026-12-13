// Henter det vi rimelig kan fra én FINN-annonse som brukeren selv har limt inn.
//
// FINN har ikke et åpent API, og vilkårene deres begrenser automatisert
// innhenting. Derfor henter vi bare den ene siden brukeren ber om, én gang,
// og brukeren må alltid sjekke og rette feltene selv. Ingen søk, ingen
// lagring, ingen massehenting.

const ALLOWED_HOSTS = new Set(['finn.no', 'www.finn.no', 'm.finn.no']);

export function validateFinnUrl(raw) {
  let url;
  try {
    url = new URL(String(raw).trim());
  } catch {
    throw new Error('Ugyldig lenke.');
  }
  if (url.protocol !== 'https:' || !ALLOWED_HOSTS.has(url.hostname)) {
    throw new Error('Lenken må være en https-lenke til finn.no.');
  }
  return url;
}

export async function fetchFinnListing(raw, fetchImpl = fetch) {
  const url = validateFinnUrl(raw);
  const res = await fetchImpl(url, {
    headers: { 'User-Agent': 'BilApp-prototype/0.1 (enkeltoppslag)', 'Accept-Language': 'nb-NO' },
    redirect: 'follow',
    signal: AbortSignal.timeout(10000),
  });
  if (res.url && !ALLOWED_HOSTS.has(new URL(res.url).hostname)) throw new Error('FINN sendte oss videre til et annet nettsted.');
  if (!res.ok) throw new Error(`FINN svarte med status ${res.status}.`);
  const html = await res.text();
  return parseFinnHtml(html);
}

export function htmlToText(html) {
  return html
    .replace(/<script[\s\S]*?<\/script>/gi, ' ')
    .replace(/<style[\s\S]*?<\/style>/gi, ' ')
    .replace(/<(br|\/p|\/div|\/li|\/h\d|\/dt|\/dd|\/tr)[^>]*>/gi, '\n')
    .replace(/<[^>]+>/g, ' ')
    .replace(/&nbsp;|&#160;/g, ' ')
    .replace(/&amp;/g, '&')
    .replace(/&quot;/g, '"')
    .replace(/&#39;|&apos;/g, "'")
    .replace(/&lt;/g, '<')
    .replace(/&gt;/g, '>')
    .replace(/[ \t ]+/g, ' ')
    .replace(/\n\s*/g, '\n')
    .trim();
}

function meta(html, prop) {
  const re = new RegExp(`<meta[^>]+(?:property|name)=["']${prop}["'][^>]*content=["']([^"']*)["']`, 'i');
  const re2 = new RegExp(`<meta[^>]+content=["']([^"']*)["'][^>]*(?:property|name)=["']${prop}["']`, 'i');
  const m = html.match(re) || html.match(re2);
  return m ? htmlToText(m[1]) : '';
}

const num = (s) => (s ? Number(String(s).replace(/[^\d]/g, '')) || null : null);

function after(text, label, valueRe) {
  const re = new RegExp(`${label}\\s*:?\\s*\\n?\\s*${valueRe}`, 'i');
  const m = text.match(re);
  return m ? m[1].trim() : '';
}

export function parseFinnHtml(html) {
  const text = htmlToText(html);
  const title = meta(html, 'og:title') || (html.match(/<title>([^<]*)<\/title>/i)?.[1] ?? '').trim();
  const ogDescription = meta(html, 'og:description');

  const price = num(after(text, 'Totalpris', '([\\d  .]+)\\s*kr')) || num(after(text, 'Pris', '([\\d  .]+)\\s*kr'));
  const km = num(after(text, 'Kilometerstand', '([\\d  .]+)\\s*km'));
  const year = num(after(text, 'Modellår', '(\\d{4})')) || num(after(text, 'Årsmodell', '(\\d{4})'));
  const fuel = after(text, 'Drivstoff', '([A-Za-zÆØÅæøå +-]+?)(?:\\n|$)');
  const gearbox = after(text, 'Girkasse', '([A-Za-zÆØÅæøå]+)');
  const regnr = after(text, 'Registreringsnummer', '([A-Z]{2}\\s?\\d{4,5})').replace(/\s/g, '');
  const make = after(text, 'Merke', '([A-Za-zÆØÅæøå -]+?)(?:\\n|$)');
  const model = after(text, 'Modell', '([^\\n]+)');
  const equipment = section(text, 'Utstyr', ['Beskrivelse', 'Om bilen', 'Spesifikasjoner']);
  const description = section(text, 'Beskrivelse', ['Utstyr', 'Kontakt', 'FINN-kode', 'Annonsen']) || ogDescription;

  // Faller tilbake på tittelen (f.eks. «Volkswagen Golf 1.4 TSI») for merke/modell.
  let guessMake = make;
  let guessModel = model;
  if (!guessMake && title) {
    const parts = title.replace(/\s*\|.*$/, '').trim().split(/\s+/);
    guessMake = parts[0] || '';
    guessModel = parts.slice(1).join(' ');
  }

  return {
    title,
    make: guessMake,
    model: guessModel,
    year,
    km,
    price,
    fuel,
    gearbox,
    regnr,
    equipment: equipment.slice(0, 2000),
    description: description.slice(0, 5000),
  };
}

function section(text, start, ends) {
  const i = text.search(new RegExp(`(^|\\n)${start}\\s*\\n`, 'i'));
  if (i < 0) return '';
  const rest = text.slice(i).replace(new RegExp(`^\\n?${start}\\s*\\n`, 'i'), '');
  let end = rest.length;
  for (const e of ends) {
    const j = rest.search(new RegExp(`\\n${e}\\b`, 'i'));
    if (j >= 0 && j < end) end = j;
  }
  return rest.slice(0, end).trim();
}
