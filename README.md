# BilApp (arbeidsnavn)

Prototype av en webapp som vurderer om en bruktbil er et godt kjøp.

Lim inn en FINN-lenke eller skriv inn bilen selv (merke, modell, år, km, pris, drivstoff, girkasse, utstyr). Appen gir:

- **Poengsum fra 1 til 10** og en kort konklusjon
- **Anslag på riktig pris**, med et intervall og hvor sikkert anslaget er
- **Funn**: pris mot anslag, km per år, forventet verditap, EU-kontroll
- **Kjente svakheter** for modellen og årsmodellen
- **Røde flagg** i annonseteksten, som «selges som den står» eller manglende servicehistorikk
- **Tips til forhandlingen**, med forslag til startbud og smertegrense

## Kom i gang

Krever Node.js 22 eller nyere. Ingen avhengigheter å installere.

```bash
cp .env.example .env   # valgfritt: legg inn VEGVESEN_API_KEY
npm start              # http://localhost:3000
npm test
```

## Datakilder og begrensninger

| Kilde | Status |
| --- | --- |
| **FINN.no** | Har ikke åpent API, og vilkårene begrenser automatisert innhenting. Appen henter bare den ene annonsen brukeren limer inn, én gang, og brukeren må sjekke og rette feltene. Ingen søk eller lagring. FINN kan endre siden sin når som helst, så hentingen kan slutte å virke. |
| **Statens vegvesen** | Åpent API for tekniske kjøretøyopplysninger (EU-kontrollfrist, første registrering, merke, modell). Krever gratis API-nøkkel fra vegvesen.no, satt i `VEGVESEN_API_KEY`. **Eierhistorikk** finnes ikke i det åpne API-et; det krever et eget API og avtale med Vegvesenet. |
| **Markedspris** | Ingen åpen kilde. Appen bruker en grov verditapsmodell (omtrentlig nypris, alder, km, merke, utstyr). Limer brukeren inn priser på lignende biler, vektes de tyngst. |
| **Kjente svakheter** | Liten håndlaget liste over ca. 30 vanlige modeller i `src/models.js`. Generelle ting å sjekke, ikke fasit. |

## Struktur

```
server.js          Enkel Node-server (statiske filer + API)
src/evaluate.js    Vurderingsmotoren: poengsum, pris, funn og tips
src/models.js      Modelldata: nypris og kjente svakheter
src/redflags.js    Røde flagg og positive tegn i annonseteksten
src/finn.js        Henting og tolking av én FINN-annonse
src/vegvesen.js    Oppslag på registreringsnummer
public/            Frontend (HTML, CSS, JS uten byggesteg)
test/              Tester (node --test)
```

## Neste steg

- Bedre prisdata, for eksempel en kilde med faktiske salgspriser
- Flere modeller og svakheter, gjerne fra en database i stedet for kode
- Eierhistorikk og heftelser (Brønnøysund løsøreregister) hvis det finnes tilgang
