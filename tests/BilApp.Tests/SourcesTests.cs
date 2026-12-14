using System.Net;
using System.Text.Json;
using BilApp.Web.Sources;

namespace BilApp.Tests;

public class SourcesTests
{
    [Fact]
    public void GodtarBareFinnLenker()
    {
        Assert.NotNull(FinnClient.ValidateUrl("https://www.finn.no/mobility/item/123"));
        Assert.Throws<UserFacingException>(() => FinnClient.ValidateUrl("https://evil.example/finn.no"));
        Assert.Throws<UserFacingException>(() => FinnClient.ValidateUrl("http://www.finn.no/x"));
        Assert.Throws<UserFacingException>(() => FinnClient.ValidateUrl("ikke en lenke"));
    }

    [Fact]
    public void TolkerFinnLignendeSide()
    {
        const string html = """
            <html><head><meta property="og:title" content="Volkswagen Golf 1.4 TSI"></head><body>
            <dl><dt>Modellår</dt><dd>2017</dd><dt>Kilometerstand</dt><dd>120&nbsp;000 km</dd>
            <dt>Drivstoff</dt><dd>Bensin</dd><dt>Girkasse</dt><dd>Automat</dd></dl>
            <div>Totalpris</div><div>189 900 kr</div>
            <h2>Beskrivelse</h2><p>Pen bil. Selges som den står.</p><h2>Kontakt</h2></body></html>
            """;
        var d = FinnParser.Parse(html);
        Assert.Equal("Volkswagen", d.Make);
        Assert.Equal("Golf 1.4 TSI", d.Model);
        Assert.Equal(2017, d.Year);
        Assert.Equal(120000, d.Km);
        Assert.Equal(189900, d.Price);
        Assert.Equal("Bensin", d.Fuel);
        Assert.Equal("Automat", d.Gearbox);
        Assert.Contains("Selges som den står", d.Description);
    }

    [Fact]
    public void PrivatannonseGirPrisPlussOmregistrering()
    {
        // Slik ser prisdelen ut i en privat FINN-annonse (desember 2026).
        const string html = """
            <div><span>Omregistrering</span><span>1 942 kr</span><span>(avgifter)</span></div>
            <div><span>Pris ekskl. omreg.</span><span>35 000 kr</span></div>
            <dl><dt>Merke</dt><dd>Volkswagen</dd><dt>Modell</dt><dd>Passat</dd>
            <dt>Modellår</dt><dd>2014</dd><dt>Kilometerstand</dt><dd>213 502 km</dd></dl>
            """;
        var d = FinnParser.Parse(html);
        Assert.Equal(36942, d.Price);
        Assert.Equal(213502, d.Km);
        Assert.Equal("Passat", d.Model);
    }

    [Theory]
    [InlineData("<div>Pris ekskl. omregistrering: 35 000 kr</div><div>Omregistrering: 1 942 kr</div>", 36942)]
    [InlineData("<div>Pris ekskl. omregistrering: 35 000 kr</div>", 35000)]
    [InlineData("<div>Pris ekskl. omregistrering</div><div>35 000 kr</div><div>Omregistrering</div><div>1 942 kr</div>", 36942)]
    public void FullEtikettTellerIkkePrisenToGanger(string html, int expected) =>
        Assert.Equal(expected, FinnParser.Parse(html).Price);

    [Fact]
    public void PrisUtenOmregistreringBrukesAlene()
    {
        var d = FinnParser.Parse("<div>Pris ekskl. omreg.</div><div>120 000 kr</div>");
        Assert.Equal(120000, d.Price);
    }

    [Fact]
    public void ModellaarBlirIkkeLestSomModell()
    {
        const string html = "<dl><dt>Merke</dt><dd>Volkswagen</dd><dt>Modellår</dt><dd>2017</dd><dt>Modell</dt><dd>Golf</dd></dl>";
        var d = FinnParser.Parse(html);
        Assert.Equal("Volkswagen", d.Make);
        Assert.Equal("Golf", d.Model);
        Assert.Equal(2017, d.Year);
    }

    [Fact]
    public async Task FolgerIkkeVideresendingUtAvFinn()
    {
        var handler = new StubHandler(req => req.RequestUri!.Host == "www.finn.no"
            ? Redirect("https://evil.example/steal")
            : throw new InvalidOperationException("Skulle aldri kontaktet andre nettsteder"));
        var client = new FinnClient(new HttpClient(handler));
        var e = await Assert.ThrowsAsync<UserFacingException>(() => client.FetchAsync("https://www.finn.no/mobility/item/1", default));
        Assert.Contains("annet nettsted", e.Message);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task FolgerVideresendingInnenforFinn()
    {
        var handler = new StubHandler(req => req.RequestUri!.AbsolutePath == "/gammel"
            ? Redirect("/ny")
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<meta property=\"og:title\" content=\"Tesla Model 3\">") });
        var client = new FinnClient(new HttpClient(handler));
        var d = await client.FetchAsync("https://www.finn.no/gammel", default);
        Assert.Equal("Tesla", d.Make);
        Assert.Equal(2, handler.Calls);
    }

    [Fact]
    public void TolkerSvarFraVegvesenet()
    {
        const string json = """
            { "kjoretoydataListe": [{
              "godkjenning": {
                "forstegangsGodkjenning": { "forstegangRegistrertDato": "2015-03-10" },
                "tekniskGodkjenning": { "tekniskeData": {
                  "generelt": { "merke": [{ "merke": "VOLKSWAGEN" }], "handelsbetegnelse": ["GOLF"] },
                  "motorOgDrivverk": { "motor": [{ "drivstoff": [{ "drivstoffKode": { "kodeNavn": "Diesel" }, "maksNettoEffekt": 110 }] }] }
                } }
              },
              "forstegangsregistrering": { "registrertForstegangNorgeDato": "2018-06-01" },
              "periodiskKjoretoyKontroll": { "kontrollfrist": "2027-05-31", "sistGodkjent": "2025-05-02" }
            }] }
            """;
        var v = VegvesenClient.Parse(JsonDocument.Parse(json).RootElement, "AB12345");
        Assert.Equal("VOLKSWAGEN", v.Make);
        Assert.Equal("GOLF", v.Model);
        Assert.Equal(2015, v.Year);
        Assert.Equal("Diesel", v.Fuel);
        Assert.True(v.Imported);
        Assert.Equal("2027-05-31", v.InspectionDeadline);
        Assert.Equal(150, v.Horsepower);
    }

    [Fact]
    public void NormalisererRegistreringsnummer()
    {
        Assert.Equal("AB12345", VegvesenClient.NormalizeRegnr("ab 12345"));
        Assert.Throws<UserFacingException>(() => VegvesenClient.NormalizeRegnr("hei"));
    }

    private static HttpResponseMessage Redirect(string location)
    {
        var r = new HttpResponseMessage(HttpStatusCode.Found);
        r.Headers.Location = new Uri(location, UriKind.RelativeOrAbsolute);
        return r;
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(respond(request));
        }
    }
}
