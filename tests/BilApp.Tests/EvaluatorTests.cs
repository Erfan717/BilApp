using BilApp.Web.Evaluation;

namespace BilApp.Tests;

public class EvaluatorTests
{
    private static readonly DateTime Now = new(2026, 12, 13, 12, 0, 0);

    [Fact]
    public void FinderModellOgForetrekkerLengsteAlias()
    {
        Assert.Equal("e-Golf", ModelCatalog.Find("Volkswagen", "e-Golf 35.8 kWh")?.Model);
        Assert.Equal("Golf", ModelCatalog.Find("VW", "Golf 1.4 TSI")?.Model);
        Assert.Equal("Model 3", ModelCatalog.Find("Tesla", "Model 3 Long Range")?.Model);
        Assert.Null(ModelCatalog.Find("Ukjent", "Bil"));
    }

    [Fact]
    public void VerditapSynkerMedAlder()
    {
        Assert.True(Evaluator.Retention(1, false) > Evaluator.Retention(5, false));
        Assert.True(Evaluator.Retention(10, true) < Evaluator.Retention(10, false));
    }

    private static readonly CarInput Rav4 = new()
    {
        Make = "Toyota", Model = "RAV4", Year = "2019", Km = "90000", Price = "200000", Fuel = "hybrid", Gearbox = "automat",
    };

    [Fact]
    public void BilligBilMedNormalKmFaarHoyScore()
    {
        var r = Evaluator.Evaluate(Rav4, Now);
        Assert.True(r.Ok);
        Assert.True(r.Score!.Total >= 7, $"score {r.Score.Total}");
        Assert.True(r.Price!.MarketValue > r.Price.AskingPrice);
        Assert.True(r.Price.DiffKr < 0);
    }

    [Fact]
    public void DyrBilMedRodeFlaggOgSvakheterFaarLavScore()
    {
        var r = Evaluator.Evaluate(new CarInput
        {
            Make = "Peugeot", Model = "208 1.2 PureTech", Year = "2016", Km = "260000", Price = "150000", Fuel = "bensin",
            Description = "Selges som den står. Mangler servicehefte. Motorlampe lyser.",
        }, Now);
        Assert.True(r.Score!.Total < 5, $"score {r.Score.Total}");
        Assert.Single(r.Reliability!.Faults);
        Assert.True(r.AdText!.Findings.Count(f => f.Kind == "rodt_flagg") >= 3);
        Assert.True(r.Negotiation!.Arguments.Count >= 3);
    }

    [Fact]
    public void ManglerPrisGirTydeligFeilmelding()
    {
        var r = Evaluator.Evaluate(new CarInput { Make = "Volvo", Model = "V70", Year = "2012" }, Now);
        Assert.False(r.Ok);
        Assert.Contains("pris", r.Message);
    }

    [Fact]
    public void LignendeBilerStyrerPrisanslaget()
    {
        var r = Evaluator.Evaluate(new CarInput { Make = "Skoda", Model = "Octavia", Year = "2018", Km = "100000", Price = "170000", Comparables = "180 000\n175000\n185 000" }, Now);
        Assert.Equal("god", r.Price!.Confidence);
        Assert.InRange(r.Price.MarketValue, 150_000, 210_000);
        Assert.Equal("annonsepris", r.Price.PriceType);
    }

    [Fact]
    public void ManuellGolfFaarIkkeDsgAdvarsel()
    {
        var r = Evaluator.Evaluate(new CarInput { Make = "VW", Model = "Golf", Year = "2016", Km = "100000", Price = "150000", Fuel = "diesel", Gearbox = "manuell" }, Now);
        Assert.DoesNotContain(r.Reliability!.Faults, w => w.Description.Contains("DSG"));
    }

    [Fact]
    public void UtgaattEuKontrollTrekkerNedOgSetterTak()
    {
        var baseCar = new CarInput { Make = "Toyota", Model = "RAV4", Year = "2019", Km = "90000", Price = "150000", Fuel = "hybrid", Gearbox = "automat", Regnr = "AB12345" };
        var a = Evaluator.Evaluate(baseCar with { Vehicle = new VehicleInfo { Regnr = "AB12345", InspectionDeadline = "2027-10-01" } }, Now);
        var b = Evaluator.Evaluate(baseCar with { Vehicle = new VehicleInfo { Regnr = "AB12345", InspectionDeadline = "2026-06-01" } }, Now);
        Assert.True(b.Score!.Total < a.Score!.Total);
        Assert.Contains(b.History!.Checks, c => c.Key == "eu-frist" && c.Status == "avvik");
        Assert.True(b.Score.Total <= 6.9);
        Assert.NotEmpty(b.Score.Overrides);
    }

