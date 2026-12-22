using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

/// <summary>Boundary and formula checks across the calculators. Each case states the value worked out by hand.</summary>
public sealed class CalculationAuditTests
{
    private static MeasurementRow Row(string id, string count, string a, string b = "", string c = "",
        string formula = "", bool deduct = false) => new(id, "", deduct, count, a, b, c, formula, "");

    private static DraftItem Sheet(string template, params MeasurementRow[] rows) =>
        new("item", "P", "C", "Item", template, null, null, rows);

    private static decimal? Net(string template, params MeasurementRow[] rows) =>
        MeasurementCalculator.Calculate(Sheet(template, rows)).Net;

    // ------------------------------------------------------ Measurement sheets

    [Fact]
    public void FloorMultipliesCountLengthAndWidth() => Assert.Equal(24m, Net("floor", Row("r", "2", "3", "4")));

    [Fact]
    public void ColumnVolumeMultipliesAllThreeDimensions() =>
        Assert.Equal(6m * .3m * .3m * 4m, Net("column", Row("r", "4", "0.3", "0.3", "6")));

    [Fact]
    public void FeetInchesAndMillimetresAgree()
    {
        var feet = Net("length", Row("r", "1", "10 ft"));
        var mm = Net("length", Row("r", "1", "3048 mm"));
        var cm = Net("length", Row("r", "1", "304.8 cm"));
        var inch = Net("length", Row("r", "1", "120 in"));
        Assert.Equal(3.048m, feet);
        Assert.Equal(feet, mm);
        Assert.Equal(feet, cm);
        Assert.Equal(feet, inch);
    }

    [Fact]
    public void SquareFeetConvertToSquareMetres() => Assert.Equal(.09290304m * 100, Net("area", Row("r", "1", "100 ft²")));

    [Fact]
    public void DeductionsReduceTheNet() =>
        Assert.Equal(18m, Net("floor", Row("gross", "1", "5", "4"), Row("void", "1", "1", "2", deduct: true)));

    [Fact]
    public void NegativeNetIsFlaggedAndStillReported()
    {
        var result = MeasurementCalculator.Calculate(Sheet("floor", Row("gross", "1", "1", "1"), Row("void", "1", "2", "2", deduct: true)));
        Assert.Equal(-3m, result.Net);
        Assert.Contains("negative", result.Diagnostic);
    }

    [Theory]
    [InlineData("A*B*C", 24)]
    [InlineData("(A+B)*C*B", 56)]
    [InlineData("MAX(A,B)*B*C", 32)]
    [InlineData("MIN(A,B)*B*C", 24)]
    [InlineData("ABS(A-B)*B*C", 8)]
    [InlineData("ROUND(A/B,2)*B*C*A", 18)]
    [InlineData("N*A*B*C", 48)]
    public void FormulasEvaluateWithDimensions(string formula, decimal expected)
    {
        // Column template: A, B and C are lengths, so every formula must reduce to a volume.
        Assert.Equal(expected, Net("column", Row("r", "2", "3 m", "4 m", "2 m", formula: formula)));
    }

