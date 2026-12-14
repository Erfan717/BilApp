using BilApp.Web.Evaluation;

namespace BilApp.Web.Sources;

/// <summary>Resultat av et registeroppslag. <c>Checked = false</c> betyr at vi ikke kunne kontrollere.</summary>
/// <remarks>
/// For heftelser: et registrert pantebeløp er ikke det samme som gjenværende gjeld, og skal aldri vises som det.
/// </remarks>
public sealed record RegistryResult(bool Checked, string Status, string? Value, string Source, string? Note, DateTime? CheckedAt = null);

/// <summary>
/// Heftelser i Løsøreregisteret (Brønnøysundregistrene).
/// Oppslag krever avtale og organisasjonsnummer, så standardimplementasjonen sier ærlig at det ikke er kontrollert.
/// </summary>
public interface ILienRegistry
{
    Task<RegistryResult> CheckAsync(string regnr, CancellationToken ct);
}

/// <summary>Kilometerhistorikk (f.eks. avlesninger fra EU-kontroller). Ingen åpen kilde finnes i dag.</summary>
public interface IOdometerHistory
{
    Task<RegistryResult> CheckAsync(string regnr, int? currentKm, CancellationToken ct);
}

public sealed class NotConfiguredLienRegistry : ILienRegistry
{
    public Task<RegistryResult> CheckAsync(string regnr, CancellationToken ct) =>
        Task.FromResult(new RegistryResult(false, "ikke_kontrollert", null, "Brønnøysundregistrene (Løsøreregisteret)",
            "Ikke kontrollert. Oppslag krever avtale med Brønnøysundregistrene. Sjekk selv på brreg.no før du betaler."));
}

public sealed class NotConfiguredOdometerHistory : IOdometerHistory
{
    public Task<RegistryResult> CheckAsync(string regnr, int? currentKm, CancellationToken ct) =>
        Task.FromResult(new RegistryResult(false, "ikke_kontrollert", null, "Ingen kilde ennå",
            "Ikke kontrollert. Vi har ennå ikke tilgang til kilometeravlesninger fra EU-kontroller. Be selger om EU-kontrollrapportene."));
}

/// <summary>Registeroppslagene som er gjort for én vurdering.</summary>
public sealed record ExternalChecks(RegistryResult? Liens, RegistryResult? Odometer)
{
    public static readonly ExternalChecks None = new(null, null);

    public static async Task<ExternalChecks> RunAsync(
        CarInput car, ILienRegistry liens, IOdometerHistory odometer, CancellationToken ct)
    {
        var plate = Evaluator.NormalizePlate(car.Regnr);
        if (plate.Length == 0) return None;
        return new(await liens.CheckAsync(plate, ct), await odometer.CheckAsync(plate, Parsing.ToNumber(car.Km), ct));
    }
}
