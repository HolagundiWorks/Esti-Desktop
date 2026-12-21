using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class IssueComparisonAuditTests
{
    private static DraftItem Item(string id, string length, string description, decimal rate) =>
        new(id, "Shell", "Walls", description, "wall", null, null, [new("r", "", false, "1", length, "3", "", "", "")])
        { Pricing = new(rate, "Contract", 1, [], []) };

    private static ApprovedEstimate Issue(int revision, params DraftItem[] items)
    {
        var draft = new DraftEstimate(0, items);
        return new ApprovedEstimate("estimate", revision, "Synthetic approver", DateTimeOffset.UnixEpoch,
            new Project("p", new ProjectDetails("N", "Synthetic", "", ""), 1), new EstimateDetails("Estimate", EstimateType.Detailed, ""),
            draft, [], EstimatePricing.Calculate(draft, []));
    }

    [Fact]
    public void ScopeQuantityAndCostChangesAddUpToTheChangeInTheTotal()
    {
        var before = Issue(1, Item("same", "10", "Same", 100), Item("qty", "10", "Quantity", 100), Item("rate", "10", "Rate", 100),
            Item("gone", "10", "Removed", 100), Item("name", "10", "Old name", 100));
        var after = Issue(2, Item("same", "10", "Same", 100), Item("qty", "12", "Quantity", 100), Item("rate", "10", "Rate", 110),
            Item("new", "5", "Added", 100), Item("name", "10", "New name", 100));

        var deltas = IssueComparison.Compare(before, after).ToDictionary(delta => delta.ItemId);

        Assert.Equal("Unchanged", deltas["same"].Change);
        Assert.Equal("Quantity or pricing changed", deltas["qty"].Change);
        Assert.Equal("Quantity or pricing changed", deltas["rate"].Change);
        Assert.Equal("Removed", deltas["gone"].Change);
        Assert.Equal("Added", deltas["new"].Change);
        Assert.Equal("Scope changed", deltas["name"].Change);
        Assert.Equal(after.Pricing.Total - before.Pricing.Total, deltas.Values.Sum(delta => delta.AmountChange));
        Assert.Equal(-before.Pricing.Lines.Single(line => line.ItemId == "gone").Amount, deltas["gone"].AmountChange);
    }

    [Fact]
    public void RevisionsOfDifferentEstimatesCannotBeCompared()
    {
        var other = Issue(1, Item("a", "10", "A", 100)) with { EstimateId = "other" };
        Assert.Throws<ArgumentException>(() => IssueComparison.Compare(Issue(1, Item("a", "10", "A", 100)), other));
    }

    [Fact]
    public void TenderReturnsReconcileToTheFrozenIssueAndFlagWhatDoesNotMatch()
    {
        var issue = Issue(1, Item("a", "10", "A", 100), Item("b", "10", "B", 100), Item("c", "10", "C", 100));
        var frozenTotal = issue.Pricing.Total;

        var tender = IssueComparison.Tender(issue, [new("a", 90), new("b", 110), new("stray", 5)]);

        Assert.Equal(["Matched", "Matched", "Missing return", "Unmatched return"], tender.Select(line => line.Status));
        Assert.Equal(30m * 90, tender.Single(line => line.ItemId == "a").Amount);
        Assert.Equal(30m * 110, tender.Single(line => line.ItemId == "b").Amount);
        Assert.Equal(30m * 90 + 30m * 110, tender.Where(line => line.Status == "Matched").Sum(line => line.Amount));
        Assert.Equal(frozenTotal, issue.Pricing.Total);
        Assert.Throws<ArgumentException>(() => IssueComparison.Tender(issue, [new("a", 1), new("a", 2)]));
        Assert.Throws<ArgumentException>(() => IssueComparison.Tender(issue, [new("a", -1)]));
    }
}
