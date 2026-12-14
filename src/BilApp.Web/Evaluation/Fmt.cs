using System.Globalization;

namespace BilApp.Web.Evaluation;

/// <summary>Norsk formatering av beløp og kilometer.</summary>
public static class Fmt
{
    public static readonly CultureInfo Nb = CultureInfo.GetCultureInfo("nb-NO");

    public static string Num(double n) =>
        Math.Round(n).ToString("#,0", Nb).Replace(' ', ' ').Replace(' ', ' ');

    public static string Kr(double n) => $"{Num(n)} kr";
    public static string Km(double n) => $"{Num(n)} km";
    public static string Pct(double fraction) => $"{Math.Round(fraction * 100).ToString(Nb)} %";
    public static string Dec(double n) => n.ToString("0.0", Nb);

    public static int RoundTo(double x, int step) => (int)(Math.Round(x / step, MidpointRounding.AwayFromZero) * step);
}
