using Esti.Application;
using Esti.Domain;

namespace Esti.Infrastructure;

public sealed record TenderRow(string TenderId, string Title, string Due, int Bids);

public sealed record DocumentRow(string Reference, string Date, string Direction, string Party, string Subject, string Acknowledged);

/// <summary>What the company's pages show for one project, read from its workbook without changing it.</summary>
public sealed record ProjectSummary(string Path, string Code, string OwnCode, string Name, string Client, int Estimates,
    int StagesDone, int Stages, string NextStep, int DraftBills, int FinalBills,
    IReadOnlyList<TenderRow> Tenders, IReadOnlyList<DocumentRow> Documents, IReadOnlyList<ProjectTask> Tasks, string ScheduleStart)
{
    public int Bids => Tenders.Sum(item => item.Bids);
    public int Unanswered => Tenders.Count(item => item.Bids == 0);
    public int Unacknowledged => Documents.Count(item => item.Direction == "Sent" && item.Acknowledged.Length == 0);
    public string NextDue => Tenders.Select(item => item.Due).Where(due => due.Length > 0).Order(StringComparer.Ordinal).FirstOrDefault() ?? "";
}

public static class ProjectOverview
{
    public static ProjectSummary Read(IProjectWorkbook workbook, string path)
    {
        // The read-only view serves projects saved by earlier versions, which stay as they are until opened.
        var view = workbook.OpenReadOnly(path);
        var project = view.Project;
        var tenders = workbook.ReadTenders(path, project.Id);
        var bills = workbook.ReadBills(path, project.Id);
        var profile = project.Details.Profile;
        var estimates = view.Estimates.Count;
        var final = bills.Count(bill => bill.Final);
        var stages = ProjectWorkflow.Stages(new WorkflowFacts(project.Details, estimates,
            workbook.ReadAgreements(path, project.Id).Count(agreement => agreement.FrozenVersions().Any()), final));
        return new(path, project.Details.Number, profile.BuilderCode, project.Details.Name, project.Details.Client, estimates,
            stages.Count(stage => stage.State == WorkflowState.Done), stages.Count,
            stages.FirstOrDefault(stage => stage.State == WorkflowState.Next)?.Title ?? "", bills.Count - final, final,
            tenders.Select(item => new TenderRow(item.Package.TenderId, $"{item.Package.EstimateName} · revision {item.Package.Revision}",
                item.Package.DueDate, item.Bids.Count)).ToArray(),
            (profile.Transmittals ?? []).Select(item => new DocumentRow(item.Reference, item.Date, item.Direction, item.Party,
                item.Subject, item.AcknowledgedBy)).ToArray(), profile.Tasks ?? [], profile.ScheduleStart);
    }
}
