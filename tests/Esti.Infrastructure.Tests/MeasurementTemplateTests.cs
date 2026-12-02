using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class MeasurementTemplateTests
{
    [Theory]
    [InlineData("m³", "Providing and laying in position Reinforced cement concrete for columns", "column")]
    [InlineData("m3", "Earth work excavation for Foundation by mechanical means", "excavation")]
    [InlineData("m3", "Providing brick masonry with common burnt clay bricks", "masonry")]
    [InlineData("m³", "Plain cement concrete levelling course", "slab")]
    [InlineData("m²", "Providing 12 mm cement plaster with cement mortar 1:4", "wall")]
    [InlineData("m2", "Providing and laying vitrified floor tiles", "floor")]
    [InlineData("m", "Providing PVC pipe", "length")]
    [InlineData("kg", "Reinforcement steel bars", "steel")]
    [InlineData("each", "Providing door handle", "count")]
    [InlineData("unknown", "Anything", "count")]
    public void SuggestsTheMeasurementBookDimensionsForTheUnit(string unit, string description, string expected)
    {
        Assert.Equal(expected, MeasurementTemplate.Suggest(unit, description).Key);
    }

    [Fact]
    public void SuggestionsStayCompatibleWithTheRateUnit()
    {
        foreach (var unit in new[] { "m³", "m²", "m", "kg", "each" })
            Assert.True(MeasurementCalculator.Compatible(unit, MeasurementTemplate.Suggest(unit, "")));
    }
}
