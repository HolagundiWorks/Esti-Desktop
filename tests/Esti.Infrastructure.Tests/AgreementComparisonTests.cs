using Esti.Application;
using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class AgreementComparisonTests
{
    private static WorkDefinition Sor(string id, string row, string rate) =>
        new(id, 1, id, "m²", "Fixture", "Fixture", $"Synthetic SOR · {row}", "Synthetic", "") { Currency = "INR", Rate = rate, Code = row };

    private static DraftItem Item(string id, string? resource, string length) =>
        new(id, "Shell", "Walls", id, "wall", resource, resource is null ? null : 1, [new("r", "", false, "1", length, "3", "", "", "")]);

    private static ApprovedEstimate Approved(params DraftItem[] items)
    {
        WorkDefinition[] resources = [Sor("res-1", "row-1", "100"), Sor("res-2", "row-2", "50")];
        var draft = new DraftEstimate(0, items);
        return new ApprovedEstimate("e", 1, "Synthetic approver", DateTimeOffset.UnixEpoch,
            new Project("p", new ProjectDetails("N", "Synthetic", "", ""), 1), new EstimateDetails("Estimate", EstimateType.Detailed, ""),
            draft, resources, EstimatePricing.Calculate(draft, resources));
    }

    private static AgreementWork Work(string row, decimal? baseRate, decimal? overrideRate = null) =>
        new(row, row, $"Work {row}", "m²", "Synthetic", [], baseRate, overrideRate);

    [Fact]
    public void AgreedRatesAreAppliedToTheApprovedQuantitiesSoTotalsCompare()
    {
        var estimate = Approved(Item("a", "res-1", "10"));
        var agreement = new AgreementSchedule("Synthetic contractor", "2026-Q1", 0, [Work("row-1", 100, 90)]);

        var comparison = AgreementComparer.Compare(estimate, agreement);

        var line = Assert.Single(comparison.Lines);
        Assert.Equal(ComparisonStatus.Compared, line.Status);
        Assert.Equal(30m, line.EstimateQuantity);
        Assert.Equal(3000m, line.EstimateAmount);
        Assert.Equal(2700m, line.AgreedAmount);
        Assert.Equal(-300m, line.Difference);
        Assert.Equal(-300m, comparison.Difference);
    }

    [Fact]
    public void WorksOnlyOneSideHasAreListedApartFromTheTotals()
    {
        var estimate = Approved(Item("a", "res-1", "10"), Item("b", "res-2", "10"), Item("custom", null, "10"));
        var agreement = new AgreementSchedule("Synthetic contractor", "2026-Q1", 0, [Work("row-1", 100), Work("row-9", 10)]);

        var comparison = AgreementComparer.Compare(estimate, agreement);

        Assert.Equal(1, comparison.Count(ComparisonStatus.Compared));
        Assert.Equal("row-2", Assert.Single(comparison.Lines, line => line.Status == ComparisonStatus.NotInAgreement).SourceId);
        Assert.Equal("row-9", Assert.Single(comparison.Lines, line => line.Status == ComparisonStatus.NotInEstimate).SourceId);
        Assert.Equal(1, comparison.Count(ComparisonStatus.CustomItem));
        Assert.Equal(3000m, comparison.EstimateTotal);
        Assert.Equal(3000m, comparison.AgreedTotal);
    }

    [Fact]
    public void AnAgreementItemWithoutARateIsFlaggedNotPricedAsZero()
    {
        var comparison = AgreementComparer.Compare(Approved(Item("a", "res-1", "10")),
            new AgreementSchedule("Synthetic contractor", "2026-Q1", 0, [Work("row-1", null)]));

        var line = Assert.Single(comparison.Lines);
        Assert.Equal(ComparisonStatus.NoAgreedRate, line.Status);
        Assert.Null(line.AgreedAmount);
        Assert.Equal(0m, comparison.AgreedTotal);
    }

    [Fact]
    public void RepeatedWorksInOneEstimateAreSummedBeforeComparing()
    {
        var estimate = Approved(Item("a", "res-1", "10"), Item("b", "res-1", "20"));
        var comparison = AgreementComparer.Compare(estimate, new AgreementSchedule("Synthetic contractor", "2026-Q1", 0, [Work("row-1", 100)]));

        var line = Assert.Single(comparison.Lines);
        Assert.Equal(90m, line.EstimateQuantity);
        Assert.Equal(9000m, line.EstimateAmount);
    }
}