    [Fact]
    public void VegvesendataForEnAnnenBilBlirIgnorert()
    {
        var car = new CarInput
        {
            Make = "Nissan", Model = "Leaf", Year = "2019", Km = "60000", Price = "150000", Regnr = "EL99999",
            Vehicle = new VehicleInfo { Regnr = "AB12345", Make = "VOLKSWAGEN", InspectionDeadline = "2026-06-01" },
        };
        var r = Evaluator.Evaluate(car, Now);
        Assert.All(r.History!.Checks.Where(c => c.Key.StartsWith("eu")), c => Assert.Equal("ikke_kontrollert", c.Status));
        Assert.Empty(r.History.Discrepancies);
    }

    [Fact]
    public void AlvorligAvvikMotRegisteretOverstyrerGodVurdering()
    {
        var car = Rav4 with { Regnr = "AB12345", Vehicle = new VehicleInfo { Regnr = "AB12345", Make = "TOYOTA", Year = 2014 } };
        var r = Evaluator.Evaluate(car, Now);
        Assert.Contains(r.History!.Discrepancies, d => d.Field == "Årsmodell" && d.Serious);
        Assert.True(r.Score!.Total <= 4.9);
        Assert.Equal("Risikabelt kjøp", r.Score.Verdict);
    }

    [Fact]
    public void ManglendeOpplysningerSenkerPaalitelighetIkkeKarakter()
    {
        var thin = Evaluator.Evaluate(Rav4, Now);
        var rich = Evaluator.Evaluate(Rav4 with
        {
            ServiceHistory = "full", PreviousDamage = "nei", EngineVariant = "2.5 Hybrid", Horsepower = "218", Drive = "firehjul",
            Trim = "Active", Warranty = "nei", ImportStatus = "norsk", SellerType = "privat",
            Description = "Full servicehistorikk hos merkeverksted. Ingen skader. Nye dekk. EU-godkjent 2025. To eiere.",
            Comparables = "230 000\n240 000\n235 000",
        }, Now);
        Assert.Contains(thin.Score!.Categories, c => c.Key == "historikk" && c.Score is null);
        Assert.True(thin.Quality!.Percent < rich.Quality!.Percent);
        Assert.NotEqual("høy", thin.Score.Reliability);
        Assert.Equal("høy", rich.Score!.Reliability);
        Assert.True(thin.Score.Total >= 5, $"tynn rapport fikk {thin.Score.Total}");
    }

    [Fact]
    public void VektingenFolgerProsjektplanen()
    {
        Assert.Equal(100, Evaluator.Weights.Sum(w => w.Weight));
        var r = Evaluator.Evaluate(Rav4, Now);
        Assert.Equal([30, 25, 20, 15, 10], r.Score!.Categories.Select(c => c.Weight));
    }

    [Theory]
    [InlineData(9.5, "Svært godt kjøp")]
    [InlineData(7.0, "Godt kjøp")]
    [InlineData(6.9, "Middels kjøp")]
    [InlineData(4.9, "Risikabelt kjøp")]
    [InlineData(2.9, "Kjøp frarådes")]
    public void KarakterskalaFraPlanen(double score, string verdict) => Assert.Equal(verdict, Evaluator.Verdict(score));

    [Fact]
    public void VerditapsprognoseFemAarMedUsikkerhet()
    {
        var r = Evaluator.Evaluate(Rav4, Now);
        var points = r.Depreciation!.Points;
        Assert.Equal([1, 2, 3, 4, 5], points.Select(p => p.Years));
        Assert.True(points.Zip(points.Skip(1)).All(x => x.Second.Value < x.First.Value));
        Assert.All(points, p => Assert.True(p.Low < p.Value && p.Value < p.High));
        Assert.True(points[4].High - points[4].Low > points[0].High - points[0].Low);
        Assert.InRange(points[0].MonthlyLoss, points[0].LossKr / 12 - 1, points[0].LossKr / 12 + 1);
        Assert.Equal(r.Price!.AskingPrice - points[2].Value, points[2].LossFromAsking);
    }

