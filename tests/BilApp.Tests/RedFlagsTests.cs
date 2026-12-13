using BilApp.Web.Evaluation;

namespace BilApp.Tests;

public class RedFlagsTests
{
    [Theory]
    [InlineData("Ingen rust. Ikke skadet.", 0)]
    [InlineData("Litt rust på terskel.", 1)]
    [InlineData("Rustbeskyttet i 2022.", 0)]
    [InlineData("Bilen har ingen servicehistorikk.", 1)]
    [InlineData("Mangler noe servicehistorikk.", 1)]
    [InlineData("Pen bil, selges som den står.", 1)]
    public void FinnerRodeFlaggOgTarHensynTilNektelse(string text, int expected) =>
        Assert.Equal(expected, RedFlags.Find(text).Flags.Count);

    [Fact]
    public void FinnerPositiveTegn() =>
        Assert.Equal(2, RedFlags.Find("Full servicehistorikk, NAF-test følger.").Positives.Count);
}
