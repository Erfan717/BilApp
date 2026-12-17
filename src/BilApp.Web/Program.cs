using BilApp.Web.Ai;
using BilApp.Web.Auth;
using BilApp.Web.Billing;
using BilApp.Web.Reports;
using BilApp.Web.Evaluation;
using BilApp.Web.Sources;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// --- Brukere og innlogging -------------------------------------------------
var connectionString = builder.Configuration.GetConnectionString("Default") ?? "Data Source=data/bilapp.db";
EnsureDataDirectory(connectionString);
builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlite(connectionString));
builder.Services.AddAuthorization();
builder.Services.AddIdentityApiEndpoints<IdentityUser>(o =>
    {
        o.User.RequireUniqueEmail = true;
        o.Password.RequiredLength = 8;
        o.Password.RequireNonAlphanumeric = false;
        o.Password.RequireUppercase = false;
        o.Password.RequireLowercase = true;
        o.Password.RequireDigit = true;
        o.Lockout.MaxFailedAccessAttempts = 5;
    })
    .AddEntityFrameworkStores<AppDbContext>();
// Sjekk innloggingen mot databasen ved hver forespørsel, så slettede kontoer og byttede passord logges ut med en gang.
builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.Zero);
// Ingen e-posttjeneste ennå: lenker for nytt passord skrives til loggen.
builder.Services.AddSingleton<IEmailSender<IdentityUser>, LoggingEmailSender>();
// Google-innlogging slås på når klient-id og hemmelighet er satt (Authentication:Google:ClientId / ClientSecret).
if (AccountEndpoints.GoogleEnabled(builder.Configuration))
{
    builder.Services.AddAuthentication().AddGoogle(AccountEndpoints.GoogleScheme, o =>
    {
        o.ClientId = builder.Configuration["Authentication:Google:ClientId"]!;
        o.ClientSecret = builder.Configuration["Authentication:Google:ClientSecret"]!;
        o.SignInScheme = IdentityConstants.ExternalScheme;
        o.CallbackPath = "/api/auth/google/callback";
        o.AccessDeniedPath = "/logg-inn?feil=google";
    });
}
builder.Services.ConfigureApplicationCookie(o =>
{
    o.Cookie.Name = "bilapp.auth";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Lax;
    o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    o.ExpireTimeSpan = TimeSpan.FromDays(14);
    o.SlidingExpiration = true;
    // API-et svarer 401/403 i stedet for å sende brukeren videre til en innloggingsside.
    o.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = StatusCodes.Status401Unauthorized; return Task.CompletedTask; };
    o.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = StatusCodes.Status403Forbidden; return Task.CompletedTask; };
});

// --- Datakilder --------------------------------------------------------------
builder.Services.AddHttpClient<FinnClient>(c => c.Timeout = TimeSpan.FromSeconds(10))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddHttpClient<VegvesenClient>(c => c.Timeout = TimeSpan.FromSeconds(10));
// AI (forklaringer og tekst, aldri tall). OpenAI når OPENAI_API_KEY er satt, ellers av.
if (!string.IsNullOrWhiteSpace(builder.Configuration["OPENAI_API_KEY"]))
    builder.Services.AddHttpClient<IAiService, OpenAiService>(c => c.Timeout = TimeSpan.FromSeconds(35));
else
    builder.Services.AddSingleton<IAiService, DisabledAiService>();
// Heftelser og kilometerhistorikk krever avtaler vi ikke har ennå. Byttes ut når tilgangen er på plass.
builder.Services.AddSingleton<ILienRegistry, NotConfiguredLienRegistry>();
builder.Services.AddSingleton<IOdometerHistory, NotConfiguredOdometerHistory>();

// --- Betaling ----------------------------------------------------------------
// Ingen betalingsleverandør er valgt. Bytt ut NotConfiguredPaymentProvider når det er bestemt.
builder.Services.Configure<BillingOptions>(builder.Configuration.GetSection("Billing"));
builder.Services.AddSingleton<IPaymentProvider, NotConfiguredPaymentProvider>();
builder.Services.AddProblemDetails();

