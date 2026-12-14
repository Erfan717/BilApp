namespace BilApp.Web.Evaluation;

/// <summary>
/// Planlagt vedlikehold de neste 12 og 24 månedene.
/// Intervallene og prisene er generelle anslag for norske verksted, ikke modellspesifikke data.
/// De må kvalitetssikres før lansering, og erstattes av modellspesifikke intervaller når vi har kilder.
/// </summary>
public static class Maintenance
{
    /// <param name="IntervalKm">Kilometer mellom hver gang, eller null.</param>
    /// <param name="IntervalMonths">Måneder mellom hver gang, eller null.</param>
    /// <param name="Conditional">Gjelder bare noen motorer eller girkasser.</param>
    public sealed record Rule(
        string Key, string Title, int? IntervalKm, int? IntervalMonths, int CostLow, int CostHigh,
        Func<string, string, bool> AppliesTo, bool Conditional = false, string? ConditionNote = null);

    private static bool Combustion(string fuel) => fuel != "elektrisk";

    public static readonly Rule[] Rules =
    [
        new("service", "Ordinær service", 15_000, 12, 3_000, 6_000, (f, _) => Combustion(f)),
        new("service-el", "Ordinær service (elbil)", 30_000, 24, 1_500, 4_000, (f, _) => f == "elektrisk"),
        new("bremsevaske", "Bytte av bremsevæske", null, 24, 800, 1_500, (_, _) => true),
        new("tennplugger", "Tennplugger", 60_000, 48, 1_500, 3_500, (f, _) => f is "bensin" or "hybrid"),
        new("registerreim", "Registerreim (og vannpumpe)", 150_000, 120, 6_000, 14_000, (f, _) => Combustion(f),
            Conditional: true, ConditionNote: "Gjelder bare motorer med registerreim. Mange motorer har kjede."),
        new("girolje", "Girkasseservice (automat)", 60_000, null, 2_500, 6_000, (f, g) => g == "automat" && Combustion(f),
            Conditional: true, ConditionNote: "Ikke alle produsenter har fast intervall. Sjekk serviceplanen."),
        new("kupefilter", "Kupéfilter (pollenfilter)", null, 12, 500, 1_200, (f, _) => f == "elektrisk"),
    ];

    public const string Disclaimer =
        "Intervaller og priser er generelle anslag for vanlige verksteder i Norge, ikke tall for akkurat denne modellen. " +
        "Sjekk produsentens serviceplan. Uforutsette reparasjoner er ikke med.";

    /// <param name="km">Kilometerstand i dag.</param>
    /// <param name="ageYears">Bilens alder i år.</param>
    /// <param name="kmPerYear">Antatt kjørelengde fremover.</param>
    /// <param name="lastServiceKm">Kilometerstand ved siste dokumenterte service, eller null.</param>
    /// <param name="timingBeltKm">Kilometerstand da reimen ble byttet, eller null.</param>
    /// <param name="inspectionDeadline">Neste frist for EU-kontroll fra Vegvesen, eller null.</param>
    public static MaintenanceSection Plan(
        string fuel, string gearbox, int? km, double ageYears, int kmPerYear,
        int? lastServiceKm, int? timingBeltKm, DateTime? inspectionDeadline, DateTime now)
    {
        var items = new List<MaintenanceItem>();
        var kmPerMonth = kmPerYear / 12.0;

        foreach (var rule in Rules.Where(r => r.AppliesTo(fuel, gearbox)))
        {
            var doneKm = rule.Key switch
            {
                "service" or "service-el" => lastServiceKm,
                "registerreim" => timingBeltKm,
                _ => null,
            };
            var item = Next(rule, km, ageYears, kmPerMonth, doneKm);
            if (item is null) continue;
            items.Add(item);

            // Gjentakelser innen 24 måneder, f.eks. årlig service som forfaller både i år og neste år.
            var every = Interval(rule, kmPerMonth);
            if (item.DueInMonths is not { } first || every is not { } step) continue;
            var n = 1;
            for (var due = first + step; due <= 24; due += step, n++)
            {
                var dueKm = item.DueKm is { } dk && rule.IntervalKm is { } ik ? dk + n * ik : (int?)null;
                var when = $"Om ca. {due} måneder" + (dueKm is { } x ? $" (ca. {Fmt.Km(x)})" : "");
                items.Add(item with { When = when, DueKm = dueKm, DueInMonths = due, Basis = $"Gjentas etter ca. {step} måneder. {item.Basis}" });
            }
        }

        // EU-kontroll: fristen fra Vegvesen hvis vi har den, ellers annethvert år for biler eldre enn fire år.
        if (inspectionDeadline is { } deadline)
        {
            var months = Math.Max(0, (int)Math.Ceiling((deadline - now).TotalDays / 30.4));
            if (months <= 24)
                items.Add(new("EU-kontroll", $"Frist {deadline:dd.MM.yyyy}", null, months, 700, 1_200, "forfaller",
                    "Frist fra Statens vegvesen. Prisen gjelder selve kontrollen, ikke eventuelle reparasjoner."));
        }
        else if (ageYears >= 3)
        {
            items.Add(new("EU-kontroll", "Annethvert år (frist ikke kontrollert)", null, 24, 700, 1_200, "kan forfalle",
                "Biler eldre enn fire år skal kontrolleres annethvert år. Slå opp registreringsnummeret for å se fristen."));
        }

        var next12 = items.Where(i => i.DueInMonths is null or <= 12).OrderBy(i => i.DueInMonths ?? 0).ToList();
        var next24 = items.Where(i => i.DueInMonths is null or <= 24).OrderBy(i => i.DueInMonths ?? 0).ToList();
        return new MaintenanceSection(next12, next24, Total(next12), Total(next24), Disclaimer);
    }

