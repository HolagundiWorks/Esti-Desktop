using Esti.Application;
using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class EditionWorkflowTests
{
    private static readonly ProjectDetails Empty = new("P-1", "Synthetic", "", "");
    private static string Next(WorkflowFacts facts) =>
        ProjectWorkflow.Stages(facts).SingleOrDefault(stage => stage.State == WorkflowState.Next)?.Key ?? "";

    [Fact]
    public void AReceivedTenderLeadsFromPricingToBilling()
    {
        var facts = new WorkflowFacts(Empty, 0, 0, 0) { Builder = true, ReceivedTender = true };
        Assert.Equal("price", Next(facts));
        Assert.Equal("submit", Next(facts with { BidStarted = true }));
        Assert.Equal("result", Next(facts with { BidSubmitted = true }));
        Assert.Equal("agreement", Next(facts with { BidSubmitted = true, Result = "Won" }));
        Assert.Equal("billing", Next(facts with { BidSubmitted = true, Result = "Won", FrozenAgreements = 1 }));
        Assert.Equal("", Next(facts with { BidSubmitted = true, Result = "Lost" }));
    }

    [Fact]
    public void PassedOverAndOptionalStepsDoNotHoldTheProjectBack()
    {
        var office = new WorkflowFacts(Empty, 1, 0, 0);
        bool Optional(WorkflowFacts facts, string key) => ProjectWorkflow.Stages(facts).Single(stage => stage.Key == key).Optional;
        Assert.False(Optional(office, "tender"));
        // An office that agreed rates without a tender is not asked for one.
        Assert.True(Optional(office with { FrozenAgreements = 1 }, "tender"));
        Assert.True(Optional(office with { FrozenAgreements = 1 }, "approval"));
        Assert.DoesNotContain(ProjectWorkflow.Stages(office), stage => stage.Key == "schedule");
        Assert.DoesNotContain(ProjectWorkflow.Stages(office with { Builder = true }), stage => stage.Key is "tender" or "approval");
        Assert.True(ProjectWorkflow.Stages(office).Single(stage => stage.Key == "zoning").Optional);
    }

    [Fact]
    public void AWinningBidBecomesADraftAgreementAtItsRates()
    {
        var sheet = new DraftItem("item-1", "Civil", "Concrete", "PCC bed", "volume", null, null, []);
        var tender = new TenderPackage("t", "Synthetic", "e", "Estimate", 1, "Office", "", "",
            [new TenderItem(sheet, "C-1", "PCC 1:4:8", "m³", 2)]);
        var blank = TenderBid.Blank(tender) with { Bidder = "Synthetic Builders" };
        Assert.Throws<ArgumentException>(() => TenderAward.Schedule(tender, blank, "2026-Q1"));
        var priced = blank with { Lines = [blank.Lines[0] with { Rate = 4500.5m }] };
        var work = TenderAward.Schedule(tender, priced, "2026-Q1", _ => "row-9").Works.Single();
        Assert.Equal(("row-9", "C-1", "PCC 1:4:8", 4500.5m), (work.SourceId, work.Code, work.Specification, work.Rate));
    }
}
