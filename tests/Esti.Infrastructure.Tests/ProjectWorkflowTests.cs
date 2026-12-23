using Esti.Application;
using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class ProjectWorkflowTests
{
    private static ProjectDetails Details(ProjectProfile? profile = null) =>
        new("PRJ-2026-0001", "Synthetic project", "", "") { Profile = profile ?? new ProjectProfile() };

    [Fact]
    public void ANewProjectStartsAtProjectDetailsAndEverythingElseWaits()
    {
        var stages = ProjectWorkflow.Stages(new WorkflowFacts(Details(), 0, 0, 0));

        Assert.Equal(WorkflowState.Next, stages[0].State);
        Assert.Equal("details", stages[0].Section);
        Assert.All(stages.Skip(1), stage => Assert.Equal(WorkflowState.Pending, stage.State));
        Assert.Equal(["details", "zoning", "building", "scope", "specifications", "mapper", "measurements", "estimate", "approval", "tender", "agreement", "billing"],
            stages.Select(stage => stage.Key));
    }

    [Fact]
    public void TheFirstIncompleteStageIsTheOnlyNextActionEvenWhenLaterStagesAreDone()
    {
        var profile = new ProjectProfile(ClientAddress: "Synthetic address")
        {
            BuildingSetup = new BuildingSetup(0m, [])
        };
        var stages = ProjectWorkflow.Stages(new WorkflowFacts(Details(profile), 1, 0, 0));

        Assert.Equal(WorkflowState.Done, stages.Single(stage => stage.Key == "details").State);
        // Zoning is optional, so it is passed over for the next required step.
        Assert.Equal(WorkflowState.Pending, stages.Single(stage => stage.Key == "zoning").State);
        Assert.Equal(WorkflowState.Done, stages.Single(stage => stage.Key == "building").State);
        Assert.Equal(WorkflowState.Done, stages.Single(stage => stage.Key == "estimate").State);
        Assert.Single(stages, stage => stage.State == WorkflowState.Next);
    }

    [Fact]
    public void SpecificationsOnlyCountAsDoneOnceFrozen()
    {
        var specification = new ProjectSpecification("source", "S1", "Synthetic specification", "m", "Synthetic source", "Category", []);
        var selected = new ProjectProfile { Specifications = [specification] };
        var open = ProjectWorkflow.Stages(new WorkflowFacts(Details(selected), 0, 0, 0)).Single(stage => stage.Key == "specifications");
        var frozen = ProjectWorkflow.Stages(new WorkflowFacts(Details(selected with { SpecificationsFrozenAt = DateTimeOffset.UnixEpoch }),
            0, 0, 0)).Single(stage => stage.Key == "specifications");

        Assert.NotEqual(WorkflowState.Done, open.State);
        Assert.Contains("Freeze", open.Detail);
        Assert.Equal(WorkflowState.Done, frozen.State);
    }

    [Fact]
    public void LaterRecordsDoNotHideAnUnfinishedEarlierStage()
    {
        var profile = new ProjectProfile(ClientAddress: "Synthetic address")
        {
            Zoning = new ProjectZoningSettings("Residential", null, [], null, false, null, null),
            BuildingSetup = new BuildingSetup(0m, [])
        };
        var stages = ProjectWorkflow.Stages(new WorkflowFacts(Details(profile), 2, 1, 3));

        Assert.Equal(WorkflowState.Next, stages.Single(stage => stage.Key == "scope").State);
        Assert.Equal(WorkflowState.Done, stages[^1].State);
        Assert.Equal(["details", "zoning", "building"], stages.TakeWhile(stage => stage.State == WorkflowState.Done).Select(stage => stage.Key));
    }
}