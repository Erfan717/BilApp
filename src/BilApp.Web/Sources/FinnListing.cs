using System.Net;
using System.Text.RegularExpressions;
using BilApp.Web.Evaluation;

namespace BilApp.Web.Sources;

public sealed record FinnListing
{
    public string Title { get; init; } = "";
    public string Make { get; init; } = "";
    public string Model { get; init; } = "";
    public int? Year { get; init; }
    public int? Km { get; init; }
    public int? Price { get; init; }
    public string Fuel { get; init; } = "";
    public string Gearbox { get; init; } = "";
    public string Regnr { get; init; } = "";
    public string Equipment { get; init; } = "";
    public string Description { get; init; } = "";
}

/// <summary>Tolker HTML fra én FINN-annonse. Uten nettverk, så den er lett å teste.</summary>
public static partial class FinnParser
{
    private const RegexOptions Opts = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    public static string HtmlToText(string html)
    {
        var s = Regex.Replace(html, @"<script[\s\S]*?</script>", " ", Opts);
        s = Regex.Replace(s, @"<style[\s\S]*?</style>", " ", Opts);
        s = Regex.Replace(s, @"<(br|/p|/div|/li|/h\d|/dt|/dd|/tr)[^>]*>", "\n", Opts);
        s = Regex.Replace(s, @"<[^>]+>", " ");
        s = WebUtility.HtmlDecode(s);
        s = Regex.Replace(s, @"[ \t ]+", " ");
        s = Regex.Replace(s, @"\n\s*", "\n");
        return s.Trim();
    }

    public static FinnListing Parse(string html)
    {
        var text = HtmlToText(html);
        var title = Meta(html, "og:title");
        if (title.Length == 0) title = HtmlToText(Regex.Match(html, @"<title>([^<]*)</title>", Opts).Groups[1].Value);
        var ogDescription = Meta(html, "og:description");

        var price = ParsePrice(text);
        var km = Parsing.ToNumber(After(text, "Kilometerstand", @"([\d\s.]+)\s*km"));
        var year = Parsing.ToNumber(After(text, "Modellår", @"(\d{4})")) ?? Parsing.ToNumber(After(text, "Årsmodell", @"(\d{4})"));
        var fuel = After(text, "Drivstoff", @"([A-Za-zÆØÅæøå +-]+?)(?:\n|$)");
        var gearbox = After(text, "Girkasse", @"([A-Za-zÆØÅæøå]+)");
        var regnr = After(text, "Registreringsnummer", @"([A-Z]{2}\s?\d{4,5})").Replace(" ", "");
        var make = After(text, "Merke", @"([A-Za-zÆØÅæøå -]+?)(?:\n|$)");
        var model = After(text, "Modell", @"([^\n]+)");
        var equipment = Section(text, "Utstyr", ["Beskrivelse", "Om bilen", "Spesifikasjoner"]);
        var description = Section(text, "Beskrivelse", ["Utstyr", "Kontakt", "FINN-kode", "Annonsen"]);
        if (description.Length == 0) description = ogDescription;

        // Faller tilbake på tittelen (f.eks. «Volkswagen Golf 1.4 TSI») for merke og modell.
        if ((make.Length == 0 || model.Length == 0) && title.Length > 0)
        {
            var parts = Regex.Replace(title, @"\s*\|.*$", "").Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (make.Length == 0 && parts.Length > 0) make = parts[0];
            if (model.Length == 0 && parts.Length > 1)
            {
                var rest = parts.Skip(1);
                if (parts[0].Equals(make, StringComparison.OrdinalIgnoreCase) || make.Length == 0) model = string.Join(' ', rest);
            }
        }

        return new FinnListing
        {
            Title = title,
            Make = make,
            Model = model,
            Year = year,
            Km = km,
            Price = price,
            Fuel = fuel,
            Gearbox = gearbox,
            Regnr = regnr,
            Equipment = Truncate(equipment, 2000),
            Description = Truncate(description, 5000),
        };
    }

    private const string Amount = @"([\d\s.]+)\s*kr";

    // Forhandlere viser ofte «Totalpris». Private annonser viser «Pris ekskl. omreg.» og
    // «Omregistrering» hver for seg; da er det kjøperen betaler summen av de to.
    private static int? ParsePrice(string text)
    {
        var total = Parsing.ToNumber(After(text, "Totalpris", Amount));
        if (total is not null) return total;

        var withoutFee = Parsing.ToNumber(After(text, @"Pris ekskl\.? omreg(?:istrering)?\.?", Amount, isPattern: true));
        if (withoutFee is not null)
        {
            // «omregistrering» kan også stå i selve prisetiketten («Pris ekskl. omregistrering»), så den hoppes over.
            var fee = Parsing.ToNumber(After(text, @"(?<!ekskl\.?\s*)Omregistrering", Amount, isPattern: true)) ?? 0;
            return withoutFee + fee;
        }
        return Parsing.ToNumber(After(text, "Pris", Amount));
    }

    private static string Meta(string html, string prop)
    {
        var p = Regex.Escape(prop);
        var m = Regex.Match(html, $@"<meta[^>]+(?:property|name)=[""']{p}[""'][^>]*content=[""']([^""']*)[""']", Opts);
        if (!m.Success) m = Regex.Match(html, $@"<meta[^>]+content=[""']([^""']*)[""'][^>]*(?:property|name)=[""']{p}[""']", Opts);
        return m.Success ? HtmlToText(m.Groups[1].Value) : "";
    }

    // Etiketten må stå alene, så «Modell» ikke treffer «Modellår».
    private static string After(string text, string label, string valuePattern, bool isPattern = false)
    {
        var l = isPattern ? label : Regex.Escape(label);
        var m = Regex.Match(text, $@"(?<![A-Za-zÆØÅæøå]){l}(?![A-Za-zÆØÅæøå])\s*:?\s*{valuePattern}", Opts);
        return m.Success ? m.Groups[1].Value.Trim() : "";
    }

    private static string Section(string text, string start, string[] ends)
    {
        var m = Regex.Match(text, $@"(^|\n){Regex.Escape(start)}\s*\n", Opts);
        if (!m.Success) return "";
        var rest = text[(m.Index + m.Length)..];
        var end = rest.Length;
        foreach (var e in ends)
        {
            var j = Regex.Match(rest, $@"\n{Regex.Escape(e)}\b", Opts);
            if (j.Success && j.Index < end) end = j.Index;
        }
        return rest[..end].Trim();
    }

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max];
}
