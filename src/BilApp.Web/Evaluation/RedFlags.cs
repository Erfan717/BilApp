using System.Text.RegularExpressions;

namespace BilApp.Web.Evaluation;

/// <param name="Category">«teknisk», «historikk», «tilstand» eller «svindel». Styrer hvilken del av poengsummen flagget påvirker.</param>
public sealed record RedFlag(string Text, string? Tip, double Weight, string Match, string Category, string Question, int Index);
public sealed record PositiveSign(string Text, double Weight, int Index);

/// <summary>Ser etter røde flagg og positive tegn i annonseteksten.</summary>
public static partial class RedFlags
{
    private sealed record Rule(Regex Pattern, double Weight, string Text, string? Tip = null, bool NoNegation = false, string Category = "tilstand", string Question = "Kan du fortelle mer om dette, og finnes det dokumentasjon?");

    private const RegexOptions Opts = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    private static readonly Rule[] Flags =
    [
        new(new(@"selges som (den|han|hun) står|som den står og går|som beskrevet uten garanti", Opts), 1,
            "«Selges som den står»: selger prøver å begrense ansvaret for feil.",
            "«Selges som den står» betyr ikke at du mister alle rettigheter, men det blir vanskeligere å reklamere. Krev tilstandstest før kjøp.",
            Question: "Hvilke feil og mangler kjenner du til? Er det greit at jeg tar en tilstandstest før kjøp?"),
        new(new(@"(mangler|ingen|uten|ukjent|mistet)\s+(\S+\s+)?(service[a-zæøå]*|historikk)|service(hefte|historikk)\s+(mangler|finnes ikke)", Opts), 1.5,
            "Servicehistorikk mangler eller er ukjent.",
            "Uten servicehistorikk vet du ikke hvordan bilen er tatt vare på. Det rettferdiggjør et klart lavere bud.",
            NoNegation: true, Category: "historikk", Question: "Finnes det kvitteringer eller utskrift fra verksted for servicene som er gjort?"),
        new(new(@"motorlampe|motorlys|varsellampe|feilkode|lyser (på|i) dashbord", Opts), 1.5,
            "Varsellampe eller feilkode er nevnt.",
            "Varsellampe/feilkode er nevnt. Be om en feilkodeavlesning før du byr.",
            Category: "teknisk", Question: "Hvilken feilkode gir varsellampen, og har et verksted sett på den?"),
        new(new(@"starter ikke|start(er)? dårlig|går ikke", Opts), 2, "Bilen starter dårlig eller ikke.", Category: "teknisk", Question: "Hva er årsaken til startproblemene, og er det undersøkt av verksted?"),
        new(new(@"\brust(?!fri|beskytt|behandl|sikr)", Opts), 1, "Rust er nevnt.",
            "Rust er nevnt. Se under bilen og i hjulbuer, og trekk fra kostnaden for utbedring.",
            Question: "Hvor er rusten, og er den vurdert av et verksted?"),
        new(new(@"kollisjon|kolisjon|skadet|skade på|bulk|ulykke|kondemn", Opts), 1, "Skade eller kollisjon er nevnt.",
            "Spør hvordan skaden er reparert, og om det finnes verkstedsdokumentasjon.",
            Category: "historikk", Question: "Hva ble skadet, hvem reparerte det, og kan jeg se dokumentasjonen?"),
        new(new(@"lyd fra|rare lyder|ulyd|banking|bank i|rasling|ralling", Opts), 1, "Uvanlige lyder er nevnt.", Category: "teknisk", Question: "Når høres lyden, og er den undersøkt av verksted?"),
        new(new(@"hakker|rykker|sluring|slurer|girkasse(n)? (har|må|er)", Opts), 1.5, "Mulige problemer med girkasse eller clutch.", Category: "teknisk", Question: "Er girkassen eller clutchen undersøkt, og hva ble konklusjonen?"),
        new(new(@"lekk|lekker|oljesøl|svetter olje", Opts), 1, "Lekkasje er nevnt.", Category: "teknisk", Question: "Hva lekker, og er det reparert?"),
        new(new(@"ikke eu-?godkjent|må (eu-?)?kontrolleres|ikke godkjent (på )?eu|eu-?kontroll (gått ut|utløpt)|avskiltet", Opts), 1,
            "Bilen er ikke EU-godkjent eller er avskiltet.", Category: "historikk", Question: "Hvorfor er bilen ikke godkjent, og hva må til for å få den godkjent?"),
        new(new(@"registerreim (må|bør|skal) (byttes|skiftes)|ikke byttet registerreim", Opts), 0.75,
            "Registerreim må byttes snart.", "Registerreimbytte koster ofte flere tusen kroner. Trekk det fra budet.",
            Category: "teknisk", Question: "Ved hvilken kilometerstand ble registerreimen sist byttet?"),
        new(new(@"\bdefekt|fungerer ikke|virker ikke|må fikses|trenger reparasjon", Opts), 1, "Noe er defekt eller virker ikke.", Category: "teknisk", Question: "Hva er defekt, og hva vil det koste å fikse?"),
        new(new(@"kun kontant|forskudd|betal(ing)? (før|på forhånd)|sendes fra utlandet", Opts), 2,
            "Uvanlige betalingsvilkår. Vær obs på svindel.",
            "Betal aldri på forskudd før du har sett bilen og fått papirene. Bruk en trygg betalingsløsning.",
            Category: "svindel", Question: "Kan vi gjøre opp med en trygg betalingsløsning når jeg har sett bilen og papirene?"),
    ];

