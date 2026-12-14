namespace BilApp.Web.Evaluation;

/// <summary>
/// Gratis eksempelrapport for forsiden. Bilen er fiktiv, men rapporten regnes ut med den samme modellen
/// som ekte vurderinger, så den viser nøyaktig hva kunden får.
/// </summary>
public static class ExampleReport
{
    public static readonly CarInput Car = new()
    {
        Make = "Volkswagen", Model = "Golf 1.4 TSI", Year = "2017", Km = "128 000", Price = "169 000",
        Fuel = "bensin", Gearbox = "automat", EngineVariant = "1.4 TSI 125 hk", Horsepower = "125", Drive = "forhjul",
        Trim = "Highline", ServiceHistory = "delvis", LastServiceKm = "112 000", PreviousDamage = "nei",
        Warranty = "nei", ImportStatus = "norsk", SellerType = "privat",
        Equipment = "Ryggekamera, adaptiv cruisekontroll, vinterhjul",
        Description = "Pen og velholdt Golf. Service hos merkeverksted frem til 90 000 km, deretter hos frittstående verksted. " +
            "Nye bremseskiver foran i 2025. Noe normal slitasje i interiøret. Selges som den står. Vinterhjul følger med.",
        Comparables = "159 000\n165 000\n172 000\n155 000",
    };

    public static CarReport Build(DateTime now) => Evaluator.Evaluate(Car, now);
}
