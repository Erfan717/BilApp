namespace BilApp.Web.Billing;

/// <summary>Svar fra betalingsleverandøren når brukeren skal betale.</summary>
public sealed record CheckoutResult(bool Available, string? RedirectUrl, string Message);

/// <summary>
/// Betaling (f.eks. Vipps eller Stripe). Ingen leverandør er valgt ennå, så standardimplementasjonen
/// sier tydelig at betaling ikke er satt opp, og tar aldri imot penger.
/// </summary>
public interface IPaymentProvider
{
    bool IsConfigured { get; }
    Task<CheckoutResult> StartCheckoutAsync(string userId, string plan, CancellationToken ct);
}

public sealed class NotConfiguredPaymentProvider : IPaymentProvider
{
    public bool IsConfigured => false;

    public Task<CheckoutResult> StartCheckoutAsync(string userId, string plan, CancellationToken ct) =>
        Task.FromResult(new CheckoutResult(false, null, "Betaling er ikke satt opp ennå."));
}

/// <summary>Innstillinger under «Billing» i konfigurasjonen.</summary>
public sealed class BillingOptions
{
    /// <summary>Gratis vurderinger per kalendermåned.</summary>
    public int FreeReportsPerMonth { get; set; } = 3;
    /// <summary>Når usann (standard i prototypen) teller vi bruken, men stopper ingen.</summary>
    public bool Enforce { get; set; }
}
