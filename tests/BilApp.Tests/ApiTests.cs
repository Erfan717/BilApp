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

    private sealed record Me(bool LoggedIn, string? Email);
    private sealed record Evaluation(bool Ok, ScoreDto? Score);
    private sealed record ScoreDto(double Total);
}
