namespace BilApp.Web.Evaluation;

/// <summary>Kjent svakhet for en modell i gitte årsmodeller.</summary>
/// <param name="Severity">1 = verdt å sjekke, 2 = kjent problem, 3 = alvorlig/kostbart.</param>
/// <remarks>
/// De valgfrie feltene fylles ut etter hvert som punktene kvalitetssikres mot kilder.
/// Ikke fyll inn forekomst, kostnad eller kilometer uten en kilde i <see cref="Sources"/>.
/// </remarks>
public sealed record Issue(int FromYear, int ToYear, string[]? Fuel, string? Gearbox, int Severity, string Text)
{
    public string? Occurrence { get; init; }
    public string? TypicalKm { get; init; }
    public int[]? RepairCost { get; init; }
    public string[] Symptoms { get; init; } = [];
    public string[] WhatToCheck { get; init; } = [];
    public string[] SellerQuestions { get; init; } = [];
    public string[] Sources { get; init; } = [];
    /// <summary>Settes først når punktet er gjennomgått mot kildene.</summary>
    public bool Verified { get; init; }
}

/// <summary>Dokumentert styrke ved en modell. Legges bare inn med kilde.</summary>
public sealed record Strength(string Title, string Description, string[] Sources, bool Verified = false);

/// <param name="NewPrice">Omtrentlig nypris i NOK for en typisk utgave (grovt anslag).</param>
public sealed record CarModel(string Make, string Model, string[] Aliases, int NewPrice, bool IsEv, Issue[] Issues)
{
    public Strength[] Strengths { get; init; } = [];
}

/// <summary>
/// Grov modelldatabase for prototypen. Svakhetene er generelle ting å sjekke, ikke fasit.
/// </summary>
public static class ModelCatalog
{
    public const int DefaultNewPrice = 380_000;

