using Esti.Domain;

namespace Esti.Application;

public enum WorkflowState { Done, Next, Pending }

/// <summary>One step of the estimating workflow and the workspace that completes it.</summary>
public sealed record WorkflowStage(string Key, string Title, string Detail, string Section, WorkflowState State);

/// <summary>What has been recorded for a project, independent of how it is stored.</summary>
public sealed record WorkflowFacts(ProjectDetails Details, int Estimates, int FrozenAgreements, int FinalBills);

/// <summary>
/// Derives the ordered estimating workflow from saved project data. The first incomplete stage is the next action.
/// </summary>
public static class ProjectWorkflow
{
    public static IReadOnlyList<WorkflowStage> Stages(WorkflowFacts facts)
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

        (string Key, string Title, string Detail, string Section, bool Done)[] steps =
        [
            ("details", "Project details", hasParty ? "Client recorded." : "Record the client, site and engineers.", "details", hasParty),
            ("zoning", "Planning and zoning", zoning ? "Zoning inputs saved." : "Check the planning rules for the site.", "project-zoning", zoning),
            ("building", "Building and levels", profile.BuildingSetup is null ? "Set the datum, buildings and levels." : "Buildings and levels saved.",
                "levels", profile.BuildingSetup is not null),
            ("scope", "Scope of work", scope == 0 ? "Tick the building elements to estimate." : $"{scope} element {(scope == 1 ? "family" : "families")} in scope.",
                "elements", scope > 0),
            ("specifications", "Specifications", specifications == 0 ? "Choose and freeze the project specifications."
                : profile.SpecificationsFrozenAt is null ? $"{specifications} selected. Freeze them before estimating." : "Frozen.",
                "specifications", specifications > 0 && profile.SpecificationsFrozenAt is not null),
            ("measurements", "Measurements", measured == 0 ? "Measure the elements in scope." : $"{measured} measured {(measured == 1 ? "element" : "elements")}.",
                "measured-elements", measured > 0),
            ("estimate", "Estimate", facts.Estimates == 0 ? "Create the estimate from the measured scope." : $"{facts.Estimates} {(facts.Estimates == 1 ? "estimate" : "estimates")}.",
                "estimates", facts.Estimates > 0),
            ("agreement", "Agreement schedule", facts.FrozenAgreements == 0 ? "Freeze the contractor's rates."
                : $"{facts.FrozenAgreements} frozen {(facts.FrozenAgreements == 1 ? "schedule" : "schedules")}.", "agreement", facts.FrozenAgreements > 0),
            ("billing", "RA bills", facts.FinalBills == 0 ? "Measure work done and finalise bills." : $"{facts.FinalBills} final {(facts.FinalBills == 1 ? "bill" : "bills")}.",
                "billing", facts.FinalBills > 0)
        ];
        var next = Array.FindIndex(steps, step => !step.Done);
        return [.. steps.Select((step, index) => new WorkflowStage(step.Key, step.Title, step.Detail, step.Section,
            step.Done ? WorkflowState.Done : index == next ? WorkflowState.Next : WorkflowState.Pending))];
    }
}
