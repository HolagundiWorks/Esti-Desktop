using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class MarketRateTests : IDisposable
{
    private readonly string directory = Directory.CreateTempSubdirectory("esti-market-").FullName;
    private MarketRateStore Store => new(Path.Combine(directory, "market-rates.json"));

    [Fact]
    public void EveryStartingItemCanBeMeasuredAndHasASpecificationAndScope()
    {
        Assert.Equal(MarketRateStore.Defaults.Count, MarketRateStore.Defaults.Select(item => item.Code).Distinct().Count());
        foreach (var item in MarketRateStore.Defaults)
        {
            Assert.True(MeasurementCalculator.Compatible(item.Unit, MeasurementTemplate.Find(item.Template)), item.Code);
            Assert.NotEqual("", item.Specification);
            Assert.NotEqual("", item.Scope);
            // The false ceiling is researched with its material, everything else as labour only.
            Assert.Null(item.CompleteRate);
            Assert.True(item.Trade == "False ceiling" ? item.Rate is null : item.MaterialRate is null, item.Code);
        }
    }

    [Fact]
    public void QuotedRatesConvertToMetricAndOwnRatesReplaceTheStartingOnes()
    {
        var putty = Store.Items().Single(item => item.Code == "INT-PT-01");
        Assert.Equal(118.40m, putty.BillingRate(RateType.LabourOnly)); // ₹11 per sq ft
        Assert.Equal("m²", putty.Unit);
        var skirting = Store.Items().Single(item => item.Code == "INT-ST-07");
        Assert.Equal(98.43m, skirting.BillingRate(RateType.LabourOnly)); // ₹30 per running ft

        Store.Save(putty with { Rate = 12m, Source = "Own rate" });
        Store.Save(putty with { Code = "OWN-1", Name = "Synthetic item", Rate = null });
        var items = Store.Items();
        Assert.Equal(12m, items.Single(item => item.Code == "INT-PT-01").Rate);
        Assert.Null(items.Single(item => item.Code == "OWN-1").BillingRate(RateType.LabourOnly));
        Assert.Equal(MarketRateStore.Defaults.Count + 1, items.Count);
        Assert.Throws<ArgumentException>(() => Store.Save(putty with { QuotedUnit = "bag" }));
    }

    [Fact]
    public void ARateSavedAsWithMaterialIsReadAsTheWithMaterialRate()
    {
        var ceiling = Store.Items().Single(item => item.Code == "INT-FC-01");
        Store.Save(ceiling with { Rate = 90m, MaterialRate = null, WithMaterial = true });
        var read = Store.Items().Single(item => item.Code == "INT-FC-01");
        Assert.Equal(90m, read.MaterialRate);
        Assert.Null(read.Rate);
    }

    [Fact]
    public void TheDescriptionSaysOnceWhatTheRateIncludes()
    {
        var complete = RateTypes.Describe("Painting.", RateType.Complete);
        var labour = RateTypes.Describe(complete, RateType.LabourOnly);
        Assert.Equal($"Painting. {RateType.LabourOnly.Clause()}", labour);
    }

    [Fact]
    public void TheCompleteSorRateIsNotUsedForLabourOnly()
    {
        var work = new WorkDefinition("w", 1, "Synthetic plaster", "m²", "Works", "t", "test", "test", "") { Rate = "100", Currency = "INR" };
        var item = new DraftItem("a", "Civil works", "", "Plaster", "floor", "w", 1,
            [new("1", "Wall", false, "1", "2", "3", "", "", "")]);
        decimal? Total(DraftItem priced) => EstimatePricing.Calculate(new DraftEstimate(1, [priced]), [work]).Total;
        Assert.Equal(600m, Total(item));
        Assert.Null(Total(item with { RateType = RateType.LabourOnly }));
        Assert.Equal(240m, Total(item with { RateType = RateType.LabourOnly,
            Pricing = new ItemPricing(40m, "Quote", 1, [], []) { ManualUnit = "m²" } }));
    }

    public void Dispose() => Directory.Delete(directory, true);
}
