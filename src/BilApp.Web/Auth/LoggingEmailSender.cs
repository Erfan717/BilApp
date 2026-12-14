using Microsoft.AspNetCore.Identity;

namespace BilApp.Web.Auth;

/// <summary>
/// Vi har ingen e-posttjeneste ennå. Denne skriver lenkene til loggen, så funksjonene kan testes lokalt.
/// Bytt den ut med en ekte avsender (f.eks. Postmark eller SendGrid) og sett «Email:Enabled» til true.
/// </summary>
/// <remarks>Lenkene gir tilgang til kontoen, så de logges bare i utviklingsmiljøet.</remarks>
public sealed class LoggingEmailSender(ILogger<LoggingEmailSender> log, IConfiguration config, IHostEnvironment env) : IEmailSender<IdentityUser>
{
    private string BaseUrl => config["App:BaseUrl"]?.TrimEnd('/') ?? "http://localhost:8080";

    public Task SendConfirmationLinkAsync(IdentityUser user, string email, string confirmationLink)
    {
        Log("Bekreftelseslenke", confirmationLink);
        return Task.CompletedTask;
    }

    public Task SendPasswordResetLinkAsync(IdentityUser user, string email, string resetLink)
    {
        Log("Lenke for nytt passord", resetLink);
        return Task.CompletedTask;
    }

    public Task SendPasswordResetCodeAsync(IdentityUser user, string email, string resetCode)
    {
        var link = $"{BaseUrl}/nytt-passord?email={Uri.EscapeDataString(email)}&kode={Uri.EscapeDataString(resetCode)}";
        Log("Lenke for nytt passord", link);
        return Task.CompletedTask;
    }

    private void Log(string what, string link)
    {
        if (env.IsDevelopment())
            log.LogInformation("E-post ikke satt opp. {What} (bare i utvikling): {Link}", what, link);
        else
            log.LogWarning("E-post ikke satt opp. {What} ble ikke sendt.", what);
    }
}