    public static readonly CarModel[] Models =
    [
        new("Volkswagen", "Golf", ["golf"], 350000, false,
        [
            new(2008, 2012, ["bensin"], null, 2, "1.2/1.4 TSI (EA111): registerkjeden kan strekke seg. Lytt etter rasling ved kaldstart."),
            new(2013, 2020, null, "automat", 2, "7-trinns DSG (DQ200) på mindre motorer: kjent for feil på mekatronikk/clutch. Prøvekjør i kø og lavt tempo."),
            new(2013, 2020, ["bensin"], null, 1, "EA211-motorer: termostathus/vannpumpe i plast kan lekke kjølevæske."),
        ]),
        new("Volkswagen", "e-Golf", ["e-golf", "egolf"], 330000, true,
        [
            new(2014, 2020, null, null, 1, "Sjekk batteriets helsetilstand (SOH) og om bilen har varmepumpe. Rekkevidden synker merkbart om vinteren."),
        ]),
        new("Volkswagen", "Passat", ["passat"], 450000, false,
        [
            new(2009, 2015, ["diesel"], null, 2, "2.0 TDI (EA189): dieselgate-oppdatering, EGR og partikkelfilter kan gi problemer. Sjekk at oppdateringen er utført."),
            new(2011, 2020, null, "automat", 1, "DSG-girkasse: sjekk at girolje er byttet etter serviceplan."),
        ]),
        new("Volkswagen", "ID.3", ["id.3", "id3"], 380000, true,
        [
            new(2020, 2022, null, null, 1, "Tidlige biler hadde mye programvarefeil. Sjekk at bilen har fått siste programvare."),
        ]),
        new("Volkswagen", "ID.4", ["id.4", "id4"], 470000, true,
        [
            new(2020, 2022, null, null, 1, "Tidlige biler hadde mye programvarefeil. Sjekk at bilen har fått siste programvare."),
        ]),
        new("Tesla", "Model S", ["model s"], 750000, true,
        [
            new(2012, 2016, null, null, 3, "Drivenheten kan få lager-/motorlyd (summing ved akselerasjon). Kostbart utenfor garanti."),
            new(2012, 2018, null, null, 2, "Hovedskjermen (MCU1) har kjent minnefeil (eMMC). Sjekk om den er byttet eller oppgradert."),
            new(2012, 2020, null, null, 1, "Dørhåndtak og luftfjæring er vanlige reparasjoner."),
        ]),
        new("Tesla", "Model 3", ["model 3", "model3"], 450000, true,
        [
            new(2019, 2021, null, null, 1, "Sjekk fremre kontrollarmer (knirk), lakk og panelspalter. 12V-batteriet er en vanlig slitedel."),
        ]),
        new("Tesla", "Model Y", ["model y", "modely"], 520000, true,
        [
            new(2021, 2022, null, null, 1, "Sjekk byggekvalitet: panelspalter, lakk og lekkasjer rundt bakluke."),
        ]),
        new("Nissan", "Leaf", ["leaf"], 300000, true,
        [
            new(2011, 2017, null, null, 3, "Batteriet har ikke aktiv kjøling og mister kapasitet. Be om batterirapport (SOH / antall «streker»)."),
            new(2018, 2024, null, null, 1, "Batteriet kan bli varmt ved flere hurtigladinger på rad (rapidgate). Sjekk batterirapport."),
        ]),
        new("Nissan", "Qashqai", ["qashqai"], 350000, false,
        [
            new(2014, 2017, ["bensin"], null, 2, "1.2 DIG-T: rapportert oljeforbruk og registerkjedeproblemer."),
            new(2014, 2021, null, "automat", 2, "Xtronic CVT-girkasse: sjekk for during/rykk, og at olje er byttet."),
        ]),
        new("Toyota", "RAV4", ["rav4", "rav 4"], 450000, false,
        [
            new(2000, 2030, null, null, 1, "Regnes som pålitelig. Sjekk servicehistorikk og hybridsystemet ved høy km."),
        ]),
        new("Toyota", "Corolla", ["corolla", "auris"], 320000, false,
        [
            new(2000, 2030, null, null, 1, "Regnes som pålitelig. Sjekk servicehistorikk og hybridbatteri på eldre biler."),
        ]),
        new("Toyota", "Prius", ["prius"], 350000, false,
        [
            new(2010, 2015, null, null, 2, "1.8 hybrid: EGR-kjøler/EGR-ventil kan tette seg og i verste fall skade toppakningen. Spør om EGR er rengjort."),
            new(2004, 2015, null, null, 1, "Hybridbatteriet er en slitedel på eldre biler. Be om test av batteriet."),
        ]),
        new("Volvo", "V70", ["v70", "xc70"], 500000, false,
        [
            new(2008, 2016, ["diesel"], null, 2, "D5/D3: EGR-ventil og partikkelfilter kan gi problemer, særlig ved mye bykjøring."),
            new(2008, 2016, null, "automat", 1, "Automatgir: sjekk at girolje er byttet, og at girskift er myke."),
        ]),
        new("Volvo", "XC60", ["xc60", "xc 60"], 600000, false,
        [
            new(2009, 2017, ["diesel"], null, 2, "D5/D4: EGR-ventil og partikkelfilter kan gi problemer, særlig ved mye bykjøring."),
            new(2015, 2019, ["bensin", "hybrid"], null, 2, "2.0 Drive-E bensin (T5/T6/T8): rapportert høyt oljeforbruk (stempelringer)."),
        ]),
        new("Volvo", "XC90", ["xc90", "xc 90"], 900000, false,
        [
            new(2015, 2019, null, null, 2, "Luftfjæring og infotainment er vanlige feilkilder. Sjekk at alt fungerer."),
            new(2015, 2019, ["bensin", "hybrid"], null, 2, "2.0 Drive-E bensin (T5/T6/T8): rapportert høyt oljeforbruk (stempelringer)."),
        ]),
        new("BMW", "3-serie", ["3-serie", "3 serie", "3-series", "320", "318", "330", "320d", "318d", "330e", "320i"], 550000, false,
        [
            new(2007, 2014, ["diesel"], null, 3, "N47-diesel: registerkjeden (bak på motoren) kan ryke. Lytt etter rasling, spør om kjeden er byttet."),
            new(2012, 2015, ["bensin"], null, 2, "N20-bensin: kjent for problemer med registerkjedeføringer."),
        ]),
        new("Audi", "A4", ["a4"], 500000, false,
        [
            new(2008, 2014, ["bensin"], null, 3, "2.0 TFSI: kjent for høyt oljeforbruk (stempelringer). Spør om forbruket og om motoren er utbedret."),
        ]),
        new("Audi", "Q5", ["q5"], 650000, false,
        [
            new(2008, 2014, ["bensin"], null, 3, "2.0 TFSI: kjent for høyt oljeforbruk (stempelringer). Spør om forbruket og om motoren er utbedret."),
        ]),
        new("Mercedes-Benz", "C-klasse", ["c-klasse", "c klasse", "c-class", "c200", "c220", "c180", "c 200", "c 220"], 550000, false,
        [
            new(2008, 2012, ["diesel"], null, 2, "OM651-diesel: tidlige dyser (Delphi) hadde kjente feil. Sjekk om de er byttet."),
        ]),
        new("Skoda", "Octavia", ["octavia"], 350000, false,
        [
            new(2013, 2020, null, "automat", 2, "7-trinns DSG (DQ200) på mindre motorer: kjent for feil på mekatronikk/clutch."),
            new(2013, 2020, ["diesel"], null, 1, "TDI: EGR og partikkelfilter liker ikke mye kort bykjøring."),
        ]),
        new("Ford", "Focus", ["focus"], 300000, false,
        [
            new(2011, 2018, null, "automat", 3, "Powershift-automatgir (DPS6): kjent for rykk og clutchfeil."),
            new(2012, 2018, ["bensin"], null, 2, "1.0 EcoBoost: kjølevæskelekkasje og overoppheting er rapportert."),
        ]),
        new("Peugeot", "208", ["208"], 250000, false,
        [
            new(2014, 2022, ["bensin"], null, 3, "1.2 PureTech: registerreimen går i olje og kan gå i oppløsning. Spør om reimen er byttet."),
        ]),
        new("Peugeot", "308", ["308"], 300000, false,
        [
            new(2014, 2022, ["bensin"], null, 3, "1.2 PureTech: registerreimen går i olje og kan gå i oppløsning. Spør om reimen er byttet."),
        ]),
        new("Hyundai", "Kona", ["kona"], 380000, false,
        [
            new(2018, 2020, ["elektrisk"], null, 2, "Kona Electric var omfattet av tilbakekalling av batteri. Sjekk at tilbakekallingen er utført."),
        ]),
        new("Hyundai", "Ioniq 5", ["ioniq 5", "ioniq5"], 470000, true,
        [
            new(2021, 2023, null, null, 2, "Kjent feil på ICCU (lader 12V-batteriet). Sjekk at tilbakekalling/oppdatering er utført."),
        ]),
        new("Kia", "EV6", ["ev6"], 500000, true,
        [
            new(2021, 2023, null, null, 2, "Kjent feil på ICCU (lader 12V-batteriet). Sjekk at tilbakekalling/oppdatering er utført."),
        ]),
        new("Kia", "Niro", ["niro", "e-niro", "eniro"], 400000, false,
        [
            new(2018, 2022, null, null, 1, "Sjekk at alle tilbakekallinger og programvareoppdateringer er utført."),
        ]),
        new("Mitsubishi", "Outlander", ["outlander"], 450000, false,
        [
            new(2013, 2020, ["hybrid"], null, 2, "PHEV: batterikapasiteten synker med alderen. Be om batteritest og sjekk elektrisk rekkevidde."),
        ]),
    ];

