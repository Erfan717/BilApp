using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BilApp.Web.Ai;
using BilApp.Web.Evaluation;
using BilApp.Web.Sources;
using Microsoft.Extensions.Configuration;

namespace BilApp.Tests;

public class AiServiceTests
{
    /// <summary>Svarer som OpenAI Responses API med <paramref name="json"/> som modellens tekst.</summary>
    private sealed class Reply(object json) : HttpMessageHandler
    {
        public string? LastBody;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            LastBody = await request.Content!.ReadAsStringAsync(ct);
            var text = JsonSerializer.Serialize(json);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { status = "completed", output = new[] {
                    new { type = "message", content = new[] { new { type = "output_text", text } } } } })
            };
        }
    }

    private static OpenAiService Service(object json, out Reply handler)
    {
        handler = new Reply(json);
        return new(new HttpClient(handler),
            new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["OPENAI_API_KEY"] = "test" }).Build());
    }

    private static OpenAiService Quote(string quote) =>
        Service(new { findings = new[] { new { topic = "service", quote } } }, out _);

    private static readonly CarReport Report = Evaluator.Evaluate(
        new CarInput { Make = "Toyota", Model = "RAV4", Year = "2019", Km = "90000", Price = "249000", Fuel = "hybrid", Gearbox = "automat" },
        new DateTime(2026, 12, 13));

    [Fact]
    public async Task ReturnsOriginalQuote()
    {
        var result = await Quote("Siste service i mai").ReviewAdAsync("Siste service i mai.", default);
        Assert.Equal("Siste service i mai", Assert.Single(result).Quote);
    }

    [Fact]
    public async Task RejectsInventedQuote() =>
        await Assert.ThrowsAsync<UserFacingException>(() => Quote("Full servicehistorikk").ReviewAdAsync("Pen bil.", default));

    [Fact]
    public async Task RejectsLongInput() =>
        await Assert.ThrowsAsync<UserFacingException>(() => Quote("test").ReviewAdAsync(new string('a', 6001), default));

    [Fact]
    public async Task ForklaringMedTallFraRapportenGodtas()
    {
        var market = Fmt.Num(Report.Price!.MarketValue);
        var ai = Service(new { text = $"Bilen får {Fmt.Dec(Report.Score!.Total)} av 10. Markedsverdien er anslått til {market} kr." }, out var handler);
        var text = await ai.ExplainReportAsync(Report, default);
        Assert.Contains(market, text);
        // Grunnlaget AI får, kommer fra vår egen beregning.
        Assert.Contains("estimert markedsverdi", handler.LastBody);
    }

    [Fact]
    public async Task ForklaringMedOppfunneTallForkastes()
    {
        var ai = Service(new { text = "Denne modellen har 37 % høyere feilrate enn snittet, og reparasjoner koster ofte 18 500 kr." }, out _);
        await Assert.ThrowsAsync<UserFacingException>(() => ai.ExplainReportAsync(Report, default));
    }

    [Fact]
    public async Task SelgermeldingBeholderTalleneFraUtkastet()
    {
        const string draft = "Hei! Jeg kan tilby 200 000 kr for bilen.";
        var ok = Service(new { text = "Hei, jeg er interessert og kan tilby 200 000 kr." }, out _);
        Assert.Contains("200 000", await ok.PolishSellerMessageAsync(Report, draft, default));
        var changed = Service(new { text = "Hei, jeg kan tilby 190 000 kr." }, out _);
        await Assert.ThrowsAsync<UserFacingException>(() => changed.PolishSellerMessageAsync(Report, draft, default));
    }

    [Fact]
    public async Task AvslaattAiSierFraTydelig()
    {
        var e = await Assert.ThrowsAsync<UserFacingException>(() => new DisabledAiService().ExplainReportAsync(Report, default));
        Assert.Equal(503, e.StatusCode);
    }

    [Theory]
    [InlineData("249 000 kr", "249000")]
    [InlineData("249.000", "249000")]
    [InlineData("7,5 av 10", "7.5")]
    [InlineData("12,0 %", "12")]
    public void TallNormaliseres(string text, string expected) => Assert.Contains(expected, NumberGuard.Numbers(text));

    private static readonly CarInput Input = new()
    {
        Make = "Toyota", Model = "RAV4", Year = "2019", Km = "90000", Price = "249000", Fuel = "hybrid", Gearbox = "automat",
        Description = "Pen bil. Selges som den står.",
    };

    private static object Assessment(string summary, string opinion = "for_lavt") => new
    {
        summary, price_opinion = opinion, price_reason = "Populær modell med god etterspørsel.",
        concerns = new[] { new { title = "Selges som den står", reason = "Det blir vanskeligere å klage." } },
        questions = new[] { "Har bilen fulgt serviceprogrammet?" },
    };

    [Fact]
    public async Task AiVurderingLeserSvaret()
    {
        var a = await Service(Assessment("Greit kjøp hvis servicen er i orden."), out var h).AssessAsync(Report, Input, default);
        Assert.Equal("for_lavt", a.PriceOpinion);
        Assert.Single(a.Concerns);
        Assert.Single(a.Questions);
        Assert.Contains("Pen bil. Selges som den st", h.LastBody); // annonseteksten er med i grunnlaget
    }

    [Fact]
    public async Task AiVurderingMedOppdiktedeTallForkastes() =>
        await Assert.ThrowsAsync<UserFacingException>(() =>
            Service(Assessment("Bilen er verdt 312 345 kr."), out _).AssessAsync(Report, Input, default));

    [Fact]
    public async Task UkjentPrisvurderingBlirUsikker()
    {
        var a = await Service(Assessment("Greit kjøp.", "kjempebra"), out _).AssessAsync(Report, Input, default);
        Assert.Equal("usikker", a.PriceOpinion);
    }

    [Fact]
    public async Task AiVurderingUtenNokkelErAvslaatt() =>
        await Assert.ThrowsAsync<UserFacingException>(() => new DisabledAiService().AssessAsync(Report, Input, default));
}
