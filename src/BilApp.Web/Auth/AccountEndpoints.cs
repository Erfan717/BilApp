using System.Security.Claims;
using BilApp.Web.Reports;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BilApp.Web.Auth;

public sealed record DeleteAccountRequest(string? Password);

/// <summary>Sletting av konto og innlogging med Google.</summary>
public static class AccountEndpoints
{
    public const string GoogleScheme = "Google";

    public static bool GoogleEnabled(IConfiguration config) =>
        !string.IsNullOrWhiteSpace(config["Authentication:Google:ClientId"]) &&
        !string.IsNullOrWhiteSpace(config["Authentication:Google:ClientSecret"]);

    public static void MapAccount(this RouteGroupBuilder api, IConfiguration config)
    {
        // Sletter kontoen og alle lagrede rapporter. Krever passordet for kontoer som har passord.
        api.MapPost("/account/delete", async (DeleteAccountRequest req, HttpContext ctx,
            UserManager<IdentityUser> users, SignInManager<IdentityUser> signIn, AppDbContext db) =>
        {
            var user = await users.GetUserAsync(ctx.User);
            if (user is null) return Results.Unauthorized();
            if (await users.HasPasswordAsync(user) && !await users.CheckPasswordAsync(user, req.Password ?? ""))
                return Results.Json(new { error = "Feil passord." }, statusCode: 400);

            await db.Reports.Where(r => r.UserId == user.Id).ExecuteDeleteAsync();
            var result = await users.DeleteAsync(user);
            if (!result.Succeeded) return Results.Json(new { error = "Kunne ikke slette kontoen. Prøv igjen." }, statusCode: 500);
            await signIn.SignOutAsync();
            return Results.NoContent();
        }).RequireAuthorization();

        // Google: /api/auth/google starter innloggingen, Google sender brukeren tilbake til /api/auth/google/ferdig.
        api.MapGet("/auth/google", (string? retur, SignInManager<IdentityUser> signIn) =>
        {
            if (!GoogleEnabled(config)) return Results.Redirect("/logg-inn?feil=google");
            var target = $"/api/auth/google/ferdig?retur={Uri.EscapeDataString(SafeReturn(retur))}";
            var props = signIn.ConfigureExternalAuthenticationProperties(GoogleScheme, target);
            return Results.Challenge(props, [GoogleScheme]);
        });

        api.MapGet("/auth/google/ferdig", async (string? retur, SignInManager<IdentityUser> signIn, UserManager<IdentityUser> users) =>
        {
            var info = await signIn.GetExternalLoginInfoAsync();
            if (info is null) return Results.Redirect("/logg-inn?feil=google");

            var existing = await signIn.ExternalLoginSignInAsync(info.LoginProvider, info.ProviderKey, isPersistent: true);
            if (!existing.Succeeded)
            {
                var email = info.Principal.FindFirstValue(ClaimTypes.Email);
                if (string.IsNullOrWhiteSpace(email)) return Results.Redirect("/logg-inn?feil=google");
                // Finnes det en konto med samme e-post, kobles Google til den. Google har bekreftet e-posten.
                var user = await users.FindByEmailAsync(email);
                if (user is null)
                {
                    user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
                    if (!(await users.CreateAsync(user)).Succeeded) return Results.Redirect("/logg-inn?feil=google");
                }
                if (!(await users.AddLoginAsync(user, info)).Succeeded) return Results.Redirect("/logg-inn?feil=google");
                await signIn.SignInAsync(user, isPersistent: true);
            }
            await signIn.Context.SignOutAsync(IdentityConstants.ExternalScheme);
            return Results.Redirect(SafeReturn(retur));
        });
    }

    /// <summary>Bare lokale adresser, så innloggingen ikke kan sende brukeren til et annet nettsted.</summary>
    public static string SafeReturn(string? r) =>
        r is { Length: > 1 } && r.StartsWith('/') && !r.StartsWith("//") && !r.Contains('\\') ? r : "/vurder";
}
