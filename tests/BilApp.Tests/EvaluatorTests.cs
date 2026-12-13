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

    [Fact]
    public void BilligBilMedNormalKmFaarHoyScore()
    {
        var r = Evaluator.Evaluate(new CarInput { Make = "Toyota", Model = "RAV4", Year = "2019", Km = "90000", Price = "200000", Fuel = "hybrid", Gearbox = "automat" }, Now);
        Assert.True(r.Ok);
        Assert.True(r.Score >= 8, $"score {r.Score}");
        Assert.True(r.FairPrice > r.Price);
    }

    [Fact]
    public void DyrBilMedRodeFlaggOgSvakheterFaarLavScore()
    {
        var r = Evaluator.Evaluate(new CarInput
        {
            Make = "Peugeot", Model = "208 1.2 PureTech", Year = "2016", Km = "260000", Price = "150000", Fuel = "bensin",
            Description = "Selges som den står. Mangler servicehefte. Motorlampe lyser.",
        }, Now);
        Assert.True(r.Score <= 3, $"score {r.Score}");
        Assert.Single(r.WeakPoints);
        Assert.True(r.RedFlags.Count >= 3);
        Assert.True(r.Tips.Count >= 3);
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
        Assert.Equal("god", r.Confidence);
        Assert.InRange(r.FairPrice, 150_000, 210_000);
    }

    [Fact]
    public void ManuellGolfFaarIkkeDsgAdvarsel()
    {
        var r = Evaluator.Evaluate(new CarInput { Make = "VW", Model = "Golf", Year = "2016", Km = "100000", Price = "150000", Fuel = "diesel", Gearbox = "manuell" }, Now);
        Assert.DoesNotContain(r.WeakPoints, w => w.Text.Contains("DSG"));
    }

    [Fact]
    public void UtgaattEuKontrollTrekkerNed()
    {
        var baseCar = new CarInput { Make = "Volvo", Model = "V70", Year = "2014", Km = "150000", Price = "120000", Fuel = "diesel", Regnr = "AB12345" };
        var a = Evaluator.Evaluate(baseCar, Now);
        var b = Evaluator.Evaluate(baseCar with { Vehicle = new VehicleInfo { Regnr = "AB12345", InspectionDeadline = "2026-06-01" } }, Now);
        Assert.True(b.Score <= a.Score);
        Assert.Contains(b.Findings, f => f.Area == "EU-kontroll" && f.Type == "bad");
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
        Assert.DoesNotContain(r.Findings, f => f.Area is "EU-kontroll" or "Vegvesen");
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
        Assert.Equal(189000, r.Price);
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
}