    [Fact]
    public void VedlikeholdTarHensynTilUtfortArbeid()
    {
        var car = new CarInput { Make = "VW", Model = "Golf", Year = "2015", Km = "148000", Price = "120000", Fuel = "bensin", Gearbox = "manuell" };
        var unknown = Evaluator.Evaluate(car, Now).Maintenance!;
        var done = Evaluator.Evaluate(car with { TimingBeltKm = "140000", LastServiceKm = "146000" }, Now).Maintenance!;
        Assert.Contains(unknown.Next12Months, i => i.Title.StartsWith("Registerreim") && i.Status == "betinget");
        Assert.DoesNotContain(done.Next24Months, i => i.Title.StartsWith("Registerreim"));
        Assert.True(unknown.Total12[0] <= unknown.Total12[1]);
        Assert.DoesNotContain(Evaluator.Evaluate(car with { Fuel = "elektrisk" }, Now).Maintenance!.Next24Months, i => i.Title == "Tennplugger");
    }

    [Fact]
    public void HeftelserErEgenAdvarselUtenPoengtrekk()
    {
        var r = Evaluator.Evaluate(Rav4 with { Regnr = "AB12345" }, Now);
        Assert.Equal("ikke_kontrollert", r.History!.Liens.Status);
        Assert.DoesNotContain(r.Score!.Categories, c => c.Explanation.Contains("heftelse", StringComparison.OrdinalIgnoreCase) && c.Score < 5);
    }

    [Fact]
    public void AnnonseteksteGirSitatForklaringOgSporsmal()
    {
        var text = "Pen bil, går som en klokke. Ny clutch i 2024. Selges som den står. Motorlampe lyser av og til.";
        var r = AdTextAnalyzer.Analyze(text);
        Assert.True(r.Analyzed);
        var flag = Assert.Single(r.Findings, f => f.Kind == "rodt_flagg" && f.Topic.Contains("Varsellampe"));
        Assert.Equal("Motorlampe lyser av og til.", flag.Quote);
        Assert.NotNull(flag.Question);
        Assert.Contains(r.Findings, f => f.Kind == "dokumenter" && f.Quote == "Ny clutch i 2024.");
        Assert.Contains(r.Findings, f => f.Kind == "uklar" && f.Quote == "Pen bil, går som en klokke.");
        Assert.Contains(r.Findings, f => f.Kind == "mangler" && f.Topic == "Servicehistorikk");
        Assert.All(r.Findings, f => Assert.False(f.Verified));
        Assert.All(r.Findings.Where(f => f.Quote is not null), f => Assert.Contains(f.Quote!.TrimEnd(' ', '…'), text));
    }

    [Fact]
    public void ForhandlingGirStartbudUnderKjopsprisUnderMakspris()
    {
        var r = Evaluator.Evaluate(new CarInput { Make = "VW", Model = "Golf", Year = "2017", Km = "160000", Price = "220000", Fuel = "bensin", Gearbox = "automat" }, Now);
        var n = r.Negotiation!;
        Assert.True(n.StartBid <= n.TargetPrice && n.TargetPrice <= n.MaxPrice && n.MaxPrice <= r.Price!.AskingPrice);
        Assert.True(n.PotentialSaving > 0);
        Assert.Contains(n.StartBid.ToString("#,0", Fmt.Nb).Replace('\u00a0', ' '), n.SellerMessage);
    }

    [Fact]
    public void SvindelvilkaarGirKjopFraraades()
    {
        var r = Evaluator.Evaluate(Rav4 with { Description = "Bilen sendes fra utlandet. Betaling på forhånd." }, Now);
        Assert.True(r.Score!.Total <= 2.9);
    }