var app = builder.Build();

// Prototypen oppretter databasen selv. Når modellen begynner å endre seg, bør vi gå over til EF-migreringer.
using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<AppDbContext>().EnsureSchema();
}

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    // Ugyldig JSON o.l. er brukerens feil (400), ikke serverens (500).
    StatusCodeSelector = e => e is BadHttpRequestException bad ? bad.StatusCode : StatusCodes.Status500InternalServerError,
});

// Appen bruker bare informasjonskapsel. Bearer-tokens fra Identity-API-et sjekkes ikke mot sikkerhetsstempelet,
// så de ville overlevd sletting av konto og bytte av passord. Derfor slår vi dem av.
app.Use(async (ctx, next) =>
{
    var p = ctx.Request.Path.Value?.ToLowerInvariant();
    if (p == "/api/auth/refresh" ||
        (p == "/api/auth/login" && ctx.Request.Query["useCookies"] != "true" && ctx.Request.Query["useSessionCookies"] != "true"))
    {
        ctx.Response.StatusCode = StatusCodes.Status400BadRequest;
        await ctx.Response.WriteAsJsonAsync(new { error = "Bruk innlogging med informasjonskapsel." });
        return;
    }
    await next();
});

app.UseAuthentication();
app.UseAuthorization();

// Pene adresser (/vurder i stedet for /vurder.html), og vurderingssiden krever innlogging.
app.Use(async (ctx, next) =>
{
    var path = ctx.Request.Path.Value?.TrimEnd('/').ToLowerInvariant() ?? "";
    if (Pages.TryGetValue(path, out var page))
    {
        if (page.RequiresLogin && ctx.User.Identity?.IsAuthenticated != true)
        {
            ctx.Response.Redirect($"/logg-inn?retur={Uri.EscapeDataString(path + ctx.Request.QueryString)}");
            return;
        }
        if (page.RedirectIfLoggedIn is { } target && ctx.User.Identity?.IsAuthenticated == true)
        {
            ctx.Response.Redirect(target);
            return;
        }
        ctx.Request.Path = page.File;
    }
    else if (path.EndsWith(".html"))
    {
        // Ingen omvei rundt innloggingen via filnavnet.
        ctx.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }
    await next();
});

// Nettleseren skal alltid sjekke om filene er endret (ETag), så en ny versjon av designet
// aldri vises med gammel stilfil fra hurtigbufferen.
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx => ctx.Context.Response.Headers.CacheControl = "no-cache",
});

var api = app.MapGroup("/api");

// Innlogging: /api/auth/register, /api/auth/login?useCookies=true m.fl.
api.MapGroup("/auth").MapIdentityApi<IdentityUser>();

api.MapPost("/auth/logout", async (SignInManager<IdentityUser> signIn) =>
{
    await signIn.SignOutAsync();
    return Results.NoContent();
});

var finnEnabled = app.Configuration.GetValue<bool>("Finn:Enabled");
var googleEnabled = AccountEndpoints.GoogleEnabled(app.Configuration);
var emailEnabled = app.Configuration.GetValue<bool>("Email:Enabled");
api.MapGet("/me", (HttpContext ctx) => ctx.User.Identity?.IsAuthenticated == true
    ? Results.Ok(new { loggedIn = true, finnEnabled, aiEnabled = app.Services.GetRequiredService<IAiService>().Enabled, googleEnabled, emailEnabled, email = ctx.User.Identity.Name })
    : Results.Ok(new { loggedIn = false, finnEnabled, googleEnabled, emailEnabled, email = (string?)null }));

api.MapAccount(app.Configuration);

// Gratis eksempelrapport for forsiden. Fiktiv bil, ekte beregning.
api.MapGet("/example-report", () => Results.Ok(ExampleReport.Build(DateTime.Now)));

var secured = api.MapGroup("").RequireAuthorization();

secured.MapReports();

secured.MapPost("/ad-review", async (AdRequest req, IAiService ai, CancellationToken ct) =>
    await Guard(async () => Results.Ok(await ai.ReviewAdAsync(req.Description, ct))));

