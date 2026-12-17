using System.Security.Claims;
using System.Text.Json;
using BilApp.Web.Auth;
using BilApp.Web.Billing;
using BilApp.Web.Evaluation;
using BilApp.Web.Sources;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BilApp.Web.Reports;

public sealed record ReportListItem(
    Guid Id, DateTime CreatedAt, string Title, string? Regnr, double Score, string Verdict, int AskingPrice, int MarketValue);

public sealed record BillingStatus(int UsedThisMonth, int FreePerMonth, int Remaining, bool Enforced, bool PaymentAvailable);

/// <summary>Vurdering, automatisk lagring og «Mine rapporter».</summary>
public static class ReportEndpoints
{
    public static void MapReports(this RouteGroupBuilder secured)
    {
        secured.MapPost("/evaluate", async (CarInput car, HttpContext ctx, AppDbContext db,
            ILienRegistry liens, IOdometerHistory odometer, IOptions<BillingOptions> billing,
            IOptions<JsonOptions> json, CancellationToken ct) =>
        {
            var userId = UserId(ctx);
            var status = await StatusFor(db, userId, billing.Value, payment: null, ct);
            if (status.Enforced && status.Remaining <= 0)
                return Results.Json(new { error = "Du har brukt opp gratisvurderingene denne måneden. Se /priser." }, statusCode: 402);

            var checks = await ExternalChecks.RunAsync(car, liens, odometer, ct);
            var report = Evaluator.Evaluate(car, DateTime.Now, checks);
            if (!report.Ok) return Results.Ok(report);

            // Lagres automatisk. Vegvesen-oppslaget er med i InputJson, så rapporten kan gjenskapes.
            var options = json.Value.SerializerOptions;
            var saved = new SavedReport
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                CreatedAt = DateTime.UtcNow,
                Title = $"{report.Car!.Make} {report.Car.Model} ({report.Car.Year})",
                Regnr = report.Car.Regnr,
                Score = report.Score!.Total,
                Verdict = report.Score.Verdict,
                AskingPrice = report.Price!.AskingPrice,
                MarketValue = report.Price.MarketValue,
                InputJson = JsonSerializer.Serialize(car, options),
                ReportJson = JsonSerializer.Serialize(report, options),
            };
            db.Reports.Add(saved);
            db.Assessments.Add(new Assessment { Id = Guid.NewGuid(), UserId = userId, CreatedAt = saved.CreatedAt });
            await db.SaveChangesAsync(ct);
            return Results.Ok(report with { Id = saved.Id });
        });

        secured.MapGet("/reports", async (HttpContext ctx, AppDbContext db, CancellationToken ct) =>
        {
            var userId = UserId(ctx);
            var rows = await db.Reports.Where(r => r.UserId == userId)
                .Select(r => new ReportListItem(r.Id, r.CreatedAt, r.Title, r.Regnr, r.Score, r.Verdict, r.AskingPrice, r.MarketValue))
                .ToListAsync(ct);
            // SQLite sorterer ikke DateTime-tekst pålitelig via EF, så vi sorterer her.
            return Results.Ok(rows.OrderByDescending(r => r.CreatedAt));
        });

        secured.MapGet("/reports/{id:guid}", async (Guid id, HttpContext ctx, AppDbContext db, CancellationToken ct) =>
        {
            var userId = UserId(ctx);
            var r = await db.Reports.FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId, ct);
            if (r is null) return Results.NotFound(new { error = "Fant ikke rapporten." });
            return Results.Text($"{{\"id\":\"{r.Id}\",\"input\":{r.InputJson},\"report\":{r.ReportJson}}}", "application/json");
        });

        secured.MapDelete("/reports/{id:guid}", async (Guid id, HttpContext ctx, AppDbContext db, CancellationToken ct) =>
        {
            var userId = UserId(ctx);
            var deleted = await db.Reports.Where(x => x.Id == id && x.UserId == userId).ExecuteDeleteAsync(ct);
            return deleted == 0 ? Results.NotFound(new { error = "Fant ikke rapporten." }) : Results.NoContent();
        });

        secured.MapGet("/billing", async (HttpContext ctx, AppDbContext db, IOptions<BillingOptions> billing, IPaymentProvider payment, CancellationToken ct) =>
            Results.Ok(await StatusFor(db, UserId(ctx), billing.Value, payment, ct)));

        secured.MapPost("/billing/checkout", async (CheckoutRequest req, HttpContext ctx, IPaymentProvider payment, CancellationToken ct) =>
        {
            var result = await payment.StartCheckoutAsync(UserId(ctx), req.Plan ?? "", ct);
            return result.Available ? Results.Ok(result) : Results.Json(new { error = result.Message }, statusCode: 501);
        });
    }

    /// <summary>Henter en lagret rapport som tilhører innlogget bruker, eller null.</summary>
    public static async Task<CarReport?> LoadAsync(AppDbContext db, HttpContext ctx, Guid id, CancellationToken ct)
    {
        var userId = UserId(ctx);
        var json = await db.Reports.Where(r => r.Id == id && r.UserId == userId).Select(r => r.ReportJson).FirstOrDefaultAsync(ct);
        if (json is null) return null;
        var options = ctx.RequestServices.GetRequiredService<IOptions<JsonOptions>>().Value.SerializerOptions;
        return JsonSerializer.Deserialize<CarReport>(json, options);
    }

    /// <summary>Rapporten og det brukeren la inn, eller null hvis den ikke finnes eller tilhører en annen.</summary>
    public static async Task<(CarReport Report, CarInput Input)?> LoadWithInputAsync(AppDbContext db, HttpContext ctx, Guid id, CancellationToken ct)
    {
        var userId = UserId(ctx);
        var row = await db.Reports.Where(r => r.Id == id && r.UserId == userId)
            .Select(r => new { r.ReportJson, r.InputJson }).FirstOrDefaultAsync(ct);
        if (row is null) return null;
        var options = ctx.RequestServices.GetRequiredService<IOptions<JsonOptions>>().Value.SerializerOptions;
        var report = JsonSerializer.Deserialize<CarReport>(row.ReportJson, options);
        var input = JsonSerializer.Deserialize<CarInput>(row.InputJson, options);
        return report is null || input is null ? null : (report, input);
    }

    private static async Task<BillingStatus> StatusFor(AppDbContext db, string userId, BillingOptions options, IPaymentProvider? payment, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var used = (await db.Assessments.Where(a => a.UserId == userId).Select(a => a.CreatedAt).ToListAsync(ct))
            .Count(d => d >= monthStart);
        return new BillingStatus(used, options.FreeReportsPerMonth, Math.Max(0, options.FreeReportsPerMonth - used),
            options.Enforce, payment?.IsConfigured ?? false);
    }

    private static string UserId(HttpContext ctx) =>
        ctx.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new InvalidOperationException("Ikke innlogget.");
}

public sealed record CheckoutRequest(string? Plan);
