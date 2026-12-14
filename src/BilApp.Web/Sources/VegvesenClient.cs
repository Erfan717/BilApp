using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using BilApp.Web.Evaluation;

namespace BilApp.Web.Sources;

/// <summary>
/// Oppslag i Statens vegvesens åpne API for tekniske kjøretøyopplysninger.
/// Krever gratis API-nøkkel (konfigurasjon «Vegvesen:ApiKey» eller miljøvariabel VEGVESEN_API_KEY).
/// Eierhistorikk finnes ikke i det åpne API-et; det krever et eget API og avtale med Vegvesenet.
/// </summary>
public sealed partial class VegvesenClient(HttpClient http, IConfiguration config)
{
    public const string BaseUrl = "https://akfell-datautlevering.atlas.vegvesen.no/enkeltoppslag/kjoretoydata";

    [GeneratedRegex(@"^[A-ZÆØÅ]{1,2}\d{3,5}$")]
    private static partial Regex PlatePattern();

    public static string NormalizeRegnr(string? raw)
    {
        var r = Evaluator.NormalizePlate(raw);
        if (!PlatePattern().IsMatch(r)) throw new UserFacingException("Ugyldig registreringsnummer (f.eks. AB12345).");
        return r;
    }

    public async Task<VehicleInfo> LookupAsync(string? regnr, CancellationToken ct)
    {
        var apiKey = config["Vegvesen:ApiKey"] ?? config["VEGVESEN_API_KEY"];
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new UserFacingException("Vegvesen-oppslag er ikke satt opp (mangler VEGVESEN_API_KEY).", 501);

        var plate = NormalizeRegnr(regnr);
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{BaseUrl}?kjennemerke={Uri.EscapeDataString(plate)}");
        request.Headers.TryAddWithoutValidation("SVV-Authorization", $"Apikey {apiKey}");
        request.Headers.Accept.ParseAdd("application/json");
        using var response = await http.SendAsync(request, ct);

        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.NoContent)
            throw new UserFacingException("Fant ikke kjøretøyet.");
        if (!response.IsSuccessStatusCode)
            throw new UserFacingException($"Vegvesenet svarte med status {(int)response.StatusCode}.");

        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        return Parse(doc.RootElement, plate);
    }

    public static VehicleInfo Parse(JsonElement root, string plate)
    {
        if (!TryPath(root, out var k, "kjoretoydataListe", 0))
            throw new UserFacingException("Fant ikke kjøretøyet.");

        TryPath(k, out var generelt, "godkjenning", "tekniskGodkjenning", "tekniskeData", "generelt");
        TryPath(k, out var motor, "godkjenning", "tekniskGodkjenning", "tekniskeData", "motorOgDrivverk");

        var firstNorway = Str(k, "forstegangsregistrering", "registrertForstegangNorgeDato");
        var firstAnywhere = Str(k, "godkjenning", "forstegangsGodkjenning", "forstegangRegistrertDato");
        var yearSource = firstAnywhere ?? firstNorway;
        int? year = yearSource is { Length: >= 4 } && int.TryParse(yearSource[..4], out var y) ? y : null;

        return new VehicleInfo
        {
            Regnr = plate,
            Make = Str(generelt, "merke", 0, "merke") ?? "",
            Model = Str(generelt, "handelsbetegnelse", 0) ?? "",
            Year = year,
            Fuel = Str(motor, "motor", 0, "drivstoff", 0, "drivstoffKode", "kodeNavn") ?? "",
            Gearbox = Str(motor, "girkassetype", "kodeBeskrivelse") ?? Str(motor, "girkassetype", "kodeNavn") ?? "",
            FirstRegisteredNorway = firstNorway,
            FirstRegistered = firstAnywhere,
            Imported = firstNorway is { Length: >= 7 } && firstAnywhere is { Length: >= 7 } && firstNorway[..7] != firstAnywhere[..7],
            InspectionDeadline = Str(k, "periodiskKjoretoyKontroll", "kontrollfrist"),
            LastApproved = Str(k, "periodiskKjoretoyKontroll", "sistGodkjent"),
            RegistrationStatus = Str(k, "registrering", "registreringsstatus", "kodeBeskrivelse"),
            PowerKw = TryPath(motor, out var kw, "motor", 0, "drivstoff", 0, "maksNettoEffekt") && kw.ValueKind == JsonValueKind.Number
                ? kw.GetDouble() : null,
        };
    }

    private static string? Str(JsonElement el, params object[] path) =>
        TryPath(el, out var v, path) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static bool TryPath(JsonElement el, out JsonElement result, params object[] path)
    {
        result = el;
        foreach (var step in path)
        {
            if (step is string name)
            {
                if (result.ValueKind != JsonValueKind.Object || !result.TryGetProperty(name, out result)) return false;
            }
            else if (step is int index)
            {
                if (result.ValueKind != JsonValueKind.Array || result.GetArrayLength() <= index) return false;
                result = result[index];
            }
        }
        return true;
    }
}
