// Grov modelldatabase for prototypen.
//
// newPrice: omtrentlig nypris i NOK for en typisk utgave (grovt anslag, brukes
// som utgangspunkt for verditap). issues: kjente svakheter som ofte nevnes for
// modellen i gitte årsmodeller. Dette er generelle ting å sjekke, ikke fasit.
// severity: 1 = verdt å sjekke, 2 = kjent problem, 3 = alvorlig/kostbart.

export const MODELS = [
  {
    make: 'Volkswagen', model: 'Golf', aliases: ['golf'], newPrice: 350000,
    issues: [
      { years: [2008, 2012], fuel: ['bensin'], severity: 2, text: '1.2/1.4 TSI (EA111): registerkjeden kan strekke seg. Lytt etter rasling ved kaldstart.' },
      { years: [2013, 2020], gearbox: 'automat', severity: 2, text: '7-trinns DSG (DQ200) på mindre motorer: kjent for feil på mekatronikk/clutch. Prøvekjør i kø og lavt tempo.' },
      { years: [2013, 2020], fuel: ['bensin'], severity: 1, text: 'EA211-motorer: termostathus/vannpumpe i plast kan lekke kjølevæske.' },
    ],
  },
  {
    make: 'Volkswagen', model: 'e-Golf', aliases: ['e-golf', 'egolf'], newPrice: 330000, ev: true,
    issues: [
      { years: [2014, 2020], severity: 1, text: 'Sjekk batteriets helsetilstand (SOH) og om bilen har varmepumpe. Rekkevidden synker merkbart om vinteren.' },
    ],
  },
  {
    make: 'Volkswagen', model: 'Passat', aliases: ['passat'], newPrice: 450000,
    issues: [
      { years: [2009, 2015], fuel: ['diesel'], severity: 2, text: '2.0 TDI (EA189): dieselgate-oppdatering, EGR og partikkelfilter kan gi problemer. Sjekk at oppdateringen er utført.' },
      { years: [2011, 2020], gearbox: 'automat', severity: 1, text: 'DSG-girkasse: sjekk at girolje er byttet etter serviceplan.' },
    ],
  },
  {
    make: 'Volkswagen', model: 'ID.3', aliases: ['id.3', 'id3'], newPrice: 380000, ev: true,
    issues: [
      { years: [2020, 2022], severity: 1, text: 'Tidlige biler hadde mye programvarefeil. Sjekk at bilen har fått siste programvare.' },
    ],
  },
  {
    make: 'Volkswagen', model: 'ID.4', aliases: ['id.4', 'id4'], newPrice: 470000, ev: true,
    issues: [
      { years: [2020, 2022], severity: 1, text: 'Tidlige biler hadde mye programvarefeil. Sjekk at bilen har fått siste programvare.' },
    ],
  },
  {
    make: 'Tesla', model: 'Model S', aliases: ['model s'], newPrice: 750000, ev: true,
    issues: [
      { years: [2012, 2016], severity: 3, text: 'Drivenheten kan få lager-/motorlyd (summing ved akselerasjon). Kostbart utenfor garanti.' },
      { years: [2012, 2018], severity: 2, text: 'Hovedskjermen (MCU1) har kjent minnefeil (eMMC). Sjekk om den er byttet eller oppgradert.' },
      { years: [2012, 2020], severity: 1, text: 'Dørhåndtak og luftfjæring er vanlige reparasjoner.' },
    ],
  },
  {
    make: 'Tesla', model: 'Model 3', aliases: ['model 3', 'model3'], newPrice: 450000, ev: true,
    issues: [
      { years: [2019, 2021], severity: 1, text: 'Sjekk fremre kontrollarmer (knirk), lakk og panelspalter. 12V-batteriet er en vanlig slitedel.' },
    ],
  },
  {
    make: 'Tesla', model: 'Model Y', aliases: ['model y', 'modely'], newPrice: 520000, ev: true,
    issues: [
      { years: [2021, 2022], severity: 1, text: 'Sjekk byggekvalitet: panelspalter, lakk og lekkasjer rundt bakluke.' },
    ],
  },
  {
    make: 'Nissan', model: 'Leaf', aliases: ['leaf'], newPrice: 300000, ev: true,
    issues: [
      { years: [2011, 2017], severity: 3, text: 'Batteriet har ikke aktiv kjøling og mister kapasitet. Be om batterirapport (SOH / antall «streker»).' },
      { years: [2018, 2024], severity: 1, text: 'Batteriet kan bli varmt ved flere hurtigladinger på rad (rapidgate). Sjekk batterirapport.' },
    ],
  },
  {
    make: 'Nissan', model: 'Qashqai', aliases: ['qashqai'], newPrice: 350000,
    issues: [
      { years: [2014, 2017], fuel: ['bensin'], severity: 2, text: '1.2 DIG-T: rapportert oljeforbruk og registerkjedeproblemer.' },
      { years: [2014, 2021], gearbox: 'automat', severity: 2, text: 'Xtronic CVT-girkasse: sjekk for during/rykk, og at olje er byttet.' },
    ],
  },
  {
    make: 'Toyota', model: 'RAV4', aliases: ['rav4', 'rav 4'], newPrice: 450000,
    issues: [
      { years: [2000, 2030], severity: 1, text: 'Regnes som pålitelig. Sjekk servicehistorikk og hybridsystemet ved høy km.' },
    ],
  },
  {
    make: 'Toyota', model: 'Corolla', aliases: ['corolla', 'auris'], newPrice: 320000,
    issues: [
      { years: [2000, 2030], severity: 1, text: 'Regnes som pålitelig. Sjekk servicehistorikk og hybridbatteri på eldre biler.' },
    ],
  },
  {
    make: 'Toyota', model: 'Prius', aliases: ['prius'], newPrice: 350000,
    issues: [
      { years: [2010, 2015], severity: 2, text: '1.8 hybrid: EGR-kjøler/EGR-ventil kan tette seg og i verste fall skade toppakningen. Spør om EGR er rengjort.' },
      { years: [2004, 2015], severity: 1, text: 'Hybridbatteriet er en slitedel på eldre biler. Be om test av batteriet.' },
    ],
  },
  {
    make: 'Volvo', model: 'V70', aliases: ['v70', 'xc70'], newPrice: 500000,
    issues: [
      { years: [2008, 2016], fuel: ['diesel'], severity: 2, text: 'D5/D3: EGR-ventil og partikkelfilter kan gi problemer, særlig ved mye bykjøring.' },
      { years: [2008, 2016], gearbox: 'automat', severity: 1, text: 'Automatgir: sjekk at girolje er byttet, og at girskift er myke.' },
    ],
  },
  {
    make: 'Volvo', model: 'XC60', aliases: ['xc60', 'xc 60'], newPrice: 600000,
    issues: [
      { years: [2009, 2017], fuel: ['diesel'], severity: 2, text: 'D5/D4: EGR-ventil og partikkelfilter kan gi problemer, særlig ved mye bykjøring.' },
      { years: [2015, 2019], fuel: ['bensin', 'hybrid'], severity: 2, text: '2.0 Drive-E bensin (T5/T6/T8): rapportert høyt oljeforbruk (stempelringer).' },
    ],
  },
  {
    make: 'Volvo', model: 'XC90', aliases: ['xc90', 'xc 90'], newPrice: 900000,
    issues: [
      { years: [2015, 2019], severity: 2, text: 'Luftfjæring og infotainment er vanlige feilkilder. Sjekk at alt fungerer.' },
      { years: [2015, 2019], fuel: ['bensin', 'hybrid'], severity: 2, text: '2.0 Drive-E bensin (T5/T6/T8): rapportert høyt oljeforbruk (stempelringer).' },
    ],
  },
  {
    make: 'BMW', model: '3-serie', aliases: ['3-serie', '3 serie', '3-series', '320', '318', '330', '320d', '318d', '330e', '320i'], newPrice: 550000,
    issues: [
      { years: [2007, 2014], fuel: ['diesel'], severity: 3, text: 'N47-diesel: registerkjeden (bak på motoren) kan ryke. Lytt etter rasling, spør om kjeden er byttet.' },
      { years: [2012, 2015], fuel: ['bensin'], severity: 2, text: 'N20-bensin: kjent for problemer med registerkjedeføringer.' },
    ],
  },
  {
    make: 'Audi', model: 'A4', aliases: ['a4'], newPrice: 500000,
    issues: [
      { years: [2008, 2014], fuel: ['bensin'], severity: 3, text: '2.0 TFSI: kjent for høyt oljeforbruk (stempelringer). Spør om forbruket og om motoren er utbedret.' },
    ],
  },
  {
    make: 'Audi', model: 'Q5', aliases: ['q5'], newPrice: 650000,
    issues: [
      { years: [2008, 2014], fuel: ['bensin'], severity: 3, text: '2.0 TFSI: kjent for høyt oljeforbruk (stempelringer). Spør om forbruket og om motoren er utbedret.' },
    ],
  },
  {
    make: 'Mercedes-Benz', model: 'C-klasse', aliases: ['c-klasse', 'c klasse', 'c-class', 'c200', 'c220', 'c180', 'c 200', 'c 220'], newPrice: 550000,
    issues: [
      { years: [2008, 2012], fuel: ['diesel'], severity: 2, text: 'OM651-diesel: tidlige dyser (Delphi) hadde kjente feil. Sjekk om de er byttet.' },
    ],
  },
  {
    make: 'Skoda', model: 'Octavia', aliases: ['octavia'], newPrice: 350000,
    issues: [
      { years: [2013, 2020], gearbox: 'automat', severity: 2, text: '7-trinns DSG (DQ200) på mindre motorer: kjent for feil på mekatronikk/clutch.' },
      { years: [2013, 2020], fuel: ['diesel'], severity: 1, text: 'TDI: EGR og partikkelfilter liker ikke mye kort bykjøring.' },
    ],
  },
  {
    make: 'Ford', model: 'Focus', aliases: ['focus'], newPrice: 300000,
    issues: [
      { years: [2011, 2018], gearbox: 'automat', severity: 3, text: 'Powershift-automatgir (DPS6): kjent for rykk og clutchfeil.' },
      { years: [2012, 2018], fuel: ['bensin'], severity: 2, text: '1.0 EcoBoost: kjølevæskelekkasje og overoppheting er rapportert.' },
    ],
  },
  {
    make: 'Peugeot', model: '208', aliases: ['208'], newPrice: 250000,
    issues: [
      { years: [2014, 2022], fuel: ['bensin'], severity: 3, text: '1.2 PureTech: registerreimen går i olje og kan gå i oppløsning. Spør om reimen er byttet.' },
    ],
  },
  {
    make: 'Peugeot', model: '308', aliases: ['308'], newPrice: 300000,
    issues: [
      { years: [2014, 2022], fuel: ['bensin'], severity: 3, text: '1.2 PureTech: registerreimen går i olje og kan gå i oppløsning. Spør om reimen er byttet.' },
    ],
  },
  {
    make: 'Hyundai', model: 'Kona', aliases: ['kona'], newPrice: 380000,
    issues: [
      { years: [2018, 2020], fuel: ['elektrisk'], severity: 2, text: 'Kona Electric var omfattet av tilbakekalling av batteri. Sjekk at tilbakekallingen er utført.' },
    ],
  },
  {
    make: 'Hyundai', model: 'Ioniq 5', aliases: ['ioniq 5', 'ioniq5'], newPrice: 470000, ev: true,
    issues: [
      { years: [2021, 2023], severity: 2, text: 'Kjent feil på ICCU (lader 12V-batteriet). Sjekk at tilbakekalling/oppdatering er utført.' },
    ],
  },
  {
    make: 'Kia', model: 'EV6', aliases: ['ev6'], newPrice: 500000, ev: true,
    issues: [
      { years: [2021, 2023], severity: 2, text: 'Kjent feil på ICCU (lader 12V-batteriet). Sjekk at tilbakekalling/oppdatering er utført.' },
    ],
  },
  {
    make: 'Kia', model: 'Niro', aliases: ['niro', 'e-niro', 'eniro'], newPrice: 400000,
    issues: [
      { years: [2018, 2022], severity: 1, text: 'Sjekk at alle tilbakekallinger og programvareoppdateringer er utført.' },
    ],
  },
  {
    make: 'Mitsubishi', model: 'Outlander', aliases: ['outlander'], newPrice: 450000,
    issues: [
      { years: [2013, 2020], fuel: ['hybrid'], severity: 2, text: 'PHEV: batterikapasiteten synker med alderen. Be om batteritest og sjekk elektrisk rekkevidde.' },
    ],
  },
];

