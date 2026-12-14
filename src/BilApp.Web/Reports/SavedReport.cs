namespace BilApp.Web.Reports;

/// <summary>
/// Én gjennomført vurdering, for å telle bruk. Lagres separat fra rapportene, så det å slette en rapport
/// ikke gir vurderingen tilbake.
/// </summary>
public sealed class Assessment
{
    public Guid Id { get; set; }
    public required string UserId { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>En gjennomført vurdering, lagret automatisk på brukerens konto.</summary>
public sealed class SavedReport
{
    public Guid Id { get; set; }
    public required string UserId { get; set; }
    public DateTime CreatedAt { get; set; }
    /// <summary>F.eks. «Volkswagen Golf 1.4 TSI (2016)».</summary>
    public required string Title { get; set; }
    public string? Regnr { get; set; }
    public double Score { get; set; }
    public required string Verdict { get; set; }
    public int AskingPrice { get; set; }
    public int MarketValue { get; set; }
    /// <summary>Det brukeren la inn, så vurderingen kan kjøres på nytt med ny modell.</summary>
    public required string InputJson { get; set; }
    /// <summary>Rapporten slik den ble vist. Tolkes med <c>CarReport.Version</c>.</summary>
    public required string ReportJson { get; set; }
}
