using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using BilApp.Web.Evaluation;
using BilApp.Web.Sources;

namespace BilApp.Web.Ai;

public record AdRequest(string? Description);
public record AdFinding(string Topic, string Quote);

/// <summary>Et punkt AI mener kjøperen bør se nærmere på, med begrunnelse.</summary>
public record AiConcern(string Title, string Reason);

/// <summary>
/// AI sin «andre mening» om en ferdig beregnet rapport. Den overstyrer aldri tallene.
/// PriceOpinion er en av: rimelig, for_hoyt, for_lavt, usikker. Den sier om anslaget vårt virker riktig.
/// </summary>
public record AiAssessment(string Summary, string PriceOpinion, string PriceReason, List<AiConcern> Concerns, List<string> Questions);

/// <summary>
/// AI forklarer og formulerer. Den regner aldri ut tall og finner aldri på feil, statistikk eller kostnader:
/// alle tall i svaret må finnes i grunnlaget vi sender, ellers forkastes svaret (<see cref="NumberGuard"/>).
/// OpenAI er første leverandør; en annen kan legges til ved å implementere dette grensesnittet.
/// </summary>
public interface IAiService
{
    bool Enabled { get; }

    /// <summary>Ordrette sitater fra annonsen, sortert på tema. Sitater som ikke finnes i teksten, avvises.</summary>
    Task<List<AdFinding>> ReviewAdAsync(string? description, CancellationToken ct);

    /// <summary>Kort forklaring av rapporten i vanlig språk, bygget bare på tallene i rapporten.</summary>
    Task<string> ExplainReportAsync(CarReport report, CancellationToken ct);

    /// <summary>
    /// Andre mening om vurderingen: virker prisanslaget riktig, og hva bør kjøperen se nærmere på?
    /// Bygget på rapporten og det brukeren la inn. Svar med tall som ikke står i grunnlaget, forkastes.
    /// </summary>
    Task<AiAssessment> AssessAsync(CarReport report, CarInput input, CancellationToken ct);

    /// <summary>Gjør utkastet til melding til selger mer naturlig, uten nye tall eller påstander.</summary>
    Task<string> PolishSellerMessageAsync(CarReport report, string draft, CancellationToken ct);
}

/// <summary>Brukes når ingen AI-nøkkel er satt. Alt i rapporten virker uten AI.</summary>
public sealed class DisabledAiService : IAiService
{
    public bool Enabled => false;
    private static UserFacingException Off => new("AI er ikke aktivert.", 503);
    public Task<List<AdFinding>> ReviewAdAsync(string? description, CancellationToken ct) => throw Off;
    public Task<string> ExplainReportAsync(CarReport report, CancellationToken ct) => throw Off;
    public Task<string> PolishSellerMessageAsync(CarReport report, string draft, CancellationToken ct) => throw Off;
    public Task<AiAssessment> AssessAsync(CarReport report, CarInput input, CancellationToken ct) => throw Off;
}

/// <summary>Sjekker at AI ikke har funnet på tall.</summary>
public static partial class NumberGuard
{
    /// <summary>Tall i teksten, normalisert: «249 000» og «249.000» blir 249000, «7,5» blir 7.5.</summary>
    public static HashSet<string> Numbers(string text)
    {
        var set = new HashSet<string>();
        foreach (Match m in NumberPattern().Matches(text))
        {
            var raw = m.Value.Replace(" ", "").Replace(" ", "").Replace(" ", "");
            // Tusenskille med punktum (249.000) fjernes; desimalkomma blir punktum.
            if (Regex.IsMatch(raw, @"^\d{1,3}(\.\d{3})+$")) raw = raw.Replace(".", "");
            raw = raw.Replace(',', '.');
            if (decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var d))
                set.Add(d.ToString("0.##", CultureInfo.InvariantCulture));
        }
        return set;
    }

    /// <summary>Tall i <paramref name="output"/> som ikke finnes i <paramref name="source"/>.</summary>
    public static List<string> Invented(string output, string source)
    {
        var allowed = Numbers(source);
        return Numbers(output).Where(n => !allowed.Contains(n)).ToList();
    }

    // Tall med mellomrom som tusenskille («249 000»), punktum som tusenskille eller desimalkomma.
    [GeneratedRegex(@"\d{1,3}(?:[   ]\d{3})+(?![\d])|\d+(?:[.,]\d+)*")]
    private static partial Regex NumberPattern();
}