    [Fact]
    public void FormulaThatDoesNotYieldTheTemplateUnitIsRejected() =>
        Assert.Null(Net("column", Row("r", "1", "3 m", "4 m", "2 m", formula: "A+B")));


    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("abc")]
    [InlineData("1.5.2")]
    [InlineData("")]
    public void InvalidCountsAreDiagnosedNotThrown(string count)
    {
        var result = MeasurementCalculator.Calculate(Sheet("length", Row("r", count, "1")));
        Assert.Null(result.Net);
        Assert.NotNull(result.Rows["r"].Diagnostic);
    }

    [Theory]
    [InlineData("99999999999999999999999999999")]
    [InlineData("1e5")]
    [InlineData("1,5")]
    [InlineData("-3")]
    [InlineData("3 parsecs")]
    [InlineData("3 kg")]
    public void InvalidDimensionsAreDiagnosedNotThrown(string value)
    {
        var result = MeasurementCalculator.Calculate(Sheet("length", Row("r", "1", value)));
        Assert.Null(result.Net);
    }

    [Fact]
    public void CircularReferencesAreDiagnosed()
    {
        var result = MeasurementCalculator.Calculate(Sheet("length",
            Row("a", "1", "", formula: "$b + 1 m"), Row("b", "1", "", formula: "$a")));
        Assert.Null(result.Net);
        Assert.Contains("Circular", result.Rows["a"].Diagnostic + result.Rows["b"].Diagnostic);
    }

    [Fact]
    public void LumpSumMustBeExactlyOne()
    {
        Assert.Equal(1m, Net("lump", Row("r", "1", "")));
        Assert.Null(Net("lump", Row("r", "2", "")));
    }

    [Fact]
    public void CountTemplateAcceptsCountAndFormula()
    {
        Assert.Equal(5m, Net("count", Row("r", "5", "")));
        Assert.Equal(10m, Net("count", Row("r", "5", "", formula: "N*2")));
    }

    [Theory]
    [InlineData(1, "ft²", "m²", "0.09290304")]
    [InlineData(1, "ft³", "m³", "0.028316846592")]
    [InlineData(1, "cm", "mm", "10")]
    [InlineData(1000, "l", "kl", "1")]
    [InlineData(1, "kl", "m³", "1")]
    [InlineData(1, "t", "kg", "1000")]
    [InlineData(1, "100 kg", "kg", "100")]
    [InlineData(1, "pair", "each", "2")]
    [InlineData(5, "sqm", "m²", "5")]
    [InlineData(5, "m2", "m²", "5")]
    [InlineData(5, "cum", "m³", "5")]
    [InlineData(5, "Nos.", "each", "5")]
    public void UnitConversionsUseExactFactors(decimal value, string from, string to, string expected) =>
        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture),
            MeasurementCalculator.ConvertQuantity(value, from, to));

    [Theory]
    [InlineData("hr", "h")]
    [InlineData("hrs", "h")]
    [InlineData("hour", "h")]
    public void MachineHourSpellingsConvertToHours(string from, string to) =>
        Assert.Equal(1m, MeasurementCalculator.ConvertQuantity(1, from, to));

    [Theory]
    [InlineData("m", "m²")]
    [InlineData("kg", "m")]
    [InlineData("each", "kg")]
    [InlineData("LS", "each")]
    public void IncompatibleUnitsAreRejected(string from, string to) =>
        Assert.Throws<ArgumentException>(() => MeasurementCalculator.ConvertQuantity(1, from, to));

    // --------------------------------------------------------------- Pricing

    private static WorkDefinition Rate(string id, string unit, string rate, string catalogue = "Works") =>
        new(id, 1, id, unit, catalogue, "E", "S", "R", "") { Currency = "INR", Rate = rate };

    private static DraftEstimate Draft(DraftItem item, PricingPolicy? policy = null) =>
        new(0, [item]) { PricingPolicy = policy ?? new() };

    private static DraftItem Pinned(string template, string rate, params MeasurementRow[] rows) =>
        Sheet(template, rows) with { ResourceId = "w", ResourceVersion = 1 };

    [Theory]
    [InlineData("2.345", 2, "2.35")]
    [InlineData("0.125", 2, "0.13")]
    [InlineData("0.124", 2, "0.12")]
    [InlineData("0.125", 0, "0")]
    [InlineData("2.5", 0, "3")]
    public void AHalfRoundsUp(string rate, int decimals, string expected)
    {
        var item = Pinned("count", rate, Row("r", "1", ""));
        var priced = EstimatePricing.Calculate(Draft(item, new PricingPolicy("INR", decimals)), [Rate("w", "each", rate)]);
        var amount = decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(amount, priced.Lines.Single().Amount);
        // Bills and tenders share the rule.
        if (decimals == 2) Assert.Equal(amount, TenderEvaluation.Money(decimal.Parse(rate, System.Globalization.CultureInfo.InvariantCulture)));
    }

    [Fact]
    public void APolicySavedWithTheOldRoundingChoiceStillOpens() =>
        Assert.Equal(new PricingPolicy("INR", 3), System.Text.Json.JsonSerializer.Deserialize<PricingPolicy>(
            """{"Currency":"INR","Decimals":3,"RoundAwayFromZero":false}"""));

    [Fact]
    public void RateInADifferentUnitIsConvertedBeforePricing()
    {
        // 10 m of length priced at a rate per cm: 1000 cm x 2 = 2000.
        var item = Pinned("length", "2", Row("r", "1", "10 m"));
        var priced = EstimatePricing.Calculate(Draft(item), [Rate("w", "cm", "2")]);
        Assert.Equal(2000m, priced.Lines.Single().Amount);
        Assert.Equal(2000m, priced.Total);
    }

    [Fact]
    public void TotalIsTheSumOfRoundedLineAmounts()
    {
        var a = Pinned("count", "0.005", Row("r", "1", "")) with { Id = "a" };
        var b = Pinned("count", "0.005", Row("r", "1", "")) with { Id = "b" };
        var priced = EstimatePricing.Calculate(new DraftEstimate(0, [a, b]) { PricingPolicy = new("INR", 2) },
            [Rate("w", "each", "0.005")]);
        Assert.Equal(.02m, priced.Total); // each line rounds to 0.01 first
    }

    [Fact]
    public void ZeroRateNeedsAReasonAndUnpricedItemsBlockApproval()
    {
        var item = Pinned("count", "0", Row("r", "1", ""));
        var priced = EstimatePricing.Calculate(Draft(item), [Rate("w", "each", "0")]);
        Assert.Null(priced.Total);
        Assert.False(priced.CanApprove);
        Assert.Contains("reason", priced.Lines.Single().Status);
    }

    [Fact]
    public void ManualRateNeedsReasonAndCannotBeNegative()
    {
        var item = Sheet("count", Row("r", "1", ""));
        var ok = item with { Pricing = new(5, "Quote", 1, [], []) };
        Assert.Equal(5m, EstimatePricing.Calculate(Draft(ok), []).Total);
        Assert.Null(EstimatePricing.Calculate(Draft(item with { Pricing = new(5, "", 1, [], []) }), []).Total);
        Assert.Null(EstimatePricing.Calculate(Draft(item with { Pricing = new(-5, "Quote", 1, [], []) }), []).Total);
    }

    [Fact]
    public void ComponentAnalysisAppliesMarkupsInOrderAndDividesByBasis()
    {
        // Basis 10 units: 5 of material at 100 = 500, plus 10% = 550, plus 5% of that = 577.50; per unit 57.75.
        var material = Rate("m", "each", "100", "Materials");
        var item = Sheet("count", Row("r", "2", "")) with
        {
            Pricing = new(null, "Analysis", 10, [new("m", 1, 5, "each")], [new("Overhead", 10), new("Profit", 5)])
        };
        var priced = EstimatePricing.Calculate(Draft(item), [material]);
        Assert.Equal(57.75m, priced.Lines.Single().Rate);
        Assert.Equal(115.5m, priced.Total);
    }

    [Fact]
    public void ResourceUseScalesWithQuantityAndBasis()
    {
        var material = Rate("m", "each", "100", "Materials");
        var item = Sheet("count", Row("r", "20", "")) with { Pricing = new(null, "A", 10, [new("m", 1, 5, "each")], []) };
        var use = EstimatePricing.Calculate(Draft(item), [material]).Lines.Single().Resources.Single();
        Assert.Equal(10m, use.Quantity); // 20 units x 5 per 10 units
    }

    [Fact]
    public void RupeeIsTheOnlyCurrencyAndItsSymbolIsFixed()
    {
        Assert.Equal("INR", new PricingPolicy().Currency);
        Assert.Equal("₹", Rupee.Symbol);
        var error = Assert.Throws<ArgumentException>(() => EstimatePricing.Calculate(
            Draft(Pinned("count", "1", Row("r", "1", "")), new PricingPolicy("USD")), [Rate("w", "each", "1")]));
        Assert.Contains("₹", error.Message);
        Assert.Contains("₹ 12.50/each", (Rate("w", "each", "12.50") with { Code = "C1" }).Label);
    }

    [Fact]
    public void CurrencyMismatchBlocksPricing()
    {
        var item = Pinned("count", "5", Row("r", "1", ""));
        Assert.Null(EstimatePricing.Calculate(Draft(item), [Rate("w", "each", "5") with { Currency = "USD" }]).Total);
    }

    [Theory]
    [InlineData("inr")]
    [InlineData("IN")]
    [InlineData("INRR")]
    [InlineData("USD")]
    public void InvalidCurrencyIsRejected(string currency) =>
        Assert.Throws<ArgumentException>(() => EstimatePricing.Calculate(
            Draft(Pinned("count", "1", Row("r", "1", "")), new PricingPolicy(currency)), [Rate("w", "each", "1")]));

    [Theory]
    [InlineData(-1)]
    [InlineData(7)]
    public void InvalidPrecisionIsRejected(int decimals) =>
        Assert.Throws<ArgumentException>(() => EstimatePricing.Calculate(
            Draft(Pinned("count", "1", Row("r", "1", "")), new PricingPolicy("INR", decimals)), [Rate("w", "each", "1")]));

    // ------------------------------------------------------------- RA bills

    [Fact]
    public void BillAmountRoundsAwayFromZeroAndCarriesPreviousTotals()
    {
        var agreement = new AgreementSchedule("Contractor", "v1", 1, [new AgreementWork("w1", "C1", "Spec", "m²", "S", [], null, 10.005m)]);
        var earlier = new RaBill("b1", "Contractor", "v1", 1, "2026-01-01", []) with
        {
            Final = true,
            Lines = [new BillLine("w1", "C1", "Spec", "m²", 10.005m, 0, 2, 0, 20.01m, "")]
        };
        var bill = new RaBill("b2", "Contractor", "v1", 2, "2026-02-01",
            [new BillItem("w1", "area", [Row("r", "1", "1 m²")])]);
        var line = BillPricing.Calculate(bill, agreement, [earlier]).Single();
        Assert.Equal(2m, line.PreviousQuantity);
        Assert.Equal(20.01m, line.PreviousAmount);
        Assert.Equal(1m, line.ThisQuantity);
        Assert.Equal(10.01m, line.ThisAmount);
        Assert.Equal(3m, line.UpToDateQuantity());
        Assert.Equal(30.02m, line.UpToDateAmount());
    }
}
