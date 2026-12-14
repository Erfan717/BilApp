namespace BilApp.Web.Evaluation;

/// <summary>
/// Det brukeren sender inn. Alle felt er tekst, så vi tåler norske tallformater.
/// Bare de sju første feltene er obligatoriske; resten gjør vurderingen mer pålitelig.
/// </summary>
public sealed record CarInput
{
    // Obligatoriske
    public string? Make { get; init; }
    public string? Model { get; init; }
    public string? Year { get; init; }
    public string? Km { get; init; }
    public string? Price { get; init; }
    public string? Fuel { get; init; }
    public string? Gearbox { get; init; }

    // Anbefalte og valgfrie
    public string? Regnr { get; init; }
    public string? EngineVariant { get; init; }
    public string? Horsepower { get; init; }
    /// <summary>«forhjul», «bakhjul» eller «firehjul».</summary>
    public string? Drive { get; init; }
    public string? Trim { get; init; }
    /// <summary>«full», «delvis», «ingen» eller tom (ukjent).</summary>
    public string? ServiceHistory { get; init; }
    /// <summary>Kilometerstand ved siste dokumenterte service.</summary>
    public string? LastServiceKm { get; init; }
    /// <summary>Kilometerstand da registerreimen sist ble byttet (hvis motoren har reim).</summary>
    public string? TimingBeltKm { get; init; }
    /// <summary>«ja», «nei» eller tom (ukjent).</summary>
    public string? PreviousDamage { get; init; }
    /// <summary>«ja», «nei» eller tom (ukjent).</summary>
    public string? Warranty { get; init; }
    /// <summary>«norsk», «importert» eller tom (ukjent).</summary>
    public string? ImportStatus { get; init; }
    /// <summary>«privat» eller «forhandler».</summary>
    public string? SellerType { get; init; }
    /// <summary>Batterihelse (SOH) i prosent, for elbiler og ladbare hybrider.</summary>
    public string? BatteryHealth { get; init; }
    public string? Equipment { get; init; }
    public string? Description { get; init; }
    /// <summary>Priser på lignende biler som brukeren har funnet selv, én per linje.</summary>
    public string? Comparables { get; init; }

    /// <summary>Oppslag hos Statens vegvesen, hvis brukeren har gjort det.</summary>
    public VehicleInfo? Vehicle { get; init; }
}

/// <summary>Utvalg av data fra Statens vegvesen.</summary>
public sealed record VehicleInfo
{
    public string? Regnr { get; init; }
    public string? Make { get; init; }
    public string? Model { get; init; }
    public int? Year { get; init; }
    public string? Fuel { get; init; }
    public string? Gearbox { get; init; }
    public string? FirstRegisteredNorway { get; init; }
    public string? FirstRegistered { get; init; }
    public bool Imported { get; init; }
    public string? InspectionDeadline { get; init; }
    public string? LastApproved { get; init; }
    public string? RegistrationStatus { get; init; }
    /// <summary>Maks nettoeffekt i kW fra registeret.</summary>
    public double? PowerKw { get; init; }
    /// <summary>Hestekrefter regnet om fra kW (1 kW ≈ 1,36 hk).</summary>
    public int? Horsepower => PowerKw is { } kw ? (int)Math.Round(kw * 1.36) : null;
}
