# BilApp (arbeidsnavn)

Prototype av en nettside som vurderer om en bruktbil er et godt kjøp.

Lim inn en FINN-lenke eller skriv inn bilen selv (merke, modell, år, km, pris, drivstoff, girkasse, utstyr). Appen gir:

- **Poengsum fra 1 til 10** og en kort konklusjon
- **Anslag på riktig pris**, med et intervall og hvor sikkert anslaget er
- **Funn**: pris mot anslag, km per år, forventet verditap, EU-kontroll
- **Kjente svakheter** for modellen og årsmodellen
- **Røde flagg** i annonseteksten, som «selges som den står» eller manglende servicehistorikk
- **Tips til forhandlingen**, med forslag til startbud og smertegrense

## Kom i gang

### Med Docker (enklest)

Krever [Docker Desktop](https://www.docker.com/products/docker-desktop/).

```bash
cp .env.example .env   # valgfritt: legg inn VEGVESEN_API_KEY
docker compose up --build
```

Åpne http://localhost:8080.

### Med .NET

Krever [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
dotnet run --project src/BilApp.Web     # http://localhost:5000
dotnet test
```

API-nøkkelen til Vegvesenet settes som miljøvariabel `VEGVESEN_API_KEY`, eller med
`dotnet user-secrets set "Vegvesen:ApiKey" "<nøkkel>" --project src/BilApp.Web`.

## Sider og innlogging

| Adresse | Innhold |
| --- | --- |
| `/` | Forside som forklarer appen |
| `/priser` | Prisside (mal, prisene er foreløpige) |
| `/logg-inn` | Logg inn eller opprett konto |
| `/vurder` | Selve vurderingen. Krever innlogging. |

Innlogging bruker ASP.NET Core Identity med informasjonskapsel (cookie). Brukerne lagres i SQLite,
i `data/bilapp.db` (i Docker: volumet `bilapp-data`). Databasen opprettes automatisk ved oppstart.
API-ene for vurdering, FINN og Vegvesen krever innlogging.

## Datakilder og begrensninger

| Kilde | Status |
| --- | --- |
| **FINN.no** | Har ikke åpent API, og vilkårene begrenser automatisert innhenting. Appen henter bare den ene annonsen brukeren limer inn, én gang, og brukeren må sjekke og rette feltene. Ingen søk eller lagring. Appen følger bare videresendinger innenfor finn.no. FINN kan endre siden sin når som helst, så hentingen kan slutte å virke. |
| **Statens vegvesen** | Åpent API for tekniske kjøretøyopplysninger (EU-kontrollfrist, første registrering, merke, modell). Krever gratis API-nøkkel fra vegvesen.no. **Eierhistorikk** finnes ikke i det åpne API-et; det krever et eget API og avtale med Vegvesenet. |
| **Markedspris** | Ingen åpen kilde. Appen bruker en grov verditapsmodell (omtrentlig nypris, alder, km, merke, utstyr). Limer brukeren inn priser på lignende biler, vektes de tyngst. |
| **Kjente svakheter** | Liten håndlaget liste over ca. 30 vanlige modeller i `ModelCatalog.cs`. Generelle ting å sjekke, ikke fasit. |

## Struktur

```
src/BilApp.Web/                 ASP.NET Core (minimal API) + statisk frontend
  Program.cs                    Oppsett, innlogging, sider og API-endepunkter
  Auth/AppDbContext.cs          Brukerdatabase (Identity + SQLite)
  Evaluation/Evaluator.cs       Vurderingsmotoren: poengsum, pris, funn og tips
  Evaluation/ModelCatalog.cs    Modelldata: nypris og kjente svakheter
  Evaluation/RedFlags.cs        Røde flagg og positive tegn i annonseteksten
  Evaluation/Parsing.cs         Norske tallformater, drivstoff og girkasse
  Sources/FinnClient.cs         Henting av én FINN-annonse
  Sources/FinnListing.cs        Tolking av FINN-HTML
  Sources/VegvesenClient.cs     Oppslag på registreringsnummer
  wwwroot/                      Frontend (HTML, CSS, JS uten byggesteg), manifest og service worker
tests/BilApp.Tests/             xUnit-tester
Dockerfile, docker-compose.yml  Container
```

## Neste steg

- Bedre prisdata, for eksempel en kilde med faktiske salgspriser
- Flere modeller og svakheter, gjerne i en database i stedet for kode
- Eierhistorikk og heftelser (Brønnøysund løsøreregister) hvis det finnes tilgang
- «Legg til på hjemskjerm» (PWA), og senere app

## Annonseanalyse

På /vurder kan du sjekke annonseteksten lokalt med nøkkelord. Denne sjekken gjør ingen nettverkskall.
For valgfri AI-sjekk setter du OPENAI_API_KEY i servermiljøet eller i lokal .env ved Docker Compose.
Modellen kan overstyres med OpenAI__Model på serveren. Start tjenesten på nytt etter endringer.
Bare knappen for AI-sjekk sender teksten til OpenAI. Fjern personopplysninger før bruk.
AI velger sitater fra teksten. Spørsmål til selger er faste og resultatet påvirker ikke pris eller poengsum.
Bruk en separat testkonto og sett kostnadsgrenser før du åpner for eksterne brukere.
Automatisk FINN-import er av som standard (Finn__Enabled).
