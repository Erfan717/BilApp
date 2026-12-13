// Oppslag i Statens vegvesens åpne API for tekniske kjøretøyopplysninger.
// Krever gratis API-nøkkel (miljøvariabel VEGVESEN_API_KEY).
// Merk: eierhistorikk finnes ikke i det åpne API-et. Det krever et eget
// API med eierinformasjon og egen avtale med Vegvesenet.

export const VEGVESEN_URL = 'https://akfell-datautlevering.atlas.vegvesen.no/enkeltoppslag/kjoretoydata';

export function normalizeRegnr(raw) {
  const r = String(raw || '').toUpperCase().replace(/[\s-]/g, '');
  if (!/^[A-ZÆØÅ]{1,2}\d{3,5}$/.test(r)) throw new Error('Ugyldig registreringsnummer (f.eks. AB12345).');
  return r;
}

export async function lookupVehicle(regnr, apiKey, fetchImpl = fetch) {
  if (!apiKey) {
    const err = new Error('Vegvesen-oppslag er ikke satt opp (mangler VEGVESEN_API_KEY).');
    err.code = 'NO_KEY';
    throw err;
  }
  const r = normalizeRegnr(regnr);
  const res = await fetchImpl(`${VEGVESEN_URL}?kjennemerke=${encodeURIComponent(r)}`, {
    headers: { 'SVV-Authorization': `Apikey ${apiKey}`, Accept: 'application/json' },
    signal: AbortSignal.timeout(10000),
  });
  if (res.status === 404 || res.status === 204) throw new Error('Fant ikke kjøretøyet.');
  if (!res.ok) throw new Error(`Vegvesenet svarte med status ${res.status}.`);
  return parseVehicle(await res.json(), r);
}

export function parseVehicle(json, regnr) {
  const k = json?.kjoretoydataListe?.[0];
  if (!k) throw new Error('Fant ikke kjøretøyet.');
  const generelt = k.godkjenning?.tekniskGodkjenning?.tekniskeData?.generelt ?? {};
  const motor = k.godkjenning?.tekniskGodkjenning?.tekniskeData?.motorOgDrivverk ?? {};
  const forstegang = k.forstegangsregistrering?.registrertForstegangNorgeDato ?? null;
  const tidligereReg = k.godkjenning?.forstegangsGodkjenning?.forstegangRegistrertDato ?? null;
  const fuel = motor.motor?.[0]?.drivstoff?.[0]?.drivstoffKode?.kodeNavn ?? '';
  const gear = motor.girkassetype?.kodeBeskrivelse ?? motor.girkassetype?.kodeNavn ?? '';
  const year = num((tidligereReg || forstegang || '').slice(0, 4));

  return {
    regnr,
    make: generelt.merke?.[0]?.merke ?? '',
    model: generelt.handelsbetegnelse?.[0] ?? '',
    year,
    fuel,
    gearbox: gear,
    firstRegisteredNorway: forstegang,
    firstRegistered: tidligereReg,
    importert: Boolean(forstegang && tidligereReg && forstegang.slice(0, 7) !== tidligereReg.slice(0, 7)),
    kontrollfrist: k.periodiskKjoretoyKontroll?.kontrollfrist ?? null,
    sistGodkjent: k.periodiskKjoretoyKontroll?.sistGodkjent ?? null,
    registreringsstatus: k.registrering?.registreringsstatus?.kodeBeskrivelse ?? null,
  };
}

const num = (s) => (s ? Number(s) || null : null);