    private static readonly Rule[] Positives =
    [
        new(new(@"full(t|stendig)? service(hefte|historikk)|fulgt serviceprogram|service (hos|fulgt) (merke)?verksted", Opts), 0.5,
            "Annonsen sier at bilen har full servicehistorikk."),
        new(new(@"naf[- ]?test|tilstandsrapport|tilstandstest", Opts), 0.5, "Tilstandsrapport/NAF-test er nevnt."),
        new(new(@"registerreim(en)? (er )?(byttet|skiftet)|byttet registerreim", Opts), 0.25, "Registerreim er byttet."),
        new(new(@"\bgaranti\b|bruktbilgaranti", Opts), 0.25, "Garanti er nevnt."),
    ];

    // «Forskudd kreves ikke», «lekker ikke» o.l.: nektelse rett etter treffet.
    [GeneratedRegex(@"^[^\S\n]*([^\s.!?,]+[^\S\n]+)?(ikke|aldri)\b", RegexOptions.IgnoreCase)]
    private static partial Regex TrailingNegation();

    // «ingen rust», «ikke skadet» o.l. skal ikke gi rødt flagg.
    [GeneratedRegex(@"(ingen|uten|ikke|aldri|fri for|null)\s+(\S+\s+)?$", RegexOptions.IgnoreCase)]
    private static partial Regex Negation();

    public static (List<RedFlag> Flags, List<PositiveSign> Positives) Find(string? text)
    {
        var flags = new List<RedFlag>();
        var positives = new List<PositiveSign>();
        if (string.IsNullOrWhiteSpace(text)) return (flags, positives);

        foreach (var rule in Flags)
        {
            var match = FirstUnnegatedMatch(text, rule);
            if (match is not null) flags.Add(new RedFlag(rule.Text, rule.Tip, rule.Weight, match.Value, rule.Category, rule.Question, match.Index));
        }
        foreach (var rule in Positives)
        {
            var m = rule.Pattern.Match(text);
            if (m.Success) positives.Add(new PositiveSign(rule.Text, rule.Weight, m.Index));
        }
        return (flags, positives);
    }

    private static Match? FirstUnnegatedMatch(string text, Rule rule)
    {
        foreach (Match m in rule.Pattern.Matches(text))
        {
            if (rule.NoNegation) return m;
            var start = Math.Max(0, m.Index - 20);
            var end = Math.Min(text.Length, m.Index + m.Length + 20);
            if (!Negation().IsMatch(text[start..m.Index]) && !TrailingNegation().IsMatch(text[(m.Index + m.Length)..end])) return m;
        }
        return null;
    }
}