    [Theory]
    [InlineData("189 000", 189000)]
    [InlineData("189.000", 189000)]
    [InlineData("189 000,00 kr", 189000)]
    [InlineData("189 000,-", 189000)]
    [InlineData("189 000 kr", 189000)]
    [InlineData("120 000 km", 120000)]
    [InlineData("2017", 2017)]
    public void LeserNorskeTallformater(string input, int expected) => Assert.Equal(expected, Parsing.ToNumber(input));

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("12,3,4")]
    public void UgyldigeTallGirNull(string input) => Assert.Null(Parsing.ToNumber(input));

    [Fact]
    public void PrisMedOreBlirIkkeHundreGangerForHoy()
    {
        var r = Evaluator.Evaluate(new CarInput { Make = "VW", Model = "Golf", Year = "2017", Km = "100000", Price = "189 000,00 kr" }, Now);
        Assert.Equal(189000, r.Price!.AskingPrice);
    }

    [Theory]
    [InlineData("El", "elektrisk")]
    [InlineData("El + bensin", "hybrid")]
    [InlineData("Bensin + el", "hybrid")]
    [InlineData("Ladbar hybrid", "hybrid")]
    [InlineData("Diesel", "diesel")]
    public void NormalisererDrivstoff(string input, string expected) => Assert.Equal(expected, Parsing.NormalizeFuel(input));

    [Fact]
    public void LeserLignendePriser() =>
        Assert.Equal([100000, 120000, 90000, 189000], Parsing.ParseComparables("100 000\n120.000; 90000 kr\n189 000,-"));

    [Fact]
    public void KontrollerteHeftelserFaarTidspunktOgForbehold()
    {
        var at = new DateTime(2026, 12, 13, 10, 0, 0);
        var checks = new BilApp.Web.Sources.ExternalChecks(
            new BilApp.Web.Sources.RegistryResult(true, "advarsel", "1 heftelse", "Løsøreregisteret", "Pant registrert.", at), null);
        var r = Evaluator.Evaluate(Rav4 with { Regnr = "AB12345" }, Now, checks);
        Assert.Equal(at, r.History!.Liens.CheckedAt);
        Assert.Contains("ikke bekreftet gjenværende gjeld", r.History.Liens.Note);
        var without = Evaluator.Evaluate(Rav4 with { Regnr = "AB12345" }, Now);
        Assert.Equal(without.Score!.Total, r.Score!.Total);
    }

    // --- Funn fra kodegjennomgang ----------------------------------------------

    [Fact]
    public void AarligServiceTellesToGangerPaaToAar()
    {
        var car = new CarInput { Make = "Toyota", Model = "RAV4", Year = "2020", Km = "60000", Price = "250000", Fuel = "bensin", Gearbox = "manuell", LastServiceKm = "55000" };
        var m = Evaluator.Evaluate(car, Now).Maintenance!;
        var services = m.Next24Months.Where(i => i.Title == "Ordinær service").ToList();
        Assert.True(services.Count >= 2, $"fant {services.Count}");
        Assert.Contains(services, i => i.DueInMonths > 12);
        Assert.True(m.Total24[1] > m.Total12[1]);
    }

    [Theory]
    [InlineData("Forskudd kreves ikke. Pen bil.", false)]
    [InlineData("Forskudd kreves før visning.", true)]
    public void SvindelkrevesBekreftendeFormulering(string text, bool fraud)
    {
        var r = Evaluator.Evaluate(Rav4 with { Description = text }, Now);
        Assert.Equal(fraud, r.Score!.Total <= 2.9);
    }

    [Fact]
    public void NektelseEtterSetningsslutteBlirIkkeBrukt() =>
        Assert.Single(RedFlags.Find("Selges som den står. Ikke EU-godkjent.").Flags, f => f.Text.StartsWith("«Selges"));

    [Fact]
    public void SenRegistreringErIkkeAlvorligAvvik()
    {
        var car = Rav4 with { Year = "2021", Regnr = "AB12345", Vehicle = new VehicleInfo { Regnr = "AB12345", Year = 2023 } };
        var r = Evaluator.Evaluate(car, Now);
        Assert.DoesNotContain(r.History!.Discrepancies, d => d.Serious);
        Assert.Empty(r.Score!.Overrides);
    }

    [Fact]
    public void EuFristIDagErIkkeUtlopt()
    {
        var car = Rav4 with { Regnr = "AB12345", Vehicle = new VehicleInfo { Regnr = "AB12345", InspectionDeadline = "2026-12-13" } };
        var r = Evaluator.Evaluate(car, Now);
        Assert.NotEqual("avvik", r.History!.Checks.First(c => c.Key == "eu-frist").Status);
    }

    [Theory]
    [InlineData("149 900")]
    [InlineData("99 400")]
    public void AnbefalingerErAldriOverAnnonsepris(string price)
    {
        var r = Evaluator.Evaluate(Rav4 with { Price = price, Year = "2012", Km = "200000", Comparables = price + "\n" + price + "\n" + price }, Now);
        Assert.True(r.Negotiation!.MaxPrice <= r.Price!.AskingPrice);
        Assert.True(r.Negotiation.TargetPrice <= r.Price.AskingPrice);
    }

    [Fact]
    public void BatterihelseBrukesForLadbarHybrid()
    {
        var phev = new CarInput { Make = "Volvo", Model = "XC60 T8", Year = "2019", Km = "90000", Price = "350000", Fuel = "hybrid", Gearbox = "automat" };
        var without = Evaluator.Evaluate(phev, Now);
        var low = Evaluator.Evaluate(phev with { BatteryHealth = "70" }, Now);
        Assert.Contains(low.Quality!.Fields, f => f.Key == "batteryHealth" && f.Status == "oppgitt");
        Assert.True(low.Score!.Categories.First(c => c.Key == "driftssikkerhet").Score < without.Score!.Categories.First(c => c.Key == "driftssikkerhet").Score);
    }
}