/// <summary>Bygger faktagrunnlaget AI får se. Bare tall og funn fra vår egen beregning.</summary>
public static class ReportFacts
{
    public static string For(CarReport r)
    {
        var sb = new StringBuilder();
        var c = r.Car!;
        sb.AppendLine($"Bil: {c.Make} {c.Model}, årsmodell {c.Year}, {(c.Km is { } km ? Fmt.Km(km) : "ukjent km")}, annonsepris {Fmt.Kr(c.Price)}.");
        sb.AppendLine($"Samlet vurdering: {Fmt.Dec(r.Score!.Total)} av 10, «{r.Score.Verdict}». Pålitelighet: {r.Score.Reliability}.");
        foreach (var cat in r.Score.Categories)
            sb.AppendLine($"- {cat.Label} (vekt {cat.Weight} %): {(cat.Score is { } s ? Fmt.Dec(s) : "ikke vurdert")}. {cat.Explanation}");
        foreach (var o in r.Score.Overrides) sb.AppendLine($"Overstyring: {o.Reason}");
        var p = r.Price!;
        sb.AppendLine($"Pris: estimert markedsverdi {Fmt.Kr(p.MarketValue)}, normalt intervall {Fmt.Kr(p.Low)} til {Fmt.Kr(p.High)}, avvik {Fmt.Kr(p.DiffKr)} ({Fmt.Dec(p.DiffPercent)} %), sikkerhet {p.Confidence}. {p.Conclusion}");
        var d3 = r.Depreciation!.Points.First(x => x.Years == 3);
        sb.AppendLine($"Verditap: om 3 år forventet verdi {Fmt.Kr(d3.Value)}, naturlig verditap {Fmt.Kr(d3.LossKr)} ({Fmt.Dec(d3.LossPercent)} %).");
        sb.AppendLine($"Vedlikehold: neste 12 måneder {Fmt.Kr(r.Maintenance!.Total12[0])} til {Fmt.Kr(r.Maintenance.Total12[1])}.");
        foreach (var f in r.Reliability!.Faults) sb.AppendLine($"Kjent svakhet ved modellen ({f.Severity}): {f.Title}.");
        foreach (var d in r.History!.Discrepancies) sb.AppendLine($"Avvik mot registeret: {d.Field}.");
        sb.AppendLine($"Heftelser: {r.History.Liens.Status}.");
        foreach (var f in r.AdText!.Findings.Where(f => f.Kind == "rodt_flagg")) sb.AppendLine($"Rødt flagg i annonsen: {f.Topic}");
        var n = r.Negotiation!;
        sb.AppendLine($"Forhandling: startbud {Fmt.Kr(n.StartBid)}, anbefalt kjøpspris {Fmt.Kr(n.TargetPrice)}, makspris {Fmt.Kr(n.MaxPrice)}.");
        return sb.ToString();
    }

    /// <summary>Rapporten pluss det brukeren skrev inn selv (annonsetekst, utstyr, service). Til AI-vurderingen.</summary>
    public static string WithInput(CarReport r, CarInput input)
    {
        var sb = new StringBuilder(For(r));
        void Line(string label, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value)) sb.AppendLine($"{label}: {value.Trim()}");
        }
        sb.AppendLine($"Drivstoff: {r.Car!.Fuel}. Girkasse: {r.Car.Gearbox}.");
        Line("Motorvariant", input.EngineVariant);
        Line("Utstyrsnivå", input.Trim);
        Line("Servicehistorikk oppgitt av bruker", input.ServiceHistory);
        Line("Tidligere skader oppgitt av bruker", input.PreviousDamage);
        Line("Selger", input.SellerType);
        Line("Importstatus", input.ImportStatus);
        Line("Utstyr", input.Equipment);
        var desc = input.Description?.Trim();
        if (!string.IsNullOrEmpty(desc))
            sb.AppendLine($"Annonsetekst (fra selger, kan være feil):\n\"\"\"\n{(desc.Length > 4000 ? desc[..4000] : desc)}\n\"\"\"");
        return sb.ToString();
    }
}