    private static MaintenanceItem? Next(Rule rule, int? km, double ageYears, double kmPerMonth, int? doneKm)
    {
        int? monthsByKm = null;
        int? dueKm = null;
        var status = "kan forfalle";
        string basis;

        if (rule.IntervalKm is { } interval && km is { } current)
        {
            int nextKm;
            if (doneKm is { } done && done <= current)
            {
                nextKm = done + interval;
                status = "forfaller";
                basis = $"Sist utført ved {Fmt.Km(done)} (oppgitt av deg). Intervall ca. {Fmt.Km(interval)}.";
            }
            else
            {
                // Vi vet ikke når det sist ble gjort. Anta at det følger intervallet fra 0 km.
                nextKm = (current / interval + 1) * interval;
                basis = $"Ukjent om det er utført. Antatt intervall ca. {Fmt.Km(interval)}.";
            }
            dueKm = nextKm;
            monthsByKm = Math.Max(0, (int)Math.Ceiling((nextKm - current) / kmPerMonth));
        }
        else
        {
            basis = rule.IntervalMonths is { } m ? $"Antatt intervall: hver {m}. måned." : "Antatt intervall.";
        }

        int? monthsByTime = null;
        if (rule.IntervalMonths is { } im)
        {
            // Uten dato for siste gang: anta at tidsintervallet forfaller innen ett intervall.
            var ageMonths = (int)Math.Round(ageYears * 12);
            monthsByTime = im - ageMonths % im;
            if (monthsByTime == im && ageMonths > 0) monthsByTime = 0;
        }

        // Registerreim: når reimen aldri er dokumentert byttet og bilen er gammel nok, forfaller den nå.
        if (rule.Key == "registerreim" && doneKm is null && rule.IntervalMonths is { } beltMonths && ageYears * 12 >= beltMonths)
            monthsByTime = 0;
        if (rule.Key == "registerreim" && doneKm is not null) monthsByTime = null;

        var due = (monthsByKm, monthsByTime) switch
        {
            (null, null) => (int?)null,
            (null, var t) => t,
            (var k, null) => k,
            (var k, var t) => Math.Min(k!.Value, t!.Value),
        };
        if (due is > 24) return null;

        if (rule.Conditional)
        {
            status = "betinget";
            basis = $"{rule.ConditionNote} {basis}";
        }
        var when = due switch
        {
            null => "Ukjent",
            0 => "Nå eller snart",
            1 => "Om ca. 1 måned",
            var d => $"Om ca. {d} måneder",
        };
        if (dueKm is { } dk) when += $" (ca. {Fmt.Km(dk)})";
        return new MaintenanceItem(rule.Title, when, dueKm, due, rule.CostLow, rule.CostHigh, status, basis);
    }

    /// <summary>Måneder mellom hver gang: det som kommer først av km- og tidsintervallet.</summary>
    private static int? Interval(Rule rule, double kmPerMonth)
    {
        int? byKm = rule.IntervalKm is { } ik && kmPerMonth > 0 ? (int)Math.Round(ik / kmPerMonth) : null;
        var months = (byKm, rule.IntervalMonths) switch
        {
            (null, null) => (int?)null,
            (null, var t) => t,
            (var k, null) => k,
            (var k, var t) => Math.Min(k!.Value, t!.Value),
        };
        return months is > 0 ? months : null;
    }

    /// <summary>Lav ende tar bare med det som ikke er betinget; høy ende tar med alt.</summary>
    private static int[] Total(List<MaintenanceItem> items) =>
    [
        items.Where(i => i.Status != "betinget").Sum(i => i.CostLow),
        items.Sum(i => i.CostHigh),
    ];
}