secured.MapPost("/ai/explain", async (AiReportRequest req, HttpContext ctx, AppDbContext db, IAiService ai, CancellationToken ct) =>
    await Guard(async () =>
    {
        var report = await ReportEndpoints.LoadAsync(db, ctx, req.ReportId, ct);
        return report is null ? Results.NotFound(new { error = "Fant ikke rapporten." })
            : Results.Ok(new { text = await ai.ExplainReportAsync(report, ct) });
    }));

secured.MapPost("/ai/assessment", async (AiReportRequest req, HttpContext ctx, AppDbContext db, IAiService ai, CancellationToken ct) =>
    await Guard(async () =>
    {
        var loaded = await ReportEndpoints.LoadWithInputAsync(db, ctx, req.ReportId, ct);
        return loaded is not { } x ? Results.NotFound(new { error = "Fant ikke rapporten." })
            : Results.Ok(await ai.AssessAsync(x.Report, x.Input, ct));
    }));

secured.MapPost("/ai/seller-message", async (AiReportRequest req, HttpContext ctx, AppDbContext db, IAiService ai, CancellationToken ct) =>
    await Guard(async () =>
    {
        var report = await ReportEndpoints.LoadAsync(db, ctx, req.ReportId, ct);
        return report is null ? Results.NotFound(new { error = "Fant ikke rapporten." })
            : Results.Ok(new { text = await ai.PolishSellerMessageAsync(report, req.Draft ?? "", ct) });
    }));

secured.MapPost("/finn", async (UrlRequest req, FinnClient finn, CancellationToken ct) =>
    finnEnabled
        ? await Guard(async () => Results.Ok(await finn.FetchAsync(req.Url, ct)))
        : Results.Json(new { error = "Automatisk FINN-import er ikke aktivert." }, statusCode: 503));

secured.MapPost("/vegvesen", async (RegnrRequest req, VegvesenClient svv, CancellationToken ct) =>
    await Guard(async () => Results.Ok(await svv.LookupAsync(req.Regnr, ct))));

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.Run();

// Gjør kjente feil om til en melding brukeren kan lese, og skjuler resten.
static async Task<IResult> Guard(Func<Task<IResult>> action)
{
    try
    {
        return await action();
    }
    catch (UserFacingException e)
    {
        return Results.Json(new { error = e.Message }, statusCode: e.StatusCode);
    }
    catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
    {
        return Results.Json(new { error = "Fikk ikke kontakt med tjenesten. Prøv igjen senere." }, statusCode: 502);
    }
}

static void EnsureDataDirectory(string connectionString)
{
    var file = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(connectionString).DataSource;
    var dir = Path.GetDirectoryName(Path.GetFullPath(file));
    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
}

public sealed record UrlRequest(string? Url);
public sealed record AiReportRequest(Guid ReportId, string? Draft);
public sealed record RegnrRequest(string? Regnr);
public sealed record PageRoute(string File, bool RequiresLogin = false, string? RedirectIfLoggedIn = null);

public partial class Program
{
    private static readonly Dictionary<string, PageRoute> Pages = new()
    {
        [""] = new("/index.html"),
        ["/priser"] = new("/priser.html"),
        ["/logg-inn"] = new("/logg-inn.html", RedirectIfLoggedIn: "/vurder"),
        ["/vurder"] = new("/vurder.html", RequiresLogin: true),
        ["/mine-rapporter"] = new("/mine-rapporter.html", RequiresLogin: true),
        ["/rapport"] = new("/rapport.html", RequiresLogin: true),
        ["/konto"] = new("/konto.html", RequiresLogin: true),
        ["/glemt-passord"] = new("/glemt-passord.html"),
        ["/eksempelrapport"] = new("/eksempelrapport.html"),
        ["/betaling"] = new("/betaling.html", RequiresLogin: true),
        ["/sporsmal"] = new("/sporsmal.html"),
        ["/kontakt"] = new("/kontakt.html"),
        ["/personvern"] = new("/personvern.html"),
        ["/vilkar"] = new("/vilkar.html"),
        ["/nytt-passord"] = new("/nytt-passord.html"),
    };
}
