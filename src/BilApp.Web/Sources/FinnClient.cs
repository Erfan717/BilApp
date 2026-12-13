using System.Net;

namespace BilApp.Web.Sources;

/// <summary>
/// Henter én FINN-annonse som brukeren selv har limt inn.
/// FINN har ikke åpent API, og vilkårene begrenser automatisert innhenting. Derfor henter vi bare
/// den ene siden brukeren ber om, én gang, og brukeren må sjekke og rette feltene selv.
/// Ingen søk, ingen lagring, ingen massehenting.
/// </summary>
public sealed class FinnClient(HttpClient http)
{
    private const int MaxRedirects = 3;
    private static readonly HashSet<string> AllowedHosts = ["finn.no", "www.finn.no", "m.finn.no"];

    public static Uri ValidateUrl(string? raw)
    {
        if (!Uri.TryCreate((raw ?? "").Trim(), UriKind.Absolute, out var uri))
            throw new UserFacingException("Ugyldig lenke.");
        if (uri.Scheme != Uri.UriSchemeHttps || !AllowedHosts.Contains(uri.Host))
            throw new UserFacingException("Lenken må være en https-lenke til finn.no.");
        return uri;
    }

    public async Task<FinnListing> FetchAsync(string? rawUrl, CancellationToken ct)
    {
        var url = ValidateUrl(rawUrl);
        // HttpClient er satt opp uten automatisk videresending. Vi følger selv, og bare innenfor finn.no.
        for (var hops = 0; ; hops++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.UserAgent.ParseAdd("BilApp-prototype/0.1 (enkeltoppslag)");
            request.Headers.AcceptLanguage.ParseAdd("nb-NO");
            using var response = await http.SendAsync(request, ct);

            var status = (int)response.StatusCode;
            if (status is >= 300 and < 400)
            {
                var location = response.Headers.Location;
                if (location is null || hops >= MaxRedirects)
                    throw new UserFacingException("FINN sendte oss videre for mange ganger.");
                var next = location.IsAbsoluteUri ? location : new Uri(url, location);
                if (next.Scheme != Uri.UriSchemeHttps || !AllowedHosts.Contains(next.Host))
                    throw new UserFacingException("FINN sendte oss videre til et annet nettsted.");
                url = next;
                continue;
            }
            if (!response.IsSuccessStatusCode)
                throw new UserFacingException($"FINN svarte med status {status}.");

            var html = await response.Content.ReadAsStringAsync(ct);
            return FinnParser.Parse(html);
        }
    }
}

/// <summary>Feil med en melding som er trygg å vise brukeren.</summary>
public class UserFacingException(string message, int statusCode = 400) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}
