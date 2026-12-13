using BilApp.Web.Evaluation;
using BilApp.Web.Sources;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpClient<FinnClient>(c => c.Timeout = TimeSpan.FromSeconds(10))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddHttpClient<VegvesenClient>(c => c.Timeout = TimeSpan.FromSeconds(10));
builder.Services.AddProblemDetails();

var app = builder.Build();

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    // Ugyldig JSON o.l. er brukerens feil (400), ikke serverens (500).
    StatusCodeSelector = e => e is BadHttpRequestException bad ? bad.StatusCode : StatusCodes.Status500InternalServerError,
});
app.UseDefaultFiles();
app.UseStaticFiles();

var api = app.MapGroup("/api");

api.MapPost("/evaluate", (CarInput car) => Results.Ok(Evaluator.Evaluate(car, DateTime.Now)));

api.MapPost("/finn", async (UrlRequest req, FinnClient finn, CancellationToken ct) =>
    await Guard(async () => Results.Ok(await finn.FetchAsync(req.Url, ct))));

api.MapPost("/vegvesen", async (RegnrRequest req, VegvesenClient svv, CancellationToken ct) =>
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

public sealed record UrlRequest(string? Url);
public sealed record RegnrRequest(string? Regnr);

public partial class Program;
