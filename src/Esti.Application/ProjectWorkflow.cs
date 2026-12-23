using Esti.Domain;

namespace Esti.Application;

public enum WorkflowState { Done, Next, Pending }

/// <summary>One step of a project's workflow and the workspace that completes it. Optional steps are never "next".</summary>
public sealed record WorkflowStage(string Key, string Title, string Detail, string Section, WorkflowState State, bool Optional = false);

/// <summary>What has been recorded for a project, independent of how it is stored.</summary>
public sealed record WorkflowFacts(ProjectDetails Details, int Estimates, int FrozenAgreements, int FinalBills)
{
    /// <summary>The contractor's edition, which prices tenders and runs the work, rather than the engineer's office.</summary>
    public bool Builder { get; init; }
    public int Approved { get; init; }
    public int Tenders { get; init; }
    public int Bids { get; init; }
    /// <summary>A builder's project that came from a tender package.</summary>
    public bool ReceivedTender { get; init; }
    public bool BidStarted { get; init; }
    public bool BidSubmitted { get; init; }
    /// <summary>The builder's record of the outcome: Won, Lost or empty.</summary>
    public string Result { get; init; } = "";
    public int Tasks { get; init; }
    /// <summary>A quantity mapper sends quantities to an estimate.</summary>
    public bool Mapped { get; init; }
}

/// <summary>
/// Derives the ordered workflow from saved project data. The first incomplete required step is the next action.
/// </summary>
public static class ProjectWorkflow
{
    private sealed record Step(string Key, string Title, string Detail, string Section, bool Done, bool Optional = false);

    public static IReadOnlyList<WorkflowStage> Stages(WorkflowFacts facts)
    {
        var steps = facts.Builder && facts.ReceivedTender ? ForTender(facts) : ForDesign(facts);
        var next = steps.FindIndex(step => !step.Done && !step.Optional);
        // A lost tender leaves nothing to do.
        if (facts.Result == "Lost") next = -1;
        return [.. steps.Select((step, index) => new WorkflowStage(step.Key, step.Title, step.Detail, step.Section,
            step.Done ? WorkflowState.Done : index == next ? WorkflowState.Next : WorkflowState.Pending, step.Optional))];
    }

    private static List<Step> ForTender(WorkflowFacts facts) =>
    [
        new("price", "Price the bid", facts.BidStarted ? "Bid draft saved." : "Enter your rates beside each specification.", "tenders",
            facts.BidStarted || facts.BidSubmitted),
        new("submit", "Submit the bid", facts.BidSubmitted ? "Submitted." : "Submit and send the bid file to the issuer.", "tenders", facts.BidSubmitted),
        new("result", "Record the result", facts.Result.Length > 0 ? $"{facts.Result}." : "Set the tender to Won or Lost when you hear.", "tenders",
            facts.Result == "Won"),
        Agreement(facts, "Set up the agreement from your winning bid."),
        Schedule(facts),
        Billing(facts)
    ];

    private static List<Step> ForDesign(WorkflowFacts facts)
    {
        var profile = facts.Details.Profile;
        var hasParty = profile.ClientDirectoryDetails is not null || !string.IsNullOrWhiteSpace(profile.ClientAddress) ||
            !string.IsNullOrWhiteSpace(profile.ClientContact);
        var zoning = profile.ZoningAuthority switch
        {
            PlanningAuthority.Hampi => profile.HampiZoning is not null,
            PlanningAuthority.BBMP => profile.BbmpZoning is not null,
            PlanningAuthority.Belagavi => profile.BelagaviZoning is not null,
            PlanningAuthority.HubballiDharwad => profile.HubballiDharwadZoning is not null,
            _ => profile.Zoning is not null
        };
        var scope = profile.ElementSetup?.Families.Count(family => family.Enabled) ?? 0;
        var measured = profile.MeasuredElements?.Count ?? 0;
        var specifications = profile.Specifications?.Count ?? 0;

        List<Step> steps =
        [
            new("details", "Project details", hasParty ? "Client recorded." : "Record the client, site and engineers.", "details", hasParty),
            new("zoning", "Planning and zoning", zoning ? "Zoning inputs saved." : "Check the planning rules for the site.", "project-zoning", zoning, true),
            new("building", "Building and levels", profile.BuildingSetup is null ? "Set the datum, buildings and levels." : "Buildings and levels saved.",
                "levels", profile.BuildingSetup is not null),
            new("scope", "Scope of work", scope == 0 ? "Tick the building elements to estimate." : $"{Count(scope, "element family", "element families")} in scope.",
                "elements", scope > 0),
            new("specifications", "Specifications", specifications == 0 ? "Choose and freeze the project specifications."
                : profile.SpecificationsFrozenAt is null ? $"{specifications} selected. Freeze them before estimating." : "Frozen.",
                "specifications", specifications > 0 && profile.SpecificationsFrozenAt is not null),
            // Comes once the specifications are frozen; a project already measured by hand has passed it by.
            new("mapper", "Quantity mapper", facts.Mapped ? "Quantities are wired to the specifications." : "Wire sizes to the frozen specifications.",
                "mapper", facts.Mapped, !facts.Mapped && (measured > 0 || facts.Estimates > 0)),
            new("measurements", "Measurements", measured == 0 ? "Measure the elements in scope." : $"{Count(measured, "measured element", "measured elements")}.",
                "measured-elements", measured > 0),
            new("estimate", "Estimate", facts.Estimates == 0 ? "Create the estimate from the measured scope." : $"{Count(facts.Estimates, "estimate", "estimates")}.",
                "estimates", facts.Estimates > 0)
        ];
        if (facts.Builder)
        {
            steps.Add(Agreement(facts, "Enter your agreed rates and freeze them."));
            steps.Add(Schedule(facts));
        }
        else
        {
            steps.Add(new("approval", "Approval", facts.Approved == 0 ? "Price the estimate and approve it." : "Approved.", "estimates", facts.Approved > 0, Lapsed(facts)));
            steps.Add(new("tender", "Tender", facts.Tenders == 0 ? "Call for tender from the approved estimate."
                : facts.Bids == 0 ? "Called. Import the bids as they arrive." : $"{Count(facts.Bids, "bid", "bids")} received.", "tenders", facts.Bids > 0, Lapsed(facts)));
            steps.Add(Agreement(facts, "Freeze the contractor's rates."));
        }
        steps.Add(Billing(facts));
        return steps;
    }

    // An office that agreed rates without a tender has passed these by.
    private static bool Lapsed(WorkflowFacts facts) => facts.Tenders == 0 && facts.FrozenAgreements > 0;

    private static Step Agreement(WorkflowFacts facts, string todo) => new("agreement", "Agreement schedule",
        facts.FrozenAgreements == 0 ? todo : $"{Count(facts.FrozenAgreements, "frozen schedule", "frozen schedules")}.", "agreement",
        facts.FrozenAgreements > 0);

    private static Step Schedule(WorkflowFacts facts) => new("schedule", "Schedule",
        facts.Tasks == 0 ? "Plan the work and its dates." : $"{Count(facts.Tasks, "task", "tasks")}.", "schedule", facts.Tasks > 0, true);

    private static Step Billing(WorkflowFacts facts) => new("billing", "RA bills",
        facts.FinalBills == 0 ? "Measure work done and finalise bills." : $"{Count(facts.FinalBills, "final bill", "final bills")}.", "billing",
        facts.FinalBills > 0);

    private static string Count(int value, string one, string many) => $"{value} {(value == 1 ? one : many)}";
}
