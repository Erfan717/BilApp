using System.Text.RegularExpressions;

namespace BilApp.Web.Evaluation;

public static partial class Parsing
{
    /// <summary>
    /// Leser heltall i norske formater: «189 000», «189.000», «189 000,00 kr», «189 000,-», «120 000 km».
    /// </summary>
    public static int? ToNumber(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var s = UnitRegex().Replace(value, "");
        s = WholeKronerSuffix().Replace(s, "");
        s = WhitespaceRegex().Replace(s, "");
        s = DecimalPart().Replace(s, "");
        if (!GroupedInteger().IsMatch(s)) return null;
        return long.TryParse(s.Replace(".", "").Replace(",", ""), out var n) && n <= int.MaxValue ? (int)n : null;
    }

    public static string NormalizeFuel(string? fuel)
    {
        var f = (fuel ?? "").Trim().ToLowerInvariant();
        if (f.Length == 0) return "";
        if (f.Contains("hybrid") || f.Contains('+') || f is "phev" or "ladbar") return "hybrid";
        if (f.StartsWith("el") || f == "electric") return "elektrisk";
        if (f.Contains("diesel")) return "diesel";
        if (f.Contains("bensin") || f is "petrol" or "gasoline") return "bensin";
        return f;
    }

    public static string NormalizeGearbox(string? gearbox)
    {
        var g = (gearbox ?? "").Trim().ToLowerInvariant();
        if (g.StartsWith("auto")) return "automat";
        if (g.StartsWith("man")) return "manuell";
        return g;
    }

    public static List<int> ParseComparables(string? input) =>
        SeparatorRegex().Split(input ?? "")
            .Select(ToNumber)
            .Where(n => n is > 1000)
            .Select(n => n!.Value)
            .ToList();

    [GeneratedRegex(@"kr|km|nok", RegexOptions.IgnoreCase)] private static partial Regex UnitRegex();
    [GeneratedRegex(@",-\s*$")] private static partial Regex WholeKronerSuffix();
    [GeneratedRegex(@"\s")] private static partial Regex WhitespaceRegex();
    [GeneratedRegex(@"[,.]\d{1,2}$")] private static partial Regex DecimalPart();
    [GeneratedRegex(@"^\d+([.,]\d{3})*$")] private static partial Regex GroupedInteger();
    [GeneratedRegex(@"[\n;]+")] private static partial Regex SeparatorRegex();
}
