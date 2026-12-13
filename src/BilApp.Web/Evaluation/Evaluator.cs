using System.Globalization;
using System.Text.RegularExpressions;

namespace BilApp.Web.Evaluation;

/// <summary>Det brukeren sender inn. Alle felt er tekst, så vi tåler norske tallformater.</summary>
public sealed record CarInput
{
    public string? Make { get; init; }
    public string? Model { get; init; }
    public string? Year { get; init; }
    public string? Km { get; init; }
    public string? Price { get; init; }
    public string? Fuel { get; init; }
    public string? Gearbox { get; init; }
    public string? Regnr { get; init; }
    public string? Equipment { get; init; }
    public string? Description { get; init; }
    public string? Comparables { get; init; }
    public VehicleInfo? Vehicle { get; init; }
}

/// <summary>Utvalg av data fra Statens vegvesen.</summary>
public sealed record VehicleInfo
{
    public string? Regnr { get; init; }
    public string? Make { get; init; }
    public string? Model { get; init; }
    public int? Year { get; init; }
    public string? Fuel { get; init; }
    public string? Gearbox { get; init; }
    public string? FirstRegisteredNorway { get; init; }
    public string? FirstRegistered { get; init; }
    public bool Imported { get; init; }
    public string? InspectionDeadline { get; init; }
    public string? LastApproved { get; init; }
    public string? RegistrationStatus { get; init; }
}

public sealed record Finding(string Type, string Area, string Text);
public sealed record WeakPoint(int Severity, string Text);
public sealed record FlagResult(string Text, string Match, double Weight);

public sealed record EvaluationResult
{
    public bool Ok { get; init; }
    public string? Message { get; init; }
    public List<string> Missing { get; init; } = [];
    public int Score { get; init; }
    public string Verdict { get; init; } = "";
    public int Price { get; init; }
    public int FairPrice { get; init; }
    public int[] FairPriceRange { get; init; } = [];
    public string PriceBasis { get; init; } = "";
    public string Confidence { get; init; } = "";
    public int? KmPerYear { get; init; }
    public string? Model { get; init; }
    public List<Finding> Findings { get; init; } = [];
    public List<WeakPoint> WeakPoints { get; init; } = [];
    public List<FlagResult> RedFlags { get; init; } = [];
    public List<string> Tips { get; init; } = [];
}

public static class Evaluator
{
    public const int NormalKmPerYear = 13_000;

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

    public static EvaluationResult Evaluate(CarInput car, DateTime now)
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
        if (year is null || price is null or 0)
        {
            return new EvaluationResult
            {
                Ok = false,
                Missing = missing,
                Message = $"Mangler {string.Join(", ", missing)}. Fyll inn feltene og prøv igjen.",
            };
        }

        var askingPrice = price.Value;
        var age = Math.Max(0, now.Year - year.Value + (now.Month >= 7 ? 0.5 : 0));
        var findings = new List<Finding>();
        var tips = new List<string>();
        double score = 7;

        // --- Verditap og riktig pris ----------------------------------------
        var brandPrice = ModelCatalog.NewPriceForBrand(car.Make);
        var newPrice = modelInfo?.NewPrice ?? brandPrice ?? ModelCatalog.DefaultNewPrice;
        var confidence = modelInfo is not null ? "middels" : brandPrice is not null ? "lav" : "svært lav";
        var modelValue = newPrice * Retention(age, isEv) * ModelCatalog.ResidualFactor(car.Make);

        var expectedKm = Math.Max(age, 0.5) * NormalKmPerYear;
        int? kmPerYear = km is null ? null : (int)Math.Round(km.Value / Math.Max(age, 0.5));
        if (km is not null)
        {
            var diff = (km.Value - expectedKm) / 10_000;
            modelValue *= Math.Clamp(diff > 0 ? 1 - diff * 0.025 : 1 - diff * 0.02, 0.8, 1.15);
        }
        if (gearbox == "automat" && !isEv) modelValue *= 1.03;
        if (fuel == "diesel" && year >= 2015) modelValue *= 0.95;
        var equipmentText = $"{car.Equipment} {car.Description}";
        var equipmentHits = EquipmentBonus.Count(re => re.IsMatch(equipmentText));
        modelValue *= 1 + Math.Min(equipmentHits, 5) * 0.01;

        var comparables = Parsing.ParseComparables(car.Comparables);
        double fairPriceRaw = modelValue;
        var priceBasis = $"modellberegning (nypris ca. {Kr(newPrice)} kr, {age.ToString("0.0", Nb)} år gammel)";
        if (comparables.Count >= 3)
        {
            var med = Median(comparables);
            fairPriceRaw = 0.7 * med + 0.3 * modelValue;
            priceBasis = $"median av {comparables.Count} lignende biler ({Kr(med)} kr), justert med modellberegning";
            confidence = "god";
        }
        else if (comparables.Count > 0)
        {
            var med = Median(comparables);
            fairPriceRaw = 0.5 * med + 0.5 * modelValue;
            priceBasis = $"{comparables.Count} lignende bil(er) ({Kr(med)} kr) og modellberegning";
            if (confidence != "middels") confidence = "lav";
        }
        var fairPrice = RoundTo(fairPriceRaw, 1000);

        // --- Pris mot riktig pris ---------------------------------------------
        var priceDiff = (fairPrice - (double)askingPrice) / fairPrice; // positiv = billig
        score += Math.Clamp(priceDiff * 12, -3, 2.5);
        if (priceDiff > 0.1)
        {
            findings.Add(new("good", "Pris", $"Prisen er ca. {Pct(priceDiff)} under det vi anslår som riktig pris."));
        }
        else if (priceDiff < -0.1)
        {
            findings.Add(new("bad", "Pris", $"Prisen er ca. {Pct(-priceDiff)} over det vi anslår som riktig pris."));
            tips.Add($"Prisen ligger over vårt anslag på {Kr(fairPrice)} kr. Vis selger lignende biler som er billigere, og bruk dem som argument.");
        }
        else
        {
            findings.Add(new("neutral", "Pris", "Prisen ligger nær det vi anslår som riktig pris."));
        }
        if (priceDiff > 0.25)
        {
            findings.Add(new("warn", "Pris", "Prisen er uvanlig lav. Det kan være et kupp, men sjekk ekstra nøye for skjulte feil eller svindel."));
        }

        // --- Kilometer --------------------------------------------------------
        if (kmPerYear is { } kpy)
        {
            if (kpy > 25_000)
            {
                score -= 1.5;
                findings.Add(new("bad", "Kilometer", $"{Kr(kpy)} km i året er svært mye (normalt ca. {Kr(NormalKmPerYear)})."));
                tips.Add("Høy kilometerstand gir mer slitasje. Bruk det til å presse prisen, og sjekk dekk, bremser og understell.");
            }
            else if (kpy > 19_000)
            {
                score -= 0.75;
                findings.Add(new("warn", "Kilometer", $"{Kr(kpy)} km i året er over snittet (normalt ca. {Kr(NormalKmPerYear)})."));
                tips.Add("Kilometerstanden er over snittet. Det er et greit argument for et lavere bud.");
            }
            else if (kpy < 5_000 && age > 3)
            {
                findings.Add(new("warn", "Kilometer", $"Svært lite kjørt ({Kr(kpy)} km i året). Sjekk at km-stand stemmer med EU-kontroll og service."));
            }
            else if (kpy > 15_500)
            {
                findings.Add(new("neutral", "Kilometer", $"{Kr(kpy)} km i året er litt over snittet (ca. {Kr(NormalKmPerYear)})."));
            }
            else
            {
                score += 0.25;
                findings.Add(new("good", "Kilometer", $"{Kr(kpy)} km i året er normalt."));
            }
        }
        var valueLossNextYear = RoundTo(fairPrice * (1 - Retention(age + 1, isEv) / Retention(age, isEv)), 1000);
        findings.Add(new("neutral", "Verditap", $"Forventet verditap neste år: ca. {Kr(valueLossNextYear)} kr."));

        // --- Kjente svakheter -------------------------------------------------
        var weakPoints = new List<Issue>();
        if (modelInfo is not null)
        {
            foreach (var issue in modelInfo.Issues)
            {
                if (year < issue.FromYear || year > issue.ToYear) continue;
                if (issue.Fuel is not null && fuel.Length > 0 && !issue.Fuel.Contains(fuel)) continue;
                if (issue.Gearbox is not null && gearbox.Length > 0 && issue.Gearbox != gearbox) continue;
                weakPoints.Add(issue);
            }
            var penalty = weakPoints.Sum(i => i.Severity switch { 3 => 1.0, 2 => 0.5, _ => 0 });
            score -= Math.Min(penalty, 2);
            foreach (var wp in weakPoints.Where(w => w.Severity >= 2))
            {
                var topic = wp.Text.Contains(':') ? wp.Text.Split(':')[0] : wp.Text.Split(". ")[0].TrimEnd('.');
                tips.Add($"Kjent svakhet ({topic}): spør om dokumentasjon på at det er sjekket eller utbedret. Mangler det, bør prisen ned med det det koster å fikse.");
            }
        }
        else
        {
            findings.Add(new("neutral", "Svakheter", "Vi har ikke data om kjente svakheter for denne modellen ennå."));
        }

        // --- Røde flagg i annonseteksten ------------------------------------
        var (flags, positives) = RedFlags.Find(car.Description);
        foreach (var flag in flags)
        {
            score -= flag.Weight;
            if (flag.Tip is not null) tips.Add(flag.Tip);
        }
        foreach (var positive in positives)
        {
            score += positive.Weight;
            findings.Add(new("good", "Annonsetekst", positive.Text));
        }
        if (!string.IsNullOrWhiteSpace(car.Description) && flags.Count == 0)
        {
            findings.Add(new("good", "Annonsetekst", "Fant ingen røde flagg i annonseteksten."));
        }

        // --- Statens vegvesen -----------------------------------------------
        // Bruk bare oppslaget hvis det gjelder bilen som står i skjemaet nå.
        var vehicle = car.Vehicle;
        if (vehicle is not null && !SamePlate(vehicle.Regnr, car.Regnr)) vehicle = null;
        if (vehicle is not null)
        {
            if (DateTime.TryParse(vehicle.InspectionDeadline, CultureInfo.InvariantCulture, DateTimeStyles.None, out var deadline))
            {
                var daysLeft = (int)Math.Round((deadline - now).TotalDays);
                if (daysLeft < 0)
                {
                    score -= 1;
                    findings.Add(new("bad", "EU-kontroll", $"Fristen for EU-kontroll gikk ut {vehicle.InspectionDeadline}."));
                    tips.Add("EU-kontrollen har gått ut. Krev at selger tar den før salget, eller trekk fra forventede reparasjoner.");
                }
                else if (daysLeft < 90)
                {
                    score -= 0.5;
                    findings.Add(new("warn", "EU-kontroll", $"EU-kontroll må tas innen {vehicle.InspectionDeadline} ({daysLeft} dager)."));
                    tips.Add("EU-kontroll forfaller snart. Be selger ta den før salget, eller trekk fra kostnaden.");
                }
                else
                {
                    findings.Add(new("good", "EU-kontroll", $"Neste EU-kontroll: {vehicle.InspectionDeadline}."));
                }
            }
            if (vehicle.Year is { } regYear && Math.Abs(regYear - year.Value) > 1)
            {
                score -= 1;
                findings.Add(new("bad", "Vegvesen", $"Årsmodellen i annonsen ({year}) stemmer ikke med registeret ({regYear})."));
            }
            var carMake = ModelCatalog.NormalizeMake(car.Make);
            if (!string.IsNullOrWhiteSpace(vehicle.Make) && carMake.Length >= 3 &&
                !vehicle.Make.ToLowerInvariant().Contains(carMake[..3]))
            {
                score -= 1;
                findings.Add(new("bad", "Vegvesen", $"Merket i registeret ({vehicle.Make}) stemmer ikke med annonsen."));
            }
            if (vehicle.Imported)
            {
                findings.Add(new("warn", "Vegvesen", "Bilen er bruktimportert. Sjekk historikk fra utlandet."));
            }
        }

        // --- Generelle tips ---------------------------------------------------
        var ceiling = Math.Min(askingPrice, fairPrice);
        tips.Add($"Start budet rundt {Kr(RoundTo(ceiling * 0.93, 1000))} kr, og ha {Kr(ceiling)} kr som smertegrense.");
        tips.Add("Be om en uavhengig tilstandstest (for eksempel NAF-test) før du kjøper. Ved privatkjøp gjelder færre rettigheter enn hos forhandler.");
        if (vehicle is null) tips.Add("Slå opp registreringsnummeret hos Statens vegvesen for å sjekke EU-kontroll og tekniske data.");

        var finalScore = (int)Math.Round(Math.Clamp(score, 1, 10), MidpointRounding.AwayFromZero);
        return new EvaluationResult
        {
            Ok = true,
            Score = finalScore,
            Verdict = Verdict(finalScore),
            Price = askingPrice,
            FairPrice = fairPrice,
            FairPriceRange = [RoundTo(fairPrice * 0.92, 1000), RoundTo(fairPrice * 1.08, 1000)],
            PriceBasis = priceBasis,
            Confidence = confidence,
            KmPerYear = kmPerYear,
            Model = modelInfo is null ? null : $"{modelInfo.Make} {modelInfo.Model}",
            Findings = findings,
            WeakPoints = weakPoints.Select(w => new WeakPoint(w.Severity, w.Text)).ToList(),
            RedFlags = flags.Select(f => new FlagResult(f.Text, f.Match, f.Weight)).ToList(),
            Tips = tips.Distinct().ToList(),
            Missing = missing,
        };
    }

    public static string NormalizePlate(string? plate) =>
        new string((plate ?? "").Where(c => !char.IsWhiteSpace(c) && c != '-').ToArray()).ToUpperInvariant();

    private static bool SamePlate(string? a, string? b) =>
        NormalizePlate(a).Length > 0 && NormalizePlate(a) == NormalizePlate(b);

    private static string Verdict(int score) => score switch
    {
        >= 9 => "Svært godt kjøp",
        >= 7 => "Godt kjøp",
        >= 5 => "Greit, men forhandle",
        >= 3 => "Tvilsomt",
        _ => "Hold deg unna",
    };

    private static readonly CultureInfo Nb = CultureInfo.GetCultureInfo("nb-NO");

    private static string Kr(double n) => Math.Round(n).ToString("#,0", Nb).Replace('\u00a0', ' ').Replace('\u202f', ' ');
    private static string Pct(double x) => $"{Math.Round(x * 100)} %";
    private static int RoundTo(double x, int step) => (int)(Math.Round(x / step, MidpointRounding.AwayFromZero) * step);

    private static double Median(List<int> values)
    {
        var s = values.Order().ToList();
        var mid = s.Count / 2;
        return s.Count % 2 == 1 ? s[mid] : (s[mid - 1] + s[mid]) / 2.0;
    }
}
