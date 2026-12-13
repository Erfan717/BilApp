import { test } from 'node:test';
import assert from 'node:assert/strict';
import { evaluate, retention, parseComparables, normalizeFuel } from '../src/evaluate.js';
import { findModel } from '../src/models.js';
import { findRedFlags } from '../src/redflags.js';

const NOW = new Date('2026-12-13T12:00:00Z');

test('finner modell og foretrekker lengste alias', () => {
  assert.equal(findModel('Volkswagen', 'e-Golf 35.8 kWh').model, 'e-Golf');
  assert.equal(findModel('VW', 'Golf 1.4 TSI').model, 'Golf');
  assert.equal(findModel('Tesla', 'Model 3 Long Range').model, 'Model 3');
  assert.equal(findModel('Ukjent', 'Bil'), null);
});

test('verditap synker med alder', () => {
  assert.ok(retention(1, false) > retention(5, false));
  assert.ok(retention(10, true) < retention(10, false));
});

test('billig bil med normal km får høy score', () => {
  const r = evaluate({ make: 'Toyota', model: 'RAV4', year: 2019, km: 90000, price: 200000, fuel: 'hybrid', gearbox: 'automat' }, NOW);
  assert.equal(r.ok, true);
  assert.ok(r.score >= 8, `score ${r.score}`);
  assert.ok(r.fairPrice > r.price);
});

test('dyr bil med røde flagg og kjente svakheter får lav score', () => {
  const r = evaluate({
    make: 'Peugeot', model: '208 1.2 PureTech', year: 2016, km: 260000, price: 150000, fuel: 'bensin',
    description: 'Selges som den står. Mangler servicehefte. Motorlampe lyser.',
  }, NOW);
  assert.ok(r.score <= 3, `score ${r.score}`);
  assert.equal(r.weakPoints.length, 1);
  assert.ok(r.redFlags.length >= 3);
  assert.ok(r.tips.length >= 3);
});

test('mangler pris gir tydelig feilmelding', () => {
  const r = evaluate({ make: 'Volvo', model: 'V70', year: 2012 }, NOW);
  assert.equal(r.ok, false);
  assert.match(r.message, /pris/);
});

test('lignende biler styrer prisanslaget', () => {
  const r = evaluate({ make: 'Skoda', model: 'Octavia', year: 2018, km: 100000, price: 170000, comparables: '180 000\n175000\n185 000' }, NOW);
  assert.equal(r.confidence, 'god');
  assert.ok(Math.abs(r.fairPrice - 180000) < 30000);
});

test('girkassefilter: manuell Golf får ikke DSG-advarsel', () => {
  const r = evaluate({ make: 'VW', model: 'Golf', year: 2016, km: 100000, price: 150000, fuel: 'diesel', gearbox: 'manuell' }, NOW);
  assert.equal(r.weakPoints.some((w) => /DSG/.test(w.text)), false);
});

test('EU-kontroll som har gått ut trekker ned', () => {
  const base = { make: 'Volvo', model: 'V70', year: 2014, km: 150000, price: 120000, fuel: 'diesel' };
  const a = evaluate(base, NOW);
  const b = evaluate({ ...base, vehicle: { kontrollfrist: '2026-06-01' } }, NOW);
  assert.ok(b.score <= a.score);
  assert.ok(b.findings.some((f) => f.area === 'EU-kontroll' && f.type === 'bad'));
});

test('røde flagg tar hensyn til nektelse', () => {
  assert.equal(findRedFlags('Ingen rust. Ikke skadet.').flags.length, 0);
  assert.equal(findRedFlags('Litt rust på terskel.').flags.length, 1);
  assert.equal(findRedFlags('Rustbeskyttet i 2022.').flags.length, 0);
  assert.equal(findRedFlags('Bilen har ingen servicehistorikk.').flags.length, 1);
  assert.equal(findRedFlags('Full servicehistorikk, NAF-test følger.').positives.length, 2);
});

test('hjelpefunksjoner', () => {
  assert.deepEqual(parseComparables('100 000\n120.000; 90000 kr'), [100000, 120000, 90000]);
  assert.equal(normalizeFuel('El'), 'elektrisk');
  assert.equal(normalizeFuel('Plug-in hybrid'), 'hybrid');
});

test('fanger «mangler noe servicehistorikk»', () => {
  assert.equal(findRedFlags('Mangler noe servicehistorikk.').flags.length, 1);
});
