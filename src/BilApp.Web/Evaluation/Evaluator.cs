using System.Globalization;
using System.Text.RegularExpressions;
using BilApp.Web.Sources;

namespace BilApp.Web.Evaluation;

/// <summary>
/// Lager hele rapporten for én bil. Alle tall regnes ut her med faste regler, slik at de kan
/// forklares og etterprøves. AI brukes ikke til tall.
/// </summary>
public static class Evaluator
{
    /// <summary>Standardisert årlig kjørelengde i første versjon.</summary>
    public const int NormalKmPerYear = 13_000;

    /// <summary>Vektingen fra prosjektplanen (v1.0). Må kvalitetssikres før lansering.</summary>
    public static readonly (string Key, string Label, int Weight)[] Weights =
    [
        ("pris", "Prisvurdering", 30),
        ("driftssikkerhet", "Driftssikkerhet", 25),
        ("verditap", "Forventet verditap", 20),
        ("historikk", "Kjøretøyhistorikk", 15),
        ("vedlikehold", "Vedlikeholdskostnader", 10),
    ];

    private static readonly Regex[] EquipmentBonus =
    [
        new("hengerfeste", RegexOptions.IgnoreCase), new(@"4x4|firehjul|awd|4motion|quattro|xdrive", RegexOptions.IgnoreCase),
        new("skinn", RegexOptions.IgnoreCase), new("panorama", RegexOptions.IgnoreCase),
        new(@"adaptiv cruise|\bacc\b", RegexOptions.IgnoreCase), new("varmepumpe", RegexOptions.IgnoreCase),
        new(@"ryggekamera|360", RegexOptions.IgnoreCase), new("navi", RegexOptions.IgnoreCase),
        new("vinterhjul|vinterdekk", RegexOptions.IgnoreCase),
    ];

    /// <summary>
    /// Andel av nypris som er igjen etter <paramref name="age"/> år (grov kurve: ~15 % første år,
    /// deretter ~9 % i året). Eldre elbiler faller litt raskere pga. batteri.
    /// </summary>
    public static double Retention(double age, bool isEv)
    {
        if (age <= 0) return 0.9;
        var r = 0.85 * Math.Pow(0.91, age - 1);
        if (isEv && age > 5) r *= Math.Pow(0.95, age - 5);
        return Math.Max(r, 0.06);
    }

    public static CarReport Evaluate(CarInput car, DateTime now) => Evaluate(car, now, ExternalChecks.None);

    public static CarReport Evaluate(CarInput car, DateTime now, ExternalChecks checks)
    {
        var year = Parsing.ToNumber(car.Year);
        var km = Parsing.ToNumber(car.Km);
        var price = Parsing.ToNumber(car.Price);
        var gearbox = Parsing.NormalizeGearbox(car.Gearbox);
        var modelInfo = ModelCatalog.Find(car.Make, car.Model);
        var fuel = Parsing.NormalizeFuel(car.Fuel);
        if (fuel.Length == 0 && modelInfo?.IsEv == true) fuel = "elektrisk";
        var isEv = fuel == "elektrisk" || modelInfo?.IsEv == true;

        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(car.Make)) missing.Add("merke");
        if (string.IsNullOrWhiteSpace(car.Model)) missing.Add("modell");
        if (year is null) missing.Add("årsmodell");
        if (km is null) missing.Add("kilometerstand");
        if (price is null or 0) missing.Add("pris");
        if (year is null || year < 1950 || year > now.Year + 1 || price is null or 0)
        {
            return new CarReport
            {
                Ok = false,
                CreatedAt = now,
                Missing = missing,
                Message = missing.Count > 0
                    ? $"Mangler {string.Join(", ", missing)}. Fyll inn feltene og prøv igjen."
                    : "Årsmodellen ser ikke riktig ut. Sjekk feltet og prøv igjen.",
            };
        }

        // Bruk bare Vegvesen-oppslaget hvis det gjelder bilen som står i skjemaet nå.
        var vehicle = car.Vehicle;
        if (vehicle is not null && !SamePlate(vehicle.Regnr, car.Regnr)) vehicle = null;

        var asking = price!.Value;
        var age = Math.Max(0, now.Year - year.Value + (now.Month >= 7 ? 0.5 : 0));
        int? kmPerYear = km is null ? null : (int)Math.Round(km.Value / Math.Max(age, 0.5));

        var quality = DataQualityFor(car, vehicle, isEv);
        var priceSection = PriceFor(car, modelInfo, age, km, gearbox, fuel, isEv, asking);
        var depreciation = DepreciationFor(priceSection, age, isEv, asking);
        var reliability = ReliabilityFor(modelInfo, year.Value, fuel, gearbox);
        var deadline = ParseDate(vehicle?.InspectionDeadline);
        var maintenance = Maintenance.Plan(fuel, gearbox, km, age, NormalKmPerYear,
            Parsing.ToNumber(car.LastServiceKm), Parsing.ToNumber(car.TimingBeltKm), deadline, now);
        var history = HistoryFor(car, vehicle, year.Value, fuel, gearbox, deadline, now, checks);
        var adText = AdTextAnalyzer.Analyze(car.Description);
        var (flags, _) = RedFlags.Find(car.Description);