// Grov nypris når modellen ikke er kjent, etter merke.
const BRAND_NEW_PRICE = {
  'porsche': 1100000, 'land rover': 900000, 'mercedes-benz': 600000, 'bmw': 600000,
  'audi': 550000, 'volvo': 550000, 'tesla': 550000, 'lexus': 550000, 'polestar': 550000,
  'volkswagen': 380000, 'toyota': 380000, 'skoda': 350000, 'hyundai': 370000, 'kia': 370000,
  'nissan': 330000, 'ford': 330000, 'mazda': 350000, 'subaru': 400000, 'mitsubishi': 380000,
  'peugeot': 300000, 'citroen': 280000, 'renault': 280000, 'opel': 300000, 'seat': 300000,
  'suzuki': 250000, 'fiat': 230000, 'dacia': 220000, 'mg': 300000, 'byd': 400000,
};
export const DEFAULT_NEW_PRICE = 380000;

const MAKE_ALIASES = {
  'vw': 'volkswagen', 'mercedes': 'mercedes-benz', 'benz': 'mercedes-benz', 'škoda': 'skoda',
  'citroën': 'citroen',
};

export function normalizeMake(make) {
  const m = String(make || '').trim().toLowerCase();
  return MAKE_ALIASES[m] || m;
}

export function findModel(make, model) {
  const mk = normalizeMake(make);
  const md = String(model || '').trim().toLowerCase();
  if (!md) return null;
  const candidates = MODELS.filter((e) => !mk || e.make.toLowerCase() === mk);
  // Lengste alias som matcher vinner, så «e-Golf» ikke blir «Golf».
  let best = null;
  let bestLen = 0;
  for (const entry of candidates) {
    for (const alias of [entry.model.toLowerCase(), ...entry.aliases]) {
      const re = new RegExp(`(^|[^a-z0-9])${alias.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')}($|[^a-z0-9])`);
      if (re.test(md) && alias.length > bestLen) {
        best = entry;
        bestLen = alias.length;
      }
    }
  }
  return best;
}

export function brandNewPrice(make) {
  return BRAND_NEW_PRICE[normalizeMake(make)] ?? null;
}

// Noen merker holder verdien bedre (eller dårligere) enn snittet.
const BRAND_RESIDUAL = {
  'toyota': 1.15, 'lexus': 1.1, 'porsche': 1.1, 'volvo': 1.03, 'tesla': 1.0,
  'nissan': 0.92, 'peugeot': 0.9, 'citroen': 0.88, 'renault': 0.9, 'fiat': 0.88, 'opel': 0.92,
};

export function brandResidual(make) {
  return BRAND_RESIDUAL[normalizeMake(make)] ?? 1;
}
