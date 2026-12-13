// Ser etter røde flagg og positive tegn i annonseteksten.

const RED_FLAGS = [
  { re: /selges som (den|han|hun) står|som den står og går|som beskrevet uten garanti/i, weight: 1, text: '«Selges som den står»: selger prøver å begrense ansvaret for feil.', tip: '«Selges som den står» betyr ikke at du mister alle rettigheter, men det blir vanskeligere å reklamere. Krev tilstandstest før kjøp.' },
  { re: /(mangler|ingen|uten|ukjent|mistet)\s+(\S+\s+)?(service[a-zæøå]*|historikk)|service(hefte|historikk)\s+(mangler|finnes ikke)/i, noNegation: true, weight: 1.5, text: 'Servicehistorikk mangler eller er ukjent.', tip: 'Uten servicehistorikk vet du ikke hvordan bilen er tatt vare på. Det rettferdiggjør et klart lavere bud.' },
  { re: /motorlampe|motorlys|varsellampe|feilkode|lyser (på|i) dashbord/i, weight: 1.5, text: 'Varsellampe eller feilkode er nevnt.', tip: 'Varsellampe/feilkode er nevnt. Be om en feilkodeavlesning før du byr.' },
  { re: /starter ikke|start(er)? dårlig|går ikke/i, weight: 2, text: 'Bilen starter dårlig eller ikke.' },
  { re: /\brust(?!fri|beskytt|behandl|sikr)/i, weight: 1, text: 'Rust er nevnt.', tip: 'Rust er nevnt. Se under bilen og i hjulbuer, og trekk fra kostnaden for utbedring.' },
  { re: /kollisjon|kolisjon|skadet|skade på|bulk|ulykke|kondemn/i, weight: 1, text: 'Skade eller kollisjon er nevnt.', tip: 'Spør hvordan skaden er reparert, og om det finnes verkstedsdokumentasjon.' },
  { re: /lyd fra|rare lyder|ulyd|banking|bank i|rasling|ralling/i, weight: 1, text: 'Uvanlige lyder er nevnt.' },
  { re: /hakker|rykker|sluring|slurer|girkasse(n)? (har|må|er)/i, weight: 1.5, text: 'Mulige problemer med girkasse eller clutch.' },
  { re: /lekk|lekker|oljesøl|svetter olje/i, weight: 1, text: 'Lekkasje er nevnt.' },
  { re: /ikke eu-?godkjent|må (eu-?)?kontrolleres|ikke godkjent (på )?eu|eu-?kontroll (gått ut|utløpt)|avskiltet/i, weight: 1, text: 'Bilen er ikke EU-godkjent eller er avskiltet.' },
  { re: /registerreim (må|bør|skal) (byttes|skiftes)|ikke byttet registerreim/i, weight: 0.75, text: 'Registerreim må byttes snart.', tip: 'Registerreimbytte koster ofte flere tusen kroner. Trekk det fra budet.' },
  { re: /\bdefekt|fungerer ikke|virker ikke|må fikses|trenger reparasjon/i, weight: 1, text: 'Noe er defekt eller virker ikke.' },
  { re: /kun kontant|forskudd|betal(ing)? (før|på forhånd)|sendes fra utlandet/i, weight: 2, text: 'Uvanlige betalingsvilkår. Vær obs på svindel.', tip: 'Betal aldri på forskudd før du har sett bilen og fått papirene. Bruk en trygg betalingsløsning.' },
];

const POSITIVES = [
  { re: /full(t|stendig)? service(hefte|historikk)|fulgt serviceprogram|service (hos|fulgt) (merke)?verksted/i, weight: 0.5, text: 'Annonsen sier at bilen har full servicehistorikk.' },
  { re: /naf[- ]?test|tilstandsrapport|tilstandstest/i, weight: 0.5, text: 'Tilstandsrapport/NAF-test er nevnt.' },
  { re: /registerreim(en)? (er )?(byttet|skiftet)|byttet registerreim/i, weight: 0.25, text: 'Registerreim er byttet.' },
  { re: /\bgaranti\b|bruktbilgaranti/i, weight: 0.25, text: 'Garanti er nevnt.' },
];

export function findRedFlags(text) {
  const flags = [];
  const positives = [];
  if (!text) return { flags, positives };
  for (const f of RED_FLAGS) {
    const m = firstUnnegatedMatch(text, f.re, f.noNegation);
    if (m) flags.push({ text: f.text, tip: f.tip, weight: f.weight, match: m });
  }
  for (const p of POSITIVES) {
    if (p.re.test(text)) positives.push({ text: p.text, weight: p.weight });
  }
  return { flags, positives };
}

// «ingen rust», «ikke skadet» o.l. skal ikke gi rødt flagg.
const NEGATION = /(ingen|uten|ikke|aldri|fri for|null)\s+(\S+\s+)?$/i;

function firstUnnegatedMatch(text, re, noNegation) {
  const global = new RegExp(re.source, re.flags.includes('g') ? re.flags : `${re.flags}g`);
  for (const m of text.matchAll(global)) {
    if (noNegation) return m[0];
    const before = text.slice(Math.max(0, m.index - 20), m.index);
    if (!NEGATION.test(before)) return m[0];
  }
  return null;
}
