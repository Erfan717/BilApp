using System.Text.RegularExpressions;

namespace BilApp.Web.Evaluation;

/// <summary>
/// Leser annonseteksten med faste regler (ingen AI). Finner røde flagg, positive opplysninger,
/// uklare formuleringer, påstander som bør dokumenteres og tema annonsen ikke nevner.
/// Alt i annonsen er selgers påstander, så ingenting her regnes som verifisert.
/// </summary>
public static partial class AdTextAnalyzer
{
    private const RegexOptions Opts = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    private sealed record Phrase(Regex Pattern, string Topic, string Explanation, string Question);

    private static readonly Phrase[] Unclear =
    [
        new(new(@"småplukk|små ?feil|litt å fikse|enkel fiks|lett å fikse", Opts), "Uklart omfang",
            "Formuleringen sier ikke hva som må fikses eller hva det koster.",
            "Hva er det konkret som må fikses, og hva har du fått oppgitt at det koster?"),
        new(new(@"trenger litt kjærlighet|prosjekt|oppussingsobjekt|reparasjonsobjekt|delebil", Opts), "Uklar tilstand",
            "Kan bety at bilen har feil som ikke er beskrevet.",
            "Hvilke feil og mangler vet du om?"),
        new(new(@"normal slitasje|alderstypisk|bruksmerker|vanlig slitasje", Opts), "Slitasje",
            "«Normal slitasje» kan bety mye. Se selv, og spør hva som er slitt.",
            "Hva er slitt, og er noe av det tenkt fikset før salg?"),
        new(new(@"går (fint|bra|som en klokke)|ingen feil(?! ?kode)|ingen kjente feil|alt fungerer", Opts), "Generell påstand",
            "Generelle påstander om at alt er fint er ikke dokumentasjon.",
            "Har bilen vært på verksted eller tilstandstest nylig, og kan jeg se rapporten?"),
        new(new(@"ca\.? ?\d[\d .]*km|omtrent \d[\d .]*km|rundt \d[\d .]*km", Opts), "Omtrentlig kilometerstand",
            "Kilometerstanden er oppgitt omtrentlig.",
            "Hva er nøyaktig kilometerstand i dag?"),
    ];

    private static readonly Phrase[] NeedsDocumentation =
    [
        new(new(@"(ny|nye|nytt|byttet|skiftet|nylig)\s+(\S+\s+)?(clutch|registerreim|reim|bremser|bremseskiver|klosser|batteri|girkasse|turbo|motor|dekk)", Opts), "Utført arbeid",
            "Selger sier at noe er byttet. Det er verdt mye hvis det er dokumentert.",
            "Har du kvittering eller arbeidsordre fra verkstedet på dette?"),
        new(new(@"full(t|stendig)? service(hefte|historikk)|fulgt serviceprogram|service (hos|fulgt) (merke)?verksted", Opts), "Servicehistorikk",
            "Full servicehistorikk er positivt, men bare hvis den kan dokumenteres.",
            "Kan jeg få se servicehistorikken (hefte eller utskrift) med dato og kilometerstand?"),
        new(new(@"\bgaranti\b|bruktbilgaranti", Opts), "Garanti",
            "Garanti er nevnt. Sjekk hva den dekker og hvor lenge den gjelder.",
            "Hvilken garanti gjelder, hva dekker den og når utløper den?"),
        new(new(@"én eier|en eier|1 eier|få eiere|norsk(solgt)? bil", Opts), "Eierhistorikk",
            "Eierhistorikk kan ikke kontrolleres i åpne registre ennå.",
            "Kan du vise vognkortet og eventuelt tidligere salgsdokumenter?"),
    ];

    private sealed record Topic(string Name, Regex Mentioned, string Explanation, string Question);

