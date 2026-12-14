namespace BilApp.Web.Evaluation;

/// <summary>
/// Hele vurderingen av én bil. Tallene regnes ut av vår egen modell; ingenting her kommer fra AI.
/// Alt som ikke er kontrollert mot en kilde, er merket med det.
/// </summary>
public sealed record CarReport
{
    /// <summary>Versjon av beregningsmodellen, så lagrede rapporter kan tolkes senere.</summary>
    public const string ModelVersion = "2026.12-1";

    public bool Ok { get; init; }
    /// <summary>Id-en til den lagrede rapporten, når den er lagret på brukerens konto.</summary>
    public Guid? Id { get; init; }
    public string? Message { get; init; }
    public List<string> Missing { get; init; } = [];
    public string Version { get; init; } = ModelVersion;
    public DateTime CreatedAt { get; init; }

    public CarSummary? Car { get; init; }
    public DataQuality? Quality { get; init; }
    public ScoreSummary? Score { get; init; }
    public PriceSection? Price { get; init; }
    public DepreciationSection? Depreciation { get; init; }
    public ReliabilitySection? Reliability { get; init; }
    public MaintenanceSection? Maintenance { get; init; }
    public HistorySection? History { get; init; }
    public AdTextSection? AdText { get; init; }
    public NegotiationSection? Negotiation { get; init; }
}

public sealed record CarSummary(
    string Make, string Model, int Year, int? Km, int Price, string Fuel, string Gearbox,
    string? Regnr, string? MatchedModel, double AgeYears, int? KmPerYear);

// --- Datagrunnlag ------------------------------------------------------------

/// <param name="Status">«oppgitt», «register» (hentet fra Vegvesen) eller «mangler».</param>
public sealed record FieldStatus(string Key, string Label, bool Required, string Status);

/// <param name="Percent">0–100. Hvor komplett datagrunnlaget er.</param>
/// <param name="Level">«høy», «middels» eller «lav».</param>
public sealed record DataQuality(int Percent, string Level, List<FieldStatus> Fields, List<string> Improvements);

// --- Poengsum ----------------------------------------------------------------

/// <param name="Score">1–10, eller null når vi mangler grunnlag. Da teller kategorien ikke med.</param>
public sealed record CategoryScore(string Key, string Label, int Weight, double? Score, string Explanation);

public sealed record ScoreOverride(string Reason, double Cap);

/// <param name="Reliability">Hvor pålitelig vurderingen er: «høy», «middels» eller «lav».</param>
public sealed record ScoreSummary(
    double Total, string Verdict, string Reliability, string ReliabilityReason,
    List<CategoryScore> Categories, List<ScoreOverride> Overrides, string Explanation);

// --- Pris --------------------------------------------------------------------

/// <param name="PriceType">Hva anslaget gjelder. Vi har bare annonsepriser, ikke faktiske salgspriser.</param>
public sealed record PriceSection(
    int AskingPrice, int MarketValue, int Low, int High, int DiffKr, double DiffPercent,
    string Confidence, string Basis, string PriceType, string Conclusion, List<string> Notes);

// --- Verditap ----------------------------------------------------------------

/// <param name="LossFromAsking">Forskjellen mellom det du betaler og forventet salgsverdi.</param>
public sealed record DepreciationPoint(
    int Years, int Value, int Low, int High, int LossKr, double LossPercent, int MonthlyLoss, int LossFromAsking);

public sealed record DepreciationSection(
    int StartValue, int AskingPrice, int AssumedKmPerYear, List<DepreciationPoint> Points,
    string Explanation, string Uncertainty);

// --- Kjente feil og styrker ------------------------------------------------

/// <param name="Severity">«lav», «middels» eller «høy».</param>
/// <param name="Occurrence">Dokumentert forekomst, eller null når vi ikke har tall.</param>
/// <param name="Verified">Sann bare når punktet er kvalitetssikret mot kildene.</param>
public sealed record KnownFault(
    string Title, string Description, string Severity, string? Occurrence, string? TypicalKm,
    int[]? RepairCost, List<string> Symptoms, List<string> WhatToCheck, List<string> SellerQuestions,
    List<string> Sources, bool Verified);

public sealed record KnownStrength(string Title, string Description, List<string> Sources, bool Verified);

public sealed record ReliabilitySection(
    bool HasModelData, string? MatchedModel, List<KnownFault> Faults, List<KnownStrength> Strengths, string Disclaimer);

// --- Vedlikehold -----------------------------------------------------------

/// <param name="Status">«forfaller», «kan forfalle» (ukjent om utført) eller «betinget» (gjelder bare noen motorer).</param>
public sealed record MaintenanceItem(
    string Title, string When, int? DueKm, int? DueInMonths, int CostLow, int CostHigh, string Status, string Basis);

public sealed record MaintenanceSection(
    List<MaintenanceItem> Next12Months, List<MaintenanceItem> Next24Months,
    int[] Total12, int[] Total24, string Disclaimer);

// --- Historikk og offentlige opplysninger -------------------------------

/// <param name="Status">«ok», «advarsel», «avvik» eller «ikke_kontrollert».</param>
/// <param name="CheckedAt">Når oppslaget ble gjort, når det er gjort mot en ekstern kilde.</param>
public sealed record HistoryCheck(string Key, string Label, string Status, string? Value, string Source, string? Note, DateTime? CheckedAt = null);

public sealed record Discrepancy(string Field, string InAd, string InRegistry, bool Serious);

public sealed record HistorySection(List<HistoryCheck> Checks, List<Discrepancy> Discrepancies, HistoryCheck Liens);

// --- Annonsetekst ------------------------------------------------------------

/// <param name="Kind">«rodt_flagg», «positiv», «mangler», «uklar» eller «dokumenter».</param>
/// <param name="Quote">Ordrett sitat fra annonsen, eller null når funnet gjelder noe som mangler.</param>
/// <param name="Verified">Alltid usann: dette er selgers påstander, ikke kontrollerte opplysninger.</param>
public sealed record AdFindingItem(string Kind, string Topic, string? Quote, string Explanation, string? Question, bool Verified = false);

public sealed record AdTextSection(bool Analyzed, List<AdFindingItem> Findings, string Note);

// --- Forhandling -------------------------------------------------------------

public sealed record NegotiationSection(
    int StartBid, int TargetPrice, int MaxPrice, int PotentialSaving, List<string> Arguments, string SellerMessage);
