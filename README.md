# BilApp (arbeidsnavn)

Prototype av en nettside som vurderer om en bruktbil er et godt kjøp.

Lim inn en FINN-lenke eller skriv inn bilen selv. Sju felt er obligatoriske (merke, modell, år, km, pris,
drivstoff, girkasse); resten gjør vurderingen sikrere. Rapporten (`Evaluation/Evaluator.cs`, vist av `wwwroot/report.js`) har:

- **Poengsum 1–10** etter vektingen i prosjektplanen (pris 30, driftssikkerhet 25, verditap 20, historikk 15,
  vedlikehold 10), med begrunnelse per kategori. Kategorier uten grunnlag holdes utenfor og senker
  *påliteligheten*, ikke karakteren. Alvorlige avvik (feil årsmodell/merke mot registeret, utløpt EU-kontroll,
  svindelvilkår) setter tak på poengsummen.
- **Prisvurdering**: annonsepris, estimert markedsverdi, normalt intervall, avvik i kr og %, sikkerhet og konklusjon.
  Anslaget gjelder annonsepris-nivå; vi har ikke faktiske salgspriser.
- **Verditap 1–5 år** med usikkerhetsintervall, månedlig tap og tap ved kjøp til annonsepris (13 000 km/år).
- **Kjente feil og styrker** fra `ModelCatalog.cs`. Felt som forekomst, kostnad og kilder vises som
  «ikke dokumentert» til de er kvalitetssikret. Vi gjetter ikke.
- **Vedlikehold 12 og 24 måneder** (`Evaluation/Maintenance.cs`): generelle intervaller og prisanslag, merket som det.
- **Historikk**: EU-kontroll, frist, førstegangsregistrering, import og tekniske data fra Vegvesen, avvik mot annonsen.
  Heftelser og kilometerhistorikk ligger bak grensesnittene `ILienRegistry` og `IOdometerHistory`
  og vises som «ikke kontrollert» til vi har tilgang.
- **Annonsetekst**: røde flagg, uklare formuleringer, påstander som bør dokumenteres og tema som mangler,
  med sitat og spørsmål til selger.
- **Forhandling**: startbud, anbefalt kjøpspris, makspris, besparelse, argumenter, budkalkulator og en
  redigerbar melding til selger. Ingenting sendes automatisk.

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
| `/eksempelrapport` | Gratis eksempelrapport for en fiktiv bil, regnet ut med den ekte modellen. |
| `/betaling` | Betalingssteg (vises når gratisvurderingene er brukt opp og `Billing:Enforce=true`). |
| `/sporsmal`, `/kontakt` | Spørsmål og svar, kontakt (kontaktadresse mangler). |
| `/personvern`, `/vilkar` | Utkast til personvernerklæring og brukervilkår. Må kvalitetssikres juridisk. |

Innlogging bruker ASP.NET Core Identity med informasjonskapsel (cookie). Brukerne lagres i SQLite,
i `data/bilapp.db` (i Docker: volumet `bilapp-data`). Databasen opprettes automatisk ved oppstart.
API-ene for vurdering, FINN og Vegvesen krever innlogging.

## Kontoer, rapporter og betaling

| Adresse | Innhold |
| --- | --- |
| `/mine-rapporter` | Alle vurderinger lagres automatisk og kan åpnes, skrives ut som PDF eller slettes. |
| `/rapport?id=…` | Én lagret rapport. «Last ned som PDF» bruker nettleserens utskrift med egen utskriftsstil. |
| `/konto` | Bruk denne måneden, bytte passord og sletting av konto (sletter også alle rapporter). |
| `/glemt-passord`, `/nytt-passord` | Tilbakestilling av passord. |

- **E-post** er ikke satt opp. Lenker for nytt passord skrives til loggen (`LoggingEmailSender`). Sett `Email:Enabled=true` når en ekte avsender er på plass.
- Glemt passord krever bekreftet e-post (Identity-regel). Uten e-posttjeneste kan bare innloggede brukere bytte passord (`/konto`). I utvikling logges bekreftelses- og tilbakestillingslenker; i produksjon logges de aldri.
- Bare innlogging med informasjonskapsel er tillatt. Bearer-tokens fra Identity er slått av fordi de ikke kan trekkes tilbake.
- **Google-innlogging** slås på når `Authentication:Google:ClientId` og `ClientSecret` er satt. Uten dem vises ikke knappen.
- **Betaling** ligger bak `IPaymentProvider`. Standard er `NotConfiguredPaymentProvider`, som aldri tar betalt.
  Bruken telles (`Billing:FreeReportsPerMonth`, standard 3), men stoppes bare når `Billing:Enforce=true`.
- Nye tabeller lages ved oppstart i `AppDbContext.EnsureSchema()`. Bytt til EF-migreringer før lansering.

## AI

AI ligger bak `IAiService` (`Ai/`). OpenAI brukes når `OPENAI_API_KEY` er satt; ellers er AI av og alt annet virker.
AI regner aldri ut tall: pris, verditap, poeng og kostnader kommer fra `Evaluator`. AI brukes til

- å finne ordrette sitater i annonseteksten (sitater som ikke står i teksten, avvises),
- å forklare en lagret rapport i vanlig språk (`/api/ai/explain`),
- å gjøre meldingen til selger mer naturlig (`/api/ai/seller-message`).

`NumberGuard` forkaster svar som inneholder tall som ikke finnes i grunnlaget AI fikk. Modell velges med `OpenAI:Model`.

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