    // Grov nypris når modellen ikke er kjent, etter merke.
    private static readonly Dictionary<string, int> BrandNewPrice = new()
    {
        ["porsche"] = 1_100_000, ["land rover"] = 900_000, ["mercedes-benz"] = 600_000, ["bmw"] = 600_000,
        ["audi"] = 550_000, ["volvo"] = 550_000, ["tesla"] = 550_000, ["lexus"] = 550_000, ["polestar"] = 550_000,
        ["volkswagen"] = 380_000, ["toyota"] = 380_000, ["skoda"] = 350_000, ["hyundai"] = 370_000, ["kia"] = 370_000,
        ["nissan"] = 330_000, ["ford"] = 330_000, ["mazda"] = 350_000, ["subaru"] = 400_000, ["mitsubishi"] = 380_000,
        ["peugeot"] = 300_000, ["citroen"] = 280_000, ["renault"] = 280_000, ["opel"] = 300_000, ["seat"] = 300_000,
        ["suzuki"] = 250_000, ["fiat"] = 230_000, ["dacia"] = 220_000, ["mg"] = 300_000, ["byd"] = 400_000,
    };

    // Noen merker holder verdien bedre (eller dårligere) enn snittet.
    private static readonly Dictionary<string, double> BrandResidualFactor = new()
    {
        ["toyota"] = 1.15, ["lexus"] = 1.1, ["porsche"] = 1.1, ["volvo"] = 1.03, ["tesla"] = 1.0,
        ["nissan"] = 0.92, ["peugeot"] = 0.9, ["citroen"] = 0.88, ["renault"] = 0.9, ["fiat"] = 0.88, ["opel"] = 0.92,
    };

    private static readonly Dictionary<string, string> MakeAliases = new()
    {
        ["vw"] = "volkswagen", ["mercedes"] = "mercedes-benz", ["benz"] = "mercedes-benz",
        ["škoda"] = "skoda", ["citroën"] = "citroen",
    };

    public static string NormalizeMake(string? make)
    {
        var m = (make ?? "").Trim().ToLowerInvariant();
        return MakeAliases.TryGetValue(m, out var alias) ? alias : m;
    }

    public static CarModel? Find(string? make, string? model)
    {
        var mk = NormalizeMake(make);
        var md = (model ?? "").Trim().ToLowerInvariant();
        if (md.Length == 0) return null;

        // Lengste alias som matcher vinner, så «e-Golf» ikke blir «Golf».
        CarModel? best = null;
        var bestLength = 0;
        foreach (var entry in Models)
        {
            if (mk.Length > 0 && entry.Make.ToLowerInvariant() != mk) continue;
            foreach (var alias in entry.Aliases.Prepend(entry.Model.ToLowerInvariant()))
            {
                if (ContainsWord(md, alias) && alias.Length > bestLength)
                {
                    best = entry;
                    bestLength = alias.Length;
                }
            }
        }
        return best;
    }

    public static int? NewPriceForBrand(string? make) =>
        BrandNewPrice.TryGetValue(NormalizeMake(make), out var p) ? p : null;

    public static double ResidualFactor(string? make) =>
        BrandResidualFactor.TryGetValue(NormalizeMake(make), out var f) ? f : 1.0;

    private static bool ContainsWord(string haystack, string needle)
    {
        var index = 0;
        while ((index = haystack.IndexOf(needle, index, StringComparison.Ordinal)) >= 0)
        {
            var before = index == 0 || !char.IsLetterOrDigit(haystack[index - 1]);
            var end = index + needle.Length;
            var after = end == haystack.Length || !char.IsLetterOrDigit(haystack[end]);
            if (before && after) return true;
            index++;
        }
        return false;
    }
}
