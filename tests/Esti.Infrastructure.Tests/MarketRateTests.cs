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
            // Only the false ceiling is priced with its material.
            Assert.Equal(item.Trade == "False ceiling", item.WithMaterial);
        }
    }

    [Fact]
    public void QuotedRatesConvertToMetricAndOwnRatesReplaceTheStartingOnes()
    {
        var putty = Store.Items().Single(item => item.Code == "INT-PT-01");
        Assert.Equal(118.40m, putty.BillingRate); // ₹11 per sq ft
        Assert.Equal("m²", putty.Unit);
        var skirting = Store.Items().Single(item => item.Code == "INT-ST-07");
        Assert.Equal(98.43m, skirting.BillingRate); // ₹30 per running ft

        Store.Save(putty with { Rate = 12m, Source = "Own rate" });
        Store.Save(putty with { Code = "OWN-1", Name = "Synthetic item", Rate = null });
        var items = Store.Items();
        Assert.Equal(12m, items.Single(item => item.Code == "INT-PT-01").Rate);
        Assert.Null(items.Single(item => item.Code == "OWN-1").BillingRate);
        Assert.Equal(MarketRateStore.Defaults.Count + 1, items.Count);
        Assert.Throws<ArgumentException>(() => Store.Save(putty with { QuotedUnit = "bag" }));
    }

    public void Dispose() => Directory.Delete(directory, true);
}