        var summary = new CarSummary(
            car.Make!.Trim(), car.Model!.Trim(), year.Value, km, asking, fuel, gearbox,
            Evaluator.NormalizePlate(car.Regnr) is { Length: > 0 } p ? p : null,
            modelInfo is null ? null : $"{modelInfo.Make} {modelInfo.Model}", age, kmPerYear);

        var score = ScoreFor(summary, car, priceSection, depreciation, reliability, maintenance, history, flags, quality, modelInfo);
        var negotiation = NegotiationFor(summary, priceSection, reliability, maintenance, history, flags, car);

        return new CarReport
        {
            Ok = true,
            CreatedAt = now,
            Missing = missing,
            Car = summary,
            Quality = quality,
            Score = score,
            Price = priceSection,
            Depreciation = depreciation,
            Reliability = reliability,
            Maintenance = maintenance,
            History = history,
            AdText = adText,
            Negotiation = negotiation,
        };
    }

    // --- Datagrunnlag ----------------------------------------------------------

    private static DataQuality DataQualityFor(CarInput car, VehicleInfo? vehicle, bool isEv)
    {
        var fields = new List<FieldStatus>();
        void Add(string key, string label, bool required, string? value, bool fromRegistry = false) =>
            fields.Add(new(key, label, required,
                !string.IsNullOrWhiteSpace(value) ? "oppgitt" : fromRegistry ? "register" : "mangler"));

        Add("make", "Bilmerke", true, car.Make);
        Add("model", "Modell", true, car.Model);
        Add("year", "Årsmodell", true, car.Year);
        Add("km", "Kilometerstand", true, car.Km);
        Add("price", "Pris", true, car.Price);
        Add("fuel", "Drivstofftype", true, car.Fuel, vehicle?.Fuel is { Length: > 0 });
        Add("gearbox", "Girkasse", true, car.Gearbox, vehicle?.Gearbox is { Length: > 0 });
        Add("regnr", "Registreringsnummer", false, vehicle is null ? null : car.Regnr);
        Add("engineVariant", "Motorvariant", false, car.EngineVariant);
        Add("horsepower", "Hestekrefter", false, car.Horsepower);
        Add("drive", "Drivhjul", false, car.Drive);
        Add("trim", "Utstyrsnivå", false, car.Trim ?? car.Equipment);
        Add("serviceHistory", "Servicehistorikk", false, car.ServiceHistory);
        Add("previousDamage", "Tidligere skader", false, car.PreviousDamage);
        Add("warranty", "Garanti", false, car.Warranty);
        Add("importStatus", "Importstatus", false, car.ImportStatus, vehicle is not null);
        Add("sellerType", "Privatperson eller forhandler", false, car.SellerType);
        if (HasTractionBattery(car.Fuel, isEv)) Add("batteryHealth", "Batterihelse", false, car.BatteryHealth);
        Add("description", "Annonsetekst", false, car.Description);
        Add("comparables", "Priser på lignende biler", false, car.Comparables);

        // Obligatoriske felt teller halvparten, resten deles på de anbefalte.
        var required = fields.Where(f => f.Required).ToList();
        var optional = fields.Where(f => !f.Required).ToList();
        double Share(List<FieldStatus> list) => list.Count == 0 ? 1 : list.Count(f => f.Status != "mangler") / (double)list.Count;
        var percent = (int)Math.Round(50 * Share(required) + 50 * Share(optional));
        var level = percent >= 75 ? "høy" : percent >= 55 ? "middels" : "lav";

        var improvements = new List<string>();
        string Status(string key) => fields.FirstOrDefault(f => f.Key == key)?.Status ?? "mangler";
        if (Status("regnr") == "mangler")
            improvements.Add("Slå opp registreringsnummeret, så kontrollerer vi EU-kontroll, registreringsdato, import og tekniske data.");
        if (Status("comparables") == "mangler")
            improvements.Add("Lim inn prisene på 3–5 lignende biler. Det gjør prisanslaget mye sikrere.");
        if (Status("description") == "mangler")
            improvements.Add("Lim inn annonseteksten, så ser vi etter røde flagg og lager spørsmål til selger.");
        if (Status("serviceHistory") == "mangler")
            improvements.Add("Oppgi servicehistorikk og kilometerstand ved siste service, så blir vedlikeholdsplanen mer presis.");
        if (Status("engineVariant") == "mangler")
            improvements.Add("Oppgi motorvariant. Mange kjente feil gjelder bare enkelte motorer.");
        if (HasTractionBattery(car.Fuel, isEv) && Status("batteryHealth") == "mangler")
            improvements.Add("Be selger om batterirapport (SOH) og legg inn batterihelsen.");
        if (Status("previousDamage") == "mangler")
            improvements.Add("Spør om bilen har vært skadet, og legg inn svaret.");
        return new DataQuality(percent, level, fields, improvements);
    }

    // --- Pris --------------------------------------------------------------------

    private static PriceSection PriceFor(
        CarInput car, CarModel? modelInfo, double age, int? km, string gearbox, string fuel, bool isEv, int asking)
    {
        var brandPrice = ModelCatalog.NewPriceForBrand(car.Make);
        var newPrice = modelInfo?.NewPrice ?? brandPrice ?? ModelCatalog.DefaultNewPrice;
        var confidence = modelInfo is not null ? "middels" : brandPrice is not null ? "lav" : "svært lav";
        var modelValue = newPrice * Retention(age, isEv) * ModelCatalog.ResidualFactor(car.Make);
        var notes = new List<string>();

        var expectedKm = Math.Max(age, 0.5) * NormalKmPerYear;
        if (km is not null)
        {
            var diff = (km.Value - expectedKm) / 10_000;
            modelValue *= Math.Clamp(diff > 0 ? 1 - diff * 0.025 : 1 - diff * 0.02, 0.8, 1.15);
        }
        else
        {
            notes.Add("Kilometerstand mangler, så anslaget forutsetter normal kjørelengde.");
        }
        if (gearbox == "automat" && !isEv) modelValue *= 1.03;
        if (fuel == "diesel" && age < 12) modelValue *= 0.95;
        var equipmentText = $"{car.Equipment} {car.Trim} {car.Description}";
        var equipmentHits = EquipmentBonus.Count(re => re.IsMatch(equipmentText));
        modelValue *= 1 + Math.Min(equipmentHits, 5) * 0.01;

        // Tilstand og historikk som brukeren har oppgitt.
        switch (car.ServiceHistory?.Trim().ToLowerInvariant())
        {
            case "ingen": modelValue *= 0.92; notes.Add("Manglende servicehistorikk trekker anslaget ned ca. 8 %."); break;
            case "delvis": modelValue *= 0.97; notes.Add("Delvis servicehistorikk trekker anslaget ned ca. 3 %."); break;
        }
        if (IsYes(car.PreviousDamage))
        {
            modelValue *= 0.93;
            notes.Add("Tidligere skade trekker anslaget ned ca. 7 %.");
        }
        if (isEv && Parsing.ToNumber(car.BatteryHealth) is { } soh and > 0 and <= 100 && soh < 85)
        {
            modelValue *= 1 - (85 - soh) * 0.01;
            notes.Add($"Batterihelse på {soh} % trekker anslaget ned.");
        }

        var comparables = Parsing.ParseComparables(car.Comparables);
        double fairRaw = modelValue;
        var basis = $"Modellberegning: omtrentlig nypris {Fmt.Kr(newPrice)}, {Fmt.Dec(age)} år gammel, justert for kilometer, girkasse, drivstoff og utstyr.";
        if (comparables.Count >= 3)
        {
            var med = Median(comparables);
            fairRaw = 0.7 * med + 0.3 * modelValue;
            basis = $"Median av {comparables.Count} lignende biler du la inn ({Fmt.Kr(med)}), vektet 70 %, og modellberegning (30 %).";
            confidence = "god";
        }
        else if (comparables.Count > 0)
        {
            var med = Median(comparables);
            fairRaw = 0.5 * med + 0.5 * modelValue;
            basis = $"{comparables.Count} lignende bil(er) du la inn ({Fmt.Kr(med)}) og modellberegning, vektet likt.";
            if (confidence == "svært lav") confidence = "lav";
        }
        var market = Fmt.RoundTo(fairRaw, 1000);
        var spread = confidence switch { "god" => 0.06, "middels" => 0.09, "lav" => 0.13, _ => 0.18 };
        var low = Fmt.RoundTo(market * (1 - spread), 1000);
        var high = Fmt.RoundTo(market * (1 + spread), 1000);

        var diffKr = asking - market;
        var diffPct = Math.Round((double)diffKr / market * 100, 1);
        string conclusion;
        if (asking < low && diffPct < -25)
            conclusion = "Prisen er uvanlig lav. Det kan være et godt kjøp, men sjekk ekstra nøye for skjulte feil eller svindel.";
        else if (asking < low) conclusion = "Prisen er lavere enn normalt for en slik bil.";
        else if (asking > high) conclusion = "Prisen er høyere enn normalt for en slik bil. Det gir grunnlag for å forhandle.";
        else if (diffPct > 3) conclusion = "Prisen er innenfor normalen, men i øvre del.";
        else if (diffPct < -3) conclusion = "Prisen er innenfor normalen, i nedre del.";
        else conclusion = "Prisen er omtrent som forventet.";

        notes.Add("Anslaget gjelder annonsepris-nivå. Vi har ikke tilgang til faktiske salgspriser ennå, og de er ofte noe lavere.");
        if (confidence is "lav" or "svært lav")
            notes.Add("Vi har lite data om denne modellen. Legg inn priser på lignende biler for et sikrere anslag.");

        return new PriceSection(asking, market, low, high, diffKr, diffPct, confidence, basis, "annonsepris", conclusion, notes);
    }

    // --- Verditap ----------------------------------------------------------------

    private static DepreciationSection DepreciationFor(PriceSection price, double age, bool isEv, int asking)
    {
        var start = price.MarketValue;
        var baseSpread = price.Confidence switch { "god" => 0.04, "middels" => 0.06, "lav" => 0.09, _ => 0.12 };
        var points = new List<DepreciationPoint>();
        for (var t = 1; t <= 5; t++)
        {
            var value = start * Retention(age + t, isEv) / Retention(age, isEv);
            var spread = baseSpread + 0.025 * t;
            var v = Fmt.RoundTo(value, 1000);
            var loss = start - v;
            points.Add(new(t, v, Fmt.RoundTo(value * (1 - spread), 1000), Fmt.RoundTo(value * (1 + spread), 1000),
                loss, Math.Round((double)loss / start * 100, 1), (int)Math.Round(loss / (12.0 * t)), asking - v));
        }
        var explanation =
            $"Prognosen starter fra estimert markedsverdi ({Fmt.Kr(start)}) og følger en generell verditapskurve " +
            $"for {(isEv ? "elbiler" : "biler")} på bilens alder, med {Fmt.Km(NormalKmPerYear)} i året. " +
            "«Naturlig verditap» er hvor mye markedsverdien faller. «Tap ved kjøp til annonsepris» er forskjellen mellom det du betaler og forventet salgsverdi.";
        var uncertainty =
            "Usikkerheten øker for hvert år. Intervallet viser et rimelig utfallsrom, ikke en garanti. " +
            "Modellbytte, endringer i avgifter og elbilmarkedet kan gi store utslag.";
        return new DepreciationSection(start, asking, NormalKmPerYear, points, explanation, uncertainty);
    }

    // --- Kjente feil og styrker ----------------------------------------------

    private static ReliabilitySection ReliabilityFor(CarModel? modelInfo, int year, string fuel, string gearbox)
    {
        const string disclaimer =
            "En kjent svakhet ved modellen betyr ikke at akkurat denne bilen har feilen. Bruk punktene til å vite hva du skal sjekke og spørre om. " +
            "Punkter uten kilde er ikke kvalitetssikret ennå.";
        if (modelInfo is null) return new ReliabilitySection(false, null, [], [], disclaimer);

        var faults = new List<KnownFault>();
        foreach (var issue in modelInfo.Issues)
        {
            if (year < issue.FromYear || year > issue.ToYear) continue;
            if (issue.Fuel is not null && fuel.Length > 0 && !issue.Fuel.Contains(fuel)) continue;
            if (issue.Gearbox is not null && gearbox.Length > 0 && issue.Gearbox != gearbox) continue;
            var title = issue.Text.Contains(':') ? issue.Text.Split(':')[0] : issue.Text.Split(". ")[0].TrimEnd('.');
            var questions = issue.SellerQuestions.Length > 0
                ? issue.SellerQuestions.ToList()
                : [$"Er dette sjekket eller utbedret ({title.ToLowerInvariant()}), og finnes det dokumentasjon?"];
            faults.Add(new KnownFault(
                title, issue.Text, issue.Severity switch { 3 => "høy", 2 => "middels", _ => "lav" },
                issue.Occurrence, issue.TypicalKm, issue.RepairCost,
                [.. issue.Symptoms], [.. issue.WhatToCheck], questions, [.. issue.Sources], issue.Verified));
        }
        var strengths = modelInfo.Strengths.Select(s => new KnownStrength(s.Title, s.Description, [.. s.Sources], s.Verified)).ToList();
        return new ReliabilitySection(true, $"{modelInfo.Make} {modelInfo.Model}", faults, strengths, disclaimer);
    }

    // --- Historikk ---------------------------------------------------------------

    private static HistorySection HistoryFor(
        CarInput car, VehicleInfo? vehicle, int year, string fuel, string gearbox, DateTime? deadline, DateTime now, ExternalChecks checks)
    {
        const string svv = "Statens vegvesen";
        var list = new List<HistoryCheck>();
        var discrepancies = new List<Discrepancy>();
        HistoryCheck NotChecked(string key, string label, string note) => new(key, label, "ikke_kontrollert", null, svv, note);
        var lookupNote = string.IsNullOrWhiteSpace(car.Regnr)
            ? "Ikke kontrollert. Legg inn registreringsnummeret og slå det opp."
            : "Ikke kontrollert. Slå opp registreringsnummeret hos Statens vegvesen.";

        if (vehicle is null)
        {
            list.Add(NotChecked("eu", "Sist godkjent EU-kontroll", lookupNote));
            list.Add(NotChecked("eu-frist", "Neste kontrollfrist", lookupNote));
            list.Add(NotChecked("forstegang", "Førstegangsregistrering", lookupNote));
            list.Add(NotChecked("import", "Importstatus", lookupNote));
            list.Add(NotChecked("teknisk", "Tekniske kjøretøyopplysninger", lookupNote));
        }
        else
        {
            list.Add(new("eu", "Sist godkjent EU-kontroll", vehicle.LastApproved is null ? "ikke_kontrollert" : "ok",
                vehicle.LastApproved, svv, vehicle.LastApproved is null ? "Ingen dato i registeret." : null));
            if (deadline is { } d)
            {
                var days = (d.Date - now.Date).Days;
                var (status, note) = days < 0
                    ? ("avvik", $"Fristen gikk ut for {-days} dager siden. Bilen kan ikke brukes før den er godkjent.")
                    : days < 90 ? ("advarsel", $"Fristen er om {days} dager. Avtal hvem som tar kontrollen før salget.")
                    : ("ok", (string?)null);
                list.Add(new("eu-frist", "Neste kontrollfrist", status, vehicle.InspectionDeadline, svv, note));
            }
            else
            {
                list.Add(new("eu-frist", "Neste kontrollfrist", "ikke_kontrollert", null, svv, "Ingen frist i registeret."));
            }
            list.Add(new("forstegang", "Førstegangsregistrering", "ok",
                vehicle.FirstRegistered ?? vehicle.FirstRegisteredNorway, svv,
                vehicle.FirstRegisteredNorway is { } n && n != vehicle.FirstRegistered ? $"Registrert i Norge {n}." : null));
            list.Add(new("import", "Importstatus", vehicle.Imported ? "advarsel" : "ok",
                vehicle.Imported ? "Bruktimportert" : "Ikke registrert som bruktimport", svv,
                vehicle.Imported ? "Historikk fra utlandet er ikke kontrollert. Be om dokumentasjon." : null));
            list.Add(new("teknisk", "Tekniske kjøretøyopplysninger", "ok",
                string.Join(", ", new[] { vehicle.Make, vehicle.Model, vehicle.Fuel, vehicle.Gearbox }.Where(s => !string.IsNullOrWhiteSpace(s))),
                svv, vehicle.RegistrationStatus is { Length: > 0 } rs ? $"Registreringsstatus: {rs}." : null));

            // Avvik mellom annonsen og registeret.
            // Registeret gir første registreringsår, ikke årsmodell. Sen registrering (lager, import) er vanlig,
            // så bare en bil som er registrert mer enn ett år FØR oppgitt årsmodell, er et alvorlig avvik.
            if (vehicle.Year is { } regYear && year - regYear > 1)
                discrepancies.Add(new("Årsmodell", year.ToString(CultureInfo.InvariantCulture), $"første gang registrert {regYear}", true));
            else if (vehicle.Year is { } lateYear && lateYear - year > 1)
                discrepancies.Add(new("Årsmodell", year.ToString(CultureInfo.InvariantCulture), $"første gang registrert {lateYear} (kan være sen registrering)", false));
            var carMake = ModelCatalog.NormalizeMake(car.Make);
            if (!string.IsNullOrWhiteSpace(vehicle.Make) && carMake.Length >= 3 &&
                !vehicle.Make.ToLowerInvariant().Contains(carMake[..3]))
                discrepancies.Add(new("Merke", car.Make ?? "", vehicle.Make, true));
            var regFuel = Parsing.NormalizeFuel(vehicle.Fuel);
            if (regFuel.Length > 0 && fuel.Length > 0 && regFuel != fuel && !(regFuel == "hybrid" || fuel == "hybrid"))
                discrepancies.Add(new("Drivstoff", fuel, vehicle.Fuel ?? "", false));
            var regGear = Parsing.NormalizeGearbox(vehicle.Gearbox);
            if (regGear is "automat" or "manuell" && gearbox.Length > 0 && regGear != gearbox)
                discrepancies.Add(new("Girkasse", gearbox, vehicle.Gearbox ?? "", false));
            if (car.ImportStatus?.Trim().ToLowerInvariant() == "norsk" && vehicle.Imported)
                discrepancies.Add(new("Importstatus", "Norsk bil", "Bruktimportert", true));
            if (vehicle.RegistrationStatus is { } reg && reg.Contains("avregistrert", StringComparison.OrdinalIgnoreCase))
                discrepancies.Add(new("Registreringsstatus", "Til salgs", reg, true));
        }

        var odo = checks.Odometer;
        list.Add(odo is null
            ? new("km", "Kilometerhistorikk", "ikke_kontrollert", null, "Ingen kilde ennå",
                "Ikke kontrollert. Vi har ennå ikke tilgang til kilometeravlesninger. Be selger om EU-kontrollrapportene.")
            : new("km", "Kilometerhistorikk", odo.Status, odo.Value, odo.Source, odo.Note, odo.CheckedAt));

        var lien = checks.Liens;
        var liens = lien is null
            ? new HistoryCheck("heftelser", "Registrerte heftelser", "ikke_kontrollert", null, "Brønnøysundregistrene",
                "Ikke kontrollert. Sjekk selv i Løsøreregisteret (brreg.no) før du betaler. Heftelser følger bilen ved salg.")
            : new HistoryCheck("heftelser", "Registrerte heftelser", lien.Status, lien.Value, lien.Source,
                lien.Checked ? $"{lien.Note} Et registrert pantebeløp er ikke bekreftet gjenværende gjeld.".Trim() : lien.Note, lien.CheckedAt);

        return new HistorySection(list, discrepancies, liens);
    }

    // --- Poengsum ----------------------------------------------------------------

    private static ScoreSummary ScoreFor(
        CarSummary car, CarInput input, PriceSection price, DepreciationSection dep, ReliabilitySection rel,
        MaintenanceSection maint, HistorySection history, List<RedFlag> flags, DataQuality quality, CarModel? modelInfo)
    {
        var categories = new List<CategoryScore>();

        // Pris: 6 når prisen er lik anslaget, +2 per 10 % under, −2 per 10 % over.
        var d = -price.DiffPercent / 100;
        var priceScore = Clamp(6 + 20 * d);
        categories.Add(Cat("pris", priceScore, price.DiffPercent switch
        {
            > 0 => $"Prisen er {Fmt.Dec(price.DiffPercent)} % over estimert markedsverdi.",
            < 0 => $"Prisen er {Fmt.Dec(-price.DiffPercent)} % under estimert markedsverdi.",
            _ => "Prisen er lik estimert markedsverdi.",
        } + $" 6 av 10 betyr riktig pris; hver 10 % under gir 2 poeng mer, hver 10 % over 2 poeng mindre. Sikkerhet: {price.Confidence}."));

        // Driftssikkerhet: kjente svakheter, tekniske røde flagg og slitasje.
        var technical = flags.Where(f => f.Category == "teknisk").ToList();
        double? relScore = null;
        var relParts = new List<string>();
        if (rel.HasModelData || technical.Count > 0 || car.Km is not null)
        {
            var s = 8.0;
            foreach (var f in rel.Faults)
                s -= f.Severity switch { "høy" => 1.5, "middels" => 0.75, _ => 0.25 };
            if (rel.HasModelData) relParts.Add(rel.Faults.Count == 0
                ? "Ingen kjente svakheter i vår database for denne årsmodellen."
                : $"{rel.Faults.Count} kjent(e) svakhet(er) for modellen trekker ned.");
            else relParts.Add("Vi har ikke data om kjente svakheter for modellen, så denne delen bygger på kilometer og annonsen.");
            if (technical.Count > 0)
            {
                s -= Math.Min(technical.Sum(f => f.Weight), 3);
                relParts.Add($"Annonsen nevner {technical.Count} mulig(e) teknisk(e) problem(er).");
            }
            if (car.Km is { } k)
            {
                if (k > 250_000) { s -= 2; relParts.Add("Svært høy kilometerstand gir mer slitasje."); }
                else if (k > 180_000) { s -= 1; relParts.Add("Høy kilometerstand gir mer slitasje."); }
            }
            if (car.KmPerYear is > 25_000) { s -= 0.5; relParts.Add("Svært mye kjørt per år."); }
            if (HasTractionBattery(car.Fuel, car.Fuel == "elektrisk") && Parsing.ToNumber(input.BatteryHealth) is { } soh and > 0 and <= 100)
            {
                if (soh < 80) { s -= 1.5; relParts.Add($"Batterihelse {soh} % er lav."); }
                else if (soh >= 90) { s += 0.5; relParts.Add($"Batterihelse {soh} % er god."); }
            }
            relScore = Clamp(s);
        }
        categories.Add(Cat("driftssikkerhet", relScore, relScore is null
            ? "Ikke vurdert: mangler data om modellen og kilometerstand."
            : string.Join(" ", relParts)));

        // Verditap: årlig verditap de neste tre årene. 4 % i året gir 10, hver prosent mer trekker 0,6.
        var three = dep.Points.First(p => p.Years == 3);
        var annual = 1 - Math.Pow((double)three.Value / dep.StartValue, 1 / 3.0);
        var depScore = Clamp(10 - (annual * 100 - 4) * 0.6);
        categories.Add(Cat("verditap", depScore,
            $"Forventet verditap er ca. {Fmt.Dec(annual * 100)} % i året de neste tre årene ({Fmt.Kr(dep.StartValue - three.Value)} totalt)."));

        // Historikk: offentlige opplysninger og det brukeren har oppgitt.
        double? histScore = null;
        var histParts = new List<string>();
        var service = input.ServiceHistory?.Trim().ToLowerInvariant();
        var hasRegistry = history.Checks.Any(c => c.Key == "teknisk" && c.Status != "ikke_kontrollert");
        var historyFlags = flags.Where(f => f.Category == "historikk").ToList();
        if (hasRegistry || service is "full" or "delvis" or "ingen" || !string.IsNullOrWhiteSpace(input.PreviousDamage) || historyFlags.Count > 0)
        {
            var s = 7.5;
            if (hasRegistry)
            {
                var eu = history.Checks.First(c => c.Key == "eu-frist");
                if (eu.Status == "avvik") { s -= 3; histParts.Add("EU-kontrollen har gått ut."); }
                else if (eu.Status == "advarsel") { s -= 1; histParts.Add("EU-kontroll forfaller snart."); }
                else if (eu.Status == "ok") histParts.Add("EU-kontrollen er i orden.");
                if (history.Checks.First(c => c.Key == "import").Status == "advarsel") { s -= 1; histParts.Add("Bruktimport gir mer usikker historikk."); }
                foreach (var disc in history.Discrepancies)
                {
                    s -= disc.Serious ? 3 : 1;
                    histParts.Add($"{disc.Field} i annonsen stemmer ikke med registeret.");
                }
            }
            switch (service)
            {
                case "full": s += 1.5; histParts.Add("Full servicehistorikk (oppgitt)."); break;
                case "delvis": s -= 0.5; histParts.Add("Delvis servicehistorikk."); break;
                case "ingen": s -= 2; histParts.Add("Ingen servicehistorikk."); break;
            }
            if (IsYes(input.PreviousDamage)) { s -= 1.5; histParts.Add("Bilen har hatt skade."); }
            else if (IsNo(input.PreviousDamage)) { s += 0.5; histParts.Add("Oppgitt uten tidligere skader."); }
            if (historyFlags.Count > 0)
            {
                s -= Math.Min(historyFlags.Sum(f => f.Weight), 2.5);
                histParts.Add("Annonsen nevner forhold ved historikken som trekker ned.");
            }
            histScore = Clamp(s);
        }
        categories.Add(Cat("historikk", histScore, histScore is null
            ? "Ikke vurdert: slå opp registreringsnummeret eller oppgi servicehistorikk og skader."
            : string.Join(" ", histParts) + " Heftelser påvirker ikke poengsummen, men vises som egen advarsel."));

        // Vedlikehold: planlagte kostnader neste 24 måneder i forhold til bilens verdi.
        var cost24 = (maint.Total24[0] + maint.Total24[1]) / 2.0;
        var ratio = cost24 / Math.Max(price.MarketValue, 10_000);
        var maintScore = Clamp(9.5 - ratio * 35);
        categories.Add(Cat("vedlikehold", maintScore,
            $"Planlagt vedlikehold de neste 24 månedene: ca. {Fmt.Kr(maint.Total24[0])}–{Fmt.Kr(maint.Total24[1])}, " +
            $"{Fmt.Dec(ratio * 100)} % av bilens verdi. Generelle intervaller, ikke modellspesifikke."));

        // Samlet: vektet snitt av kategoriene vi har grunnlag for.
        var withData = categories.Where(c => c.Score is not null).ToList();
        var total = withData.Sum(c => c.Score!.Value * c.Weight) / withData.Sum(c => c.Weight);

        // Alvorlige og dokumenterte avvik kan overstyre en ellers god vurdering.
        var overrides = new List<ScoreOverride>();
        foreach (var disc in history.Discrepancies.Where(x => x.Serious))
            overrides.Add(new($"{disc.Field} i annonsen ({disc.InAd}) stemmer ikke med Statens vegvesen ({disc.InRegistry}).", 4.9));
        if (history.Checks.Any(c => c.Key == "eu-frist" && c.Status == "avvik"))
            overrides.Add(new("EU-kontrollen har gått ut. Bilen kan ikke kjøres lovlig før den er godkjent.", 6.9));
        if (flags.Any(f => f.Category == "svindel"))
            overrides.Add(new("Annonsen har betalingsvilkår som ofte brukes ved svindel.", 2.9));
        foreach (var o in overrides) total = Math.Min(total, o.Cap);
        total = Math.Round(Math.Clamp(total, 1, 10), 1);

        // Påliteligheten: datagrunnlag, prisanslag og modelldata. Påvirker ikke karakteren.
        var points = quality.Percent / 25.0
            + price.Confidence switch { "god" => 2, "middels" => 1, _ => 0 }
            + (modelInfo is not null ? 1 : 0)
            + (withData.Count == categories.Count ? 1 : 0);
        var reliability = points >= 6 ? "høy" : points >= 3.5 ? "middels" : "lav";
        var reasons = new List<string> { $"datagrunnlaget er {quality.Percent} % komplett", $"prisanslaget har {price.Confidence} sikkerhet" };
        if (modelInfo is null) reasons.Add("vi mangler modelldata");
        var skipped = categories.Where(c => c.Score is null).Select(c => c.Label.ToLowerInvariant()).ToList();
        if (skipped.Count > 0) reasons.Add($"{string.Join(" og ", skipped)} kunne ikke vurderes");

        var explanation =
            $"Poengsummen er et vektet snitt av {withData.Count} kategorier. " +
            (skipped.Count > 0 ? "Kategorier uten grunnlag er holdt utenfor, så manglende opplysninger senker påliteligheten, ikke karakteren. " : "") +
            (overrides.Count > 0 ? "Alvorlige forhold har satt et tak på poengsummen. " : "") +
            "Vektingen er foreløpig og blir kvalitetssikret før lansering.";

        return new ScoreSummary(total, Verdict(total), reliability, $"Pålitelighet {reliability}: {string.Join(", ", reasons)}.",
            categories, overrides, explanation);
    }

    private static CategoryScore Cat(string key, double? score, string explanation)
    {
        var (_, label, weight) = Weights.First(w => w.Key == key);
        return new CategoryScore(key, label, weight, score is null ? null : Math.Round(score.Value, 1), explanation);
    }

    private static double Clamp(double s) => Math.Clamp(s, 1, 10);

    /// <summary>Karakterskalaen fra prosjektplanen.</summary>
    public static string Verdict(double score) => score switch
    {
        >= 9 => "Svært godt kjøp",
        >= 7 => "Godt kjøp",
        >= 5 => "Middels kjøp",
        >= 3 => "Risikabelt kjøp",
        _ => "Kjøp frarådes",
    };

    // --- Forhandling -------------------------------------------------------------

    private static NegotiationSection NegotiationFor(
        CarSummary car, PriceSection price, ReliabilitySection rel, MaintenanceSection maint,
        HistorySection history, List<RedFlag> flags, CarInput input)
    {
        var args = new List<string>();
        if (price.DiffKr > 0)
            args.Add($"Prisen er {Fmt.Kr(price.DiffKr)} ({Fmt.Dec(price.DiffPercent)} %) over vårt anslag for markedsverdi ({Fmt.Kr(price.MarketValue)}).");
        if (car.KmPerYear is > 19_000)
            args.Add($"Bilen har gått ca. {Fmt.Km(car.KmPerYear.Value)} i året, mer enn normalt ({Fmt.Km(NormalKmPerYear)}).");
        if (input.ServiceHistory?.Trim().ToLowerInvariant() is "ingen" or "delvis")
            args.Add("Servicehistorikken er ikke komplett, så du tar en større risiko.");
        foreach (var f in flags.Where(f => f.Category != "svindel").Take(3))
            args.Add($"Annonsen sier «{f.Match}». {f.Text}");
        foreach (var f in rel.Faults.Where(f => f.Severity != "lav").Take(2))
            args.Add($"Kjent svakhet for modellen: {f.Title}. Be om dokumentasjon på at det er sjekket.");
        var due = maint.Next12Months.Where(i => i.Status == "forfaller" && i.DueInMonths is <= 6).ToList();
        foreach (var i in due.Take(2))
            args.Add($"{i.Title} forfaller snart (ca. {Fmt.Kr(i.CostLow)}–{Fmt.Kr(i.CostHigh)}).");
        var eu = history.Checks.FirstOrDefault(c => c.Key == "eu-frist");
        if (eu?.Status is "avvik" or "advarsel")
            args.Add("EU-kontrollen er utløpt eller forfaller snart. Be selger ta den, eller trekk fra forventede kostnader.");
        if (args.Count == 0)
            args.Add("Prisen ser rimelig ut. Et lite prisavslag er likevel vanlig, særlig hvis du kan betale raskt.");

        // Anbefalingene tar utgangspunkt i det laveste av annonsepris og markedsverdi.
        var basis = Math.Min(car.Price, price.MarketValue);
        // Avrunding skal aldri gi en anbefaling over annonseprisen.
        var target = Math.Min(basis, Fmt.RoundTo(car.Price <= price.MarketValue ? basis * 0.98 : basis, 1000));
        var maxBasis = Math.Min(car.Price, price.High);
        var max = Math.Max(target, Math.Min(maxBasis, Fmt.RoundTo(maxBasis, 1000)));
        var start = Math.Min(target, Fmt.RoundTo(target * 0.92, 1000));
        var saving = Math.Max(0, car.Price - target);

        return new NegotiationSection(start, target, max, saving, args, SellerMessage(car, start, args));
    }

    /// <summary>Et nøkternt utkast som brukeren redigerer selv. Ingenting sendes automatisk.</summary>
    public static string SellerMessage(CarSummary car, int offer, List<string> args)
    {
        var reasons = args.Take(3).Select(a => $"- {a}");
        return $"""
            Hei!

            Jeg er interessert i {car.Make} {car.Model} ({car.Year}) som du har til salgs for {Fmt.Kr(car.Price)}.

            Før jeg bestemmer meg, har jeg noen punkter jeg har sett på:
            {string.Join("\n", reasons)}

            Ut fra dette kan jeg tilby {Fmt.Kr(offer)}. Jeg kommer gjerne og ser på bilen og tar en prøvetur.

            Vennlig hilsen
            """;
    }

    // --- Hjelpere ------------------------------------------------------------------

    public static string NormalizePlate(string? plate) =>
        new string((plate ?? "").Where(c => !char.IsWhiteSpace(c) && c != '-').ToArray()).ToUpperInvariant();

    private static bool SamePlate(string? a, string? b) =>
        NormalizePlate(a).Length > 0 && NormalizePlate(a) == NormalizePlate(b);

    /// <summary>Elbiler og hybrider har drivbatteri der batterihelse (SOH) betyr noe.</summary>
    private static bool HasTractionBattery(string? fuel, bool isEv) => isEv || Parsing.NormalizeFuel(fuel) == "hybrid";

    private static bool IsYes(string? s) => s?.Trim().ToLowerInvariant() is "ja" or "yes" or "true";
    private static bool IsNo(string? s) => s?.Trim().ToLowerInvariant() is "nei" or "no" or "false";

    private static DateTime? ParseDate(string? s) =>
        DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;

    private static double Median(List<int> values)
    {
        var s = values.Order().ToList();
        var mid = s.Count / 2;
        return s.Count % 2 == 1 ? s[mid] : (s[mid - 1] + s[mid]) / 2.0;
    }
}