    private static readonly Topic[] ExpectedTopics =
    [
        new("Servicehistorikk", new(@"service|vedlikehold|verksted", Opts),
            "Annonsen sier ikke noe om service.", "Er bilen servicet etter serviceprogrammet, og kan jeg se dokumentasjonen?"),
        new("Skadehistorikk", new(@"skade|kollisjon|bulk|omlakk|krasj|ulykke", Opts),
            "Annonsen sier ikke om bilen har vært skadet.", "Har bilen vært skadet eller lakkert om?"),
        new("EU-kontroll", new(@"eu-?kontroll|eu-?godkjent|pkk", Opts),
            "Annonsen sier ikke når EU-kontrollen er tatt.", "Når ble bilen sist EU-godkjent, og ble det funnet avvik?"),
        new("Dekk", new(@"dekk|hjul", Opts),
            "Annonsen sier ikke noe om dekk.", "Følger det med sommer- og vinterhjul, og hvor mye mønster er det igjen?"),
        new("Antall eiere", new(@"eier", Opts),
            "Annonsen sier ikke hvor mange eiere bilen har hatt.", "Hvor mange eiere har bilen hatt, og hvor lenge har du eid den?"),
    ];

    public static AdTextSection Analyze(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return new AdTextSection(false, [],
                "Ingen annonsetekst er lagt inn. Lim inn teksten for å få røde flagg og spørsmål til selger.");
        }

        var findings = new List<AdFindingItem>();
        var (flags, _) = RedFlags.Find(text);
        foreach (var f in flags)
        {
            findings.Add(new("rodt_flagg", f.Text, Sentence(text, f.Index), f.Tip ?? f.Text, f.Question));
        }
        foreach (var p in NeedsDocumentation)
        {
            var m = p.Pattern.Match(text);
            if (m.Success) findings.Add(new("dokumenter", p.Topic, Sentence(text, m.Index), p.Explanation, p.Question));
        }
        var (_, positives) = RedFlags.Find(text);
        foreach (var p in positives)
        {
            findings.Add(new("positiv", p.Text, Sentence(text, p.Index), "Positivt hvis det stemmer. Be om dokumentasjon.", null));
        }
        foreach (var p in Unclear)
        {
            var m = p.Pattern.Match(text);
            if (m.Success) findings.Add(new("uklar", p.Topic, Sentence(text, m.Index), p.Explanation, p.Question));
        }
        foreach (var t in ExpectedTopics.Where(t => !t.Mentioned.IsMatch(text)))
        {
            findings.Add(new("mangler", t.Name, null, t.Explanation, t.Question));
        }

        return new AdTextSection(true, findings,
            "Funnene bygger på faste regler for norske bilannonser. Alt i annonsen er selgers påstander og er ikke kontrollert.");
    }

    /// <summary>Hele setningen rundt et treff, ordrett fra annonsen.</summary>
    public static string Sentence(string text, int index)
    {
        var start = index;
        while (start > 0 && !IsBoundary(text, start - 1)) start--;
        var end = index;
        while (end < text.Length && !IsBoundary(text, end)) end++;
        if (end < text.Length && text[end] is '.' or '!' or '?') end++;
        var sentence = text[start..end].Trim();
        return sentence.Length <= 240 ? sentence : sentence[..237].TrimEnd() + " …";
    }

    private static bool IsBoundary(string text, int i) =>
        text[i] is '\n' or '!' or '?' ||
        // Punktum avslutter setningen, men ikke i tall (189.000) eller forkortelser som «ca.».
        (text[i] == '.' && (i + 1 >= text.Length || char.IsWhiteSpace(text[i + 1])) && !EndsWithAbbreviation(text, i));

    private static bool EndsWithAbbreviation(string text, int dot)
    {
        var start = dot;
        while (start > 0 && char.IsLetter(text[start - 1])) start--;
        return AbbreviationPattern().IsMatch(text[start..dot]);
    }

    [GeneratedRegex(@"^(ca|bl|inkl|evt|mv|osv|mnd|kr|nr|f|t)$", RegexOptions.IgnoreCase)]
    private static partial Regex AbbreviationPattern();
}
