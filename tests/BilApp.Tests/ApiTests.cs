using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;

namespace BilApp.Tests;

/// <summary>Tester hele appen i minnet: innlogging, beskyttede sider og API.</summary>
public class ApiTests : IClassFixture<ApiTests.Factory>
{
    public sealed class Factory : WebApplicationFactory<Program>
    {
        private readonly string _db = Path.Combine(Path.GetTempPath(), $"bilapp-test-{Guid.NewGuid():N}.db");

        protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder) =>
            builder.UseSetting("ConnectionStrings:Default", $"Data Source={_db}")
                .ConfigureServices((_, services) => services.AddDataProtection().UseEphemeralDataProtectionProvider());

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.Delete(_db);
        }
    }

    private readonly Factory _factory;

    public ApiTests(Factory factory) => _factory = factory;

    private HttpClient Client() => _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    [Theory]
    [InlineData("/")]
    [InlineData("/priser")]
    [InlineData("/logg-inn")]
    public async Task AapneSiderKanVisesUtenInnlogging(string path)
    {
        var res = await Client().GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Contains("text/html", res.Content.Headers.ContentType?.ToString());
    }

    [Fact]
    public async Task VurderingssidenKreverInnlogging()
    {
        var res = await Client().GetAsync("/vurder");
        Assert.Equal(HttpStatusCode.Redirect, res.StatusCode);
        Assert.StartsWith("/logg-inn", res.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task HtmlFilnavnGirIkkeOmveiRundtInnloggingen()
    {
        var res = await Client().GetAsync("/vurder.html");
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    [Fact]
    public async Task ApiKreverInnlogging()
    {
        var res = await Client().PostAsJsonAsync("/api/evaluate", new { make = "VW" });
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task RegistrerLoggInnOgVurder()
    {
        var client = Client();
        var email = $"test-{Guid.NewGuid():N}@eksempel.no";
        const string password = "hemmelig123";

        var reg = await client.PostAsJsonAsync("/api/auth/register", new { email, password });
        Assert.Equal(HttpStatusCode.OK, reg.StatusCode);

        var login = await client.PostAsJsonAsync("/api/auth/login?useCookies=true", new { email, password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var cookie = login.Headers.GetValues("Set-Cookie").First(c => c.StartsWith("bilapp.auth="));
        client.DefaultRequestHeaders.Add("Cookie", cookie.Split(';')[0]);

        var me = await client.GetFromJsonAsync<Me>("/api/me");
        Assert.True(me!.LoggedIn);
        Assert.Equal(email, me.Email);

        var page = await client.GetAsync("/vurder");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);

        var loginPage = await client.GetAsync("/logg-inn");
        Assert.Equal(HttpStatusCode.Redirect, loginPage.StatusCode);

        var eval = await client.PostAsJsonAsync("/api/evaluate", new { make = "Toyota", model = "RAV4", year = "2019", km = "90 000", price = "200 000" });
        Assert.Equal(HttpStatusCode.OK, eval.StatusCode);
        var body = await eval.Content.ReadFromJsonAsync<Evaluation>();
        Assert.True(body!.Ok);
        Assert.InRange(body.Score!.Total, 1, 10);
    }

    [Fact]
    public async Task SvaktPassordBlirAvvist()
    {
        var res = await Client().PostAsJsonAsync("/api/auth/register", new { email = "svak@eksempel.no", password = "kort" });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task FeilPassordGir401()
    {
        var res = await Client().PostAsJsonAsync("/api/auth/login?useCookies=true", new { email = "finnes.ikke@eksempel.no", password = "feilfeil123" });
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    private async Task<HttpClient> LoggedIn(string password = "hemmelig123")
    {
        var client = Client();
        var email = $"test-{Guid.NewGuid():N}@eksempel.no";
        await client.PostAsJsonAsync("/api/auth/register", new { email, password });
        var login = await client.PostAsJsonAsync("/api/auth/login?useCookies=true", new { email, password });
        var cookie = login.Headers.GetValues("Set-Cookie").First(c => c.StartsWith("bilapp.auth="));
        client.DefaultRequestHeaders.Add("Cookie", cookie.Split(';')[0]);
        return client;
    }

    private static readonly object Car = new { make = "Toyota", model = "RAV4", year = "2019", km = "90 000", price = "200 000", fuel = "hybrid", gearbox = "automat" };

    [Fact]
    public async Task VurderingLagresOgKanHentesListesOgSlettes()
    {
        var client = await LoggedIn();
        var eval = await (await client.PostAsJsonAsync("/api/evaluate", Car)).Content.ReadFromJsonAsync<Evaluation>();
        Assert.NotNull(eval!.Id);

        var list = await client.GetFromJsonAsync<List<ListItem>>("/api/reports");
        var item = Assert.Single(list!);
        Assert.Equal("Toyota RAV4 (2019)", item.Title);

        var saved = await client.GetFromJsonAsync<Saved>($"/api/reports/{eval.Id}");
        Assert.Equal(eval.Score!.Total, saved!.Report.Score!.Total);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/reports/{eval.Id}")).StatusCode);
        Assert.Empty((await client.GetFromJsonAsync<List<ListItem>>("/api/reports"))!);
    }

    [Fact]
    public async Task AndreBrukereSerIkkeRapporten()
    {
        var owner = await LoggedIn();
        var eval = await (await owner.PostAsJsonAsync("/api/evaluate", Car)).Content.ReadFromJsonAsync<Evaluation>();
        var other = await LoggedIn();
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/reports/{eval!.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"/api/reports/{eval.Id}")).StatusCode);
    }

    [Fact]
    public async Task SlettKontoKreverPassordOgFjernerRapporter()
    {
        var client = await LoggedIn();
        await client.PostAsJsonAsync("/api/evaluate", Car);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/account/delete", new { password = "feil" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/account/delete", new { password = "hemmelig123" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/reports")).StatusCode);
    }

    [Fact]
    public async Task BrukTellesMenBetalingErIkkeSattOpp()
    {
        var client = await LoggedIn();
        await client.PostAsJsonAsync("/api/evaluate", Car);
        var billing = await client.GetFromJsonAsync<Billing>("/api/billing");
        Assert.Equal(1, billing!.UsedThisMonth);
        Assert.False(billing.PaymentAvailable);
        var checkout = await client.PostAsJsonAsync("/api/billing/checkout", new { plan = "enkel" });
        Assert.Equal(HttpStatusCode.NotImplemented, checkout.StatusCode);
    }

    [Fact]
    public async Task GoogleUtenOppsettSenderTilbakeTilInnlogging()
    {
        var res = await Client().GetAsync("/api/auth/google");
        Assert.Equal(HttpStatusCode.Redirect, res.StatusCode);
        Assert.Equal("/logg-inn?feil=google", res.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task InnloggingBeholderAdressenMedId()
    {
        var res = await Client().GetAsync("/rapport?id=abc");
        Assert.Equal("/logg-inn?retur=%2Frapport%3Fid%3Dabc", res.Headers.Location?.OriginalString);
    }

    [Theory]
    [InlineData("/glemt-passord")]
    [InlineData("/nytt-passord")]
    public async Task PassordsiderErAapne(string path) =>
        Assert.Equal(HttpStatusCode.OK, (await Client().GetAsync(path)).StatusCode);

    [Fact]
    public async Task AiErAvUtenNokkelMenRapportenVirker()
    {
        var client = await LoggedIn();
        var eval = await (await client.PostAsJsonAsync("/api/evaluate", Car)).Content.ReadFromJsonAsync<Evaluation>();
        var res = await client.PostAsJsonAsync("/api/ai/explain", new { reportId = eval!.Id });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, res.StatusCode);
        var other = await LoggedIn();
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync("/api/ai/explain", new { reportId = eval.Id })).StatusCode);
    }

    [Theory]
    [InlineData("/eksempelrapport")]
    [InlineData("/sporsmal")]
    [InlineData("/kontakt")]
    [InlineData("/personvern")]
    [InlineData("/vilkar")]
    public async Task OffentligeSiderVises(string path) =>
        Assert.Equal(HttpStatusCode.OK, (await Client().GetAsync(path)).StatusCode);

    [Fact]
    public async Task BetalingssidenKreverInnlogging() =>
        Assert.Equal(HttpStatusCode.Redirect, (await Client().GetAsync("/betaling")).StatusCode);

    [Fact]
    public async Task EksempelrapportenErGratisOgFullstendig()
    {
        var res = await Client().GetFromJsonAsync<Evaluation>("/api/example-report");
        Assert.True(res!.Ok);
        Assert.InRange(res.Score!.Total, 1, 10);
    }

    public async Task SlettetRapportGirIkkeVurderingenTilbake()
    {
        var client = await LoggedIn();
        var eval = await (await client.PostAsJsonAsync("/api/evaluate", Car)).Content.ReadFromJsonAsync<Evaluation>();
        await client.DeleteAsync($"/api/reports/{eval!.Id}");
        Assert.Equal(1, (await client.GetFromJsonAsync<Billing>("/api/billing"))!.UsedThisMonth);
    }

    [Fact]
    public async Task BearerInnloggingErSlaattAv()
    {
        var res = await Client().PostAsJsonAsync("/api/auth/login", new { email = "a@eksempel.no", password = "hemmelig123" });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Client().PostAsJsonAsync("/api/auth/refresh", new { refreshToken = "x" })).StatusCode);
    }

    [Fact]
    public async Task ByttPassordKreverNaavaerende()
    {
        var client = await LoggedIn();
        var wrong = await client.PostAsJsonAsync("/api/account/password", new { currentPassword = "feil", newPassword = "nyttpassord1" });
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        var ok = await client.PostAsJsonAsync("/api/account/password", new { currentPassword = "hemmelig123", newPassword = "nyttpassord1" });
        Assert.Equal(HttpStatusCode.NoContent, ok.StatusCode);
    }

    [Theory]
    [InlineData("/vurder", "/vurder")]
    [InlineData("/rapport?id=1", "/rapport?id=1")]
    [InlineData("//evil.no", "/vurder")]
    [InlineData("/\t/evil.no", "/vurder")]
    [InlineData("/\\evil.no", "/vurder")]
    [InlineData("https://evil.no", "/vurder")]
    public void ReturAdresseMaaVaereLokal(string input, string expected) =>
        Assert.Equal(expected, BilApp.Web.Auth.AccountEndpoints.SafeReturn(input.Replace("\\t", "\t")));

    private sealed record ListItem(Guid Id, string Title, double Score);
    private sealed record Saved(Guid Id, Evaluation Report);
    private sealed record Billing(int UsedThisMonth, bool PaymentAvailable);
    private sealed record Me(bool LoggedIn, string? Email);
    private sealed record Evaluation(bool Ok, Guid? Id, ScoreDto? Score);
    private sealed record ScoreDto(double Total);
}
