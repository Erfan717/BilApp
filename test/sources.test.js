import { test } from 'node:test';
import assert from 'node:assert/strict';
import { parseFinnHtml, validateFinnUrl } from '../src/finn.js';
import { parseVehicle, normalizeRegnr, lookupVehicle } from '../src/vegvesen.js';

test('godtar bare finn.no-lenker', () => {
  assert.ok(validateFinnUrl('https://www.finn.no/mobility/item/123'));
  assert.throws(() => validateFinnUrl('https://evil.example/finn.no'));
  assert.throws(() => validateFinnUrl('http://www.finn.no/x'));
});

test('tolker en FINN-lignende side', () => {
  const html = `<html><head><meta property="og:title" content="Volkswagen Golf 1.4 TSI"></head><body>
    <dl><dt>Modellår</dt><dd>2017</dd><dt>Kilometerstand</dt><dd>120&nbsp;000 km</dd>
    <dt>Drivstoff</dt><dd>Bensin</dd><dt>Girkasse</dt><dd>Automat</dd></dl>
    <div>Totalpris</div><div>189 900 kr</div>
    <h2>Beskrivelse</h2><p>Pen bil. Selges som den står.</p><h2>Kontakt</h2></body></html>`;
  const d = parseFinnHtml(html);
  assert.equal(d.make, 'Volkswagen');
  assert.equal(d.model, 'Golf 1.4 TSI');
  assert.equal(d.year, 2017);
  assert.equal(d.km, 120000);
  assert.equal(d.price, 189900);
  assert.equal(d.fuel, 'Bensin');
  assert.equal(d.gearbox, 'Automat');
  assert.match(d.description, /Selges som den står/);
});

test('tolker svar fra Vegvesenet', () => {
  const json = { kjoretoydataListe: [{
    godkjenning: {
      forstegangsGodkjenning: { forstegangRegistrertDato: '2015-03-10' },
      tekniskGodkjenning: { tekniskeData: {
        generelt: { merke: [{ merke: 'VOLKSWAGEN' }], handelsbetegnelse: ['GOLF'] },
        motorOgDrivverk: { motor: [{ drivstoff: [{ drivstoffKode: { kodeNavn: 'Diesel' } }] }] },
      } },
    },
    forstegangsregistrering: { registrertForstegangNorgeDato: '2018-06-01' },
    periodiskKjoretoyKontroll: { kontrollfrist: '2027-05-31', sistGodkjent: '2025-05-02' },
  }] };
  const v = parseVehicle(json, 'AB12345');
  assert.equal(v.make, 'VOLKSWAGEN');
  assert.equal(v.year, 2015);
  assert.equal(v.importert, true);
  assert.equal(v.kontrollfrist, '2027-05-31');
});

test('regnr og manglende nøkkel', async () => {
  assert.equal(normalizeRegnr('ab 12345'), 'AB12345');
  assert.throws(() => normalizeRegnr('hei'));
  await assert.rejects(lookupVehicle('AB12345', ''), /VEGVESEN_API_KEY/);
});
