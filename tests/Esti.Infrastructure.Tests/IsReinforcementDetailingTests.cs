using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class IsReinforcementDetailingTests
{
    private static SteelGrade Grade(string name) => IsReinforcementDetailing.SteelGrades.Single(grade => grade.Name == name);

    [Theory]
    [InlineData(8, 0.395)]
    [InlineData(12, 0.889)]
    [InlineData(16, 1.580)]
    [InlineData(25, 3.858)]
    public void UnitMassIsDiameterSquaredOver162(int diameter, double expected) =>
        Assert.Equal((decimal)expected, Math.Round(IsReinforcementDetailing.UnitMass(diameter), 3));

    [Theory]
    [InlineData("Fe 415", 20, 47)]
    [InlineData("Fe 500", 25, 48)]
    [InlineData("Fe 500", 30, 45)]
    public void DevelopmentLengthMatchesTheTabulatedMultipleOfDiameter(string grade, int concrete, int multiple)
    {
        var length = IsReinforcementDetailing.DevelopmentLength(16m, Grade(grade), concrete);
        Assert.Equal(multiple, (int)(length / 16m));
    }

    [Fact]
    public void PlainBarsUseTheUnincreasedBondStressAndCompressionShortensTheLength()
    {
        Assert.Equal(1.2m, IsReinforcementDetailing.BondStress(20, BarSurface.Plain, false));
        Assert.Equal(1.92m, IsReinforcementDetailing.BondStress(20, BarSurface.Deformed, false));
        var tension = IsReinforcementDetailing.DevelopmentLength(16m, Grade("Fe 500"), 25);
        Assert.True(IsReinforcementDetailing.DevelopmentLength(16m, Grade("Fe 500"), 25, compression: true) < tension);
        Assert.Throws<ArgumentException>(() => IsReinforcementDetailing.BondStress(15, BarSurface.Plain, false));
    }

    [Fact]
    public void LapLengthFollowsTheGreaterOfTheDevelopmentAndMinimumRules()
    {
        var grade = Grade("Fe 500");
        var ld = IsReinforcementDetailing.DevelopmentLength(20m, grade, 30);
        Assert.Equal(Math.Max(ld, 600m), IsReinforcementDetailing.LapLength(20m, grade, 30, LapCondition.FlexuralTension));
        Assert.Equal(Math.Max(2m * ld, 600m), IsReinforcementDetailing.LapLength(20m, grade, 30, LapCondition.DirectTension));
        Assert.True(IsReinforcementDetailing.LapLength(20m, grade, 30, LapCondition.Compression) >= 480m);
        Assert.Throws<ArgumentException>(() => IsReinforcementDetailing.LapLength(40m, grade, 30, LapCondition.FlexuralTension));
    }

    [Fact]
    public void StirrupCuttingLengthDeductsBendsAndAddsHooks()
    {
        // 300 × 450 member, 25 mm cover, 8 mm bar: outside 250 × 400, hooks 2 × 80, deductions 3 × 16 + 2 × 24.
        Assert.Equal(1364m, IsReinforcementDetailing.StirrupCuttingLength(300m, 450m, 25m, 8m));
        Assert.Equal(75m, IsReinforcementDetailing.StirrupHookExtension(6m));
        Assert.Throws<ArgumentException>(() => IsReinforcementDetailing.StirrupCuttingLength(40m, 450m, 25m, 8m));
    }

    [Fact]
    public void BendsHooksAndCranksUseTheStatedAllowances()
    {
        Assert.Equal(new[] { 10m, 20m, 30m, 40m }, new[] { 45, 90, 135, 180 }.Select(angle => IsReinforcementDetailing.BendDeduction(10m, angle)));
        Assert.Throws<ArgumentException>(() => IsReinforcementDetailing.BendDeduction(10m, 60));
        Assert.Equal(3180m, IsReinforcementDetailing.HookedBarCuttingLength(3000m, 10m));
        Assert.Equal(3084m, IsReinforcementDetailing.CrankedCuttingLength(3000m, 100m, 2));
    }
}

public sealed class IsMaterialStandardsTests
{
    [Fact]
    public void EveryStandardHasANumberTitleAndClassAndNumbersAreUnique()
    {
        Assert.All(IsMaterialStandards.All, item =>
        {
            Assert.True(item.Number.StartsWith("IS ") || item.Number.StartsWith("SP "));
            Assert.False(string.IsNullOrWhiteSpace(item.Title));
            Assert.False(string.IsNullOrWhiteSpace(item.Classes));
        });
        Assert.Equal(IsMaterialStandards.All.Count, IsMaterialStandards.All.Select(item => item.Number).Distinct().Count());
    }

    [Fact]
    public void FindFiltersByCategoryAndTextIgnoringCase()
    {
        Assert.Contains(IsMaterialStandards.Find("reinforcement", "deformed"), item => item.Number == "IS 1786:2008");
        Assert.Empty(IsMaterialStandards.Find("Cement", "deformed"));
        Assert.Equal(IsMaterialStandards.All.Count, IsMaterialStandards.Find(null, "").Count);
    }
}
