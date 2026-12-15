using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

/// <summary>Ports the ARCHICAL ArchitectCalculatorTest cases, with exact decimal results.</summary>
public sealed class ArchitectCalculatorTests
{
    [Fact]
    public void DetectsMetricArea()
    {
        var result = ArchitectCalculator.Measure("10x20");
        Assert.Equal(MeasureKind.Area, result.Kind);
        Assert.Equal(200m, result.SquareMetres);
        Assert.Equal("m²", result.Unit());
    }

    [Fact]
    public void ConvertsFeetAndInchesArea()
    {
        var result = ArchitectCalculator.Measure("10'6\" × 20'");
        Assert.Equal(MeasureKind.Area, result.Kind);
        Assert.True(result.Imperial);
        Assert.Equal(19.5096384m, result.SquareMetres);
        Assert.Equal("210.00", ArchitectCalculator.Number(result.SquareFeet()));
        Assert.Equal("ft²", result.Unit());
    }

    [Fact]
    public void AcceptsPrimeSymbolsForFeetAndInches() =>
        Assert.Equal(ArchitectCalculator.Measure("10'6\"").Metres, ArchitectCalculator.Measure("10′ 6″").Metres);

    [Fact]
    public void DetectsVolumeFromThreeFactorsAndIncludesEveryFactor()
    {
        var three = ArchitectCalculator.Measure("3 × 4 × 5");
        Assert.Equal(MeasureKind.Volume, three.Kind);
        Assert.Equal(60m, three.CubicMetres);
        Assert.Equal("2,118.88", ArchitectCalculator.Number(three.CubicFeet()));
        Assert.Equal(120m, ArchitectCalculator.Measure("2x3x4x5").CubicMetres);
    }

    [Fact]
    public void BracketedExpressionsStayOneFactor()
    {
        var result = ArchitectCalculator.Measure("(2 + 3) × 4");
        Assert.Equal(MeasureKind.Area, result.Kind);
        Assert.Equal(20m, result.SquareMetres);
        Assert.Equal(MeasureKind.Length, ArchitectCalculator.Measure("(2 x 3)").Kind);
    }

    [Fact]
    public void RunningLengthKeepsFeetUnits()
    {
        var result = ArchitectCalculator.Measure("12'6\"");
        Assert.Equal(MeasureKind.Length, result.Kind);
        Assert.Equal("12.50 ft", $"{ArchitectCalculator.Number(result.Value())} {result.Unit()}");
        Assert.Equal("12' 6\"", ArchitectCalculator.FeetAndInches(result.Feet()));
    }

    [Theory]
    [InlineData("2", "6' 6 3/4\"")]
    [InlineData("0.304799", "1' 0\"")]
    [InlineData("-0.0127", "-0' 1/2\"")]
    [InlineData("-0.000001", "0' 0\"")]
    [InlineData("6.125\"", "0' 6 1/8\"")]
    [InlineData("6.1875\"", "0' 6 3/16\"")]
    public void FormatsLinearImperialResults(string expression, string expected) =>
        Assert.Equal(expected, ArchitectCalculator.FeetAndInches(ArchitectCalculator.Measure(expression).Feet()));

    [Fact]
    public void SummaryShowsDimensionsAndResult()
    {
        Assert.Equal("3 m × 4 m × 5 m  →  60.00 m³", ArchitectCalculator.Summary("3x4x5", ArchitectCalculator.Measure("3x4x5")));
        Assert.Equal("2.00 + 3 m  →  5.00 m", ArchitectCalculator.Summary("2.00+3", ArchitectCalculator.Measure("2.00+3")));
        Assert.Equal("10′6″ × 20′  →  210.00 ft²", ArchitectCalculator.Summary("10'6\"x20'", ArchitectCalculator.Measure("10'6\"x20'")));
    }

    [Theory]
    [InlineData("-")]
    [InlineData("(1+")]
    [InlineData("10'6\"x")]
    [InlineData("1/0")]
    public void IncompleteOrInvalidInputThrowsSoPreviewCanSkipIt(string expression) =>
        Assert.ThrowsAny<Exception>(() => ArchitectCalculator.Measure(expression + "+"));

    [Fact]
    public void PowersAreWholeNumbersAndExact()
    {
        Assert.Equal(16m, Arithmetic.Evaluate("2^4"));
        Assert.Equal(0.25m, Arithmetic.Evaluate("2^-2"));
        Assert.Throws<FormatException>(() => Arithmetic.Evaluate("2^0.5"));
    }
}
