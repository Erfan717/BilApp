using Microsoft.AspNetCore.Identity;

namespace BilApp.Web.Auth;

/// <summary>
/// Vi har ingen e-posttjeneste ennå. Denne skriver lenkene til loggen, så funksjonene kan testes lokalt.
/// Bytt den ut med en ekte avsender (f.eks. Postmark eller SendGrid) og sett «Email:Enabled» til true.
/// </summary>
public sealed class LoggingEmailSender(ILogger<LoggingEmailSender> log, IConfiguration config) : IEmailSender<IdentityUser>
{
    private string BaseUrl => config["App:BaseUrl"]?.TrimEnd('/') ?? "http://localhost:8080";

    public Task SendConfirmationLinkAsync(IdentityUser user, string email, string confirmationLink)
    {
        log.LogInformation("E-post ikke satt opp. Bekreftelseslenke for {Email}: {Link}", email, confirmationLink);
        return Task.CompletedTask;
    }

    public Task SendPasswordResetLinkAsync(IdentityUser user, string email, string resetLink)
    {
        log.LogInformation("E-post ikke satt opp. Lenke for nytt passord til {Email}: {Link}", email, resetLink);
        return Task.CompletedTask;
    }

    public Task SendPasswordResetCodeAsync(IdentityUser user, string email, string resetCode)
    {
        var link = $"{BaseUrl}/nytt-passord?email={Uri.EscapeDataString(email)}&kode={Uri.EscapeDataString(resetCode)}";
        log.LogInformation("E-post ikke satt opp. Lenke for nytt passord til {Email}: {Link}", email, link);
        return Task.CompletedTask;
    }
}
