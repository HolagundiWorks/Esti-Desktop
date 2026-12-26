using Esti.Application;
using Esti.Domain;

namespace Esti.Infrastructure;

public sealed record TenderRow(string TenderId, string Title, string Due, int Bids);

public sealed record DocumentRow(string Reference, string Date, string Direction, string Party, string Subject, string Acknowledged);

/// <summary>What the company's pages show for one project, read from its workbook without changing it.</summary>
public sealed record ProjectSummary(string Path, string Code, string OwnCode, string Name, string Client, int Estimates,
    int StagesDone, int Stages, string NextStep, int DraftBills, int FinalBills,
    IReadOnlyList<TenderRow> Tenders, IReadOnlyList<DocumentRow> Documents, IReadOnlyList<ProjectTask> Tasks, string ScheduleStart, string NextSection)
{
    public IReadOnlyList<AttentionItem> Attention { get; init; } = [];
    public WorkCalendar? WorkCalendar { get; init; }

    public int Bids => Tenders.Sum(item => item.Bids);
    public int Unanswered => Tenders.Count(item => item.Bids == 0);
    public int Unacknowledged => Documents.Count(item => item.Direction == "Sent" && item.Acknowledged.Length == 0);
    public string NextDue => Tenders.Select(item => item.Due).Where(due => due.Length > 0).Order(StringComparer.Ordinal).FirstOrDefault() ?? "";
}

public static class ProjectOverview
{
    /// <summary>What the workflow is derived from. <paramref name="result"/> gives the builder's Won or Lost for a tender.</summary>
    public static WorkflowFacts Facts(IProjectWorkbook workbook, string path, WorkbookView view, bool builder = false,
        Func<string, string>? result = null)
    {
        var project = view.Project;
        var tenders = workbook.ReadTenders(path, project.Id);
        var bids = tenders.SelectMany(item => item.Bids).ToArray();
        return new(project.Details, view.Estimates.Count,
            workbook.ReadAgreements(path, project.Id).Count(agreement => agreement.FrozenVersions().Any()),
            workbook.ReadBills(path, project.Id).Count(bill => bill.Final))
        {
            Builder = builder,
            Approved = view.Estimates.Count(estimate => workbook.ReadApprovals(path, project.Id, estimate.Id).Count > 0),
            Tenders = tenders.Count, Bids = bids.Length,
            ReceivedTender = builder && tenders.Count > 0, BidStarted = bids.Length > 0, BidSubmitted = bids.Any(bid => bid.Version > 0),
            Result = tenders.Select(item => result?.Invoke(item.Package.TenderId) ?? "").FirstOrDefault(value => value is "Won")
                ?? tenders.Select(item => result?.Invoke(item.Package.TenderId) ?? "").FirstOrDefault(value => value is "Lost") ?? "",
            Tasks = project.Details.Profile.Tasks?.Count ?? 0
        };
    }

    public static ProjectSummary Read(IProjectWorkbook workbook, string path, bool builder = false, Func<string, string>? result = null)
    {
        // The read-only view serves projects saved by earlier versions, which stay as they are until opened.
        var view = workbook.OpenReadOnly(path);
        var project = view.Project;
        var tenders = workbook.ReadTenders(path, project.Id);
        var bills = workbook.ReadBills(path, project.Id);
        var profile = project.Details.Profile;
        var final = bills.Count(bill => bill.Final);
        var stages = ProjectWorkflow.Stages(Facts(workbook, path, view, builder, result) with { Mapped = workbook.HasMappedQuantities(path) });
        var next = stages.FirstOrDefault(stage => stage.State == WorkflowState.Next);
        return new(path, project.Details.Number, profile.BuilderCode, project.Details.Name, project.Details.Client, view.Estimates.Count,
            stages.Count(stage => stage.State == WorkflowState.Done), stages.Count, next?.Title ?? "", bills.Count - final, final,
            tenders.Select(item => new TenderRow(item.Package.TenderId, $"{item.Package.EstimateName} · revision {item.Package.Revision}",
                item.Package.DueDate, item.Bids.Count)).ToArray(),
            (profile.Transmittals ?? []).Select(item => new DocumentRow(item.Reference, item.Date, item.Direction, item.Party,
                item.Subject, item.AcknowledgedBy)).ToArray(), profile.Tasks ?? [], profile.ScheduleStart, next?.Section ?? "")
        {
            Attention = NeedsAttention(workbook, path, view, DateOnly.FromDateTime(DateTime.Today), builder, result),
            WorkCalendar = profile.WorkCalendar
        };
    }

    public static IReadOnlyList<AttentionItem> NeedsAttention(IProjectWorkbook workbook, string path, WorkbookView view, DateOnly today,
        bool builder = false, Func<string, string>? result = null)
    {
        var id = view.Project.Id;
        var profile = view.Project.Details.Profile;
        var bills = workbook.ReadBills(path, id);
        var priced = bills.Select(bill => (bill, bill.Final ? bill.Lines : BillPricing.Calculate(bill,
            workbook.BillAgreement(path, id, bill),
            bills.Where(other => other.Contractor.Equals(bill.Contractor, StringComparison.OrdinalIgnoreCase))))).ToArray();
        var tenders = workbook.ReadTenders(path, id).Select(item => new TenderState(item.Package.EstimateName, item.Package.DueDate,
            builder ? item.Bids.Any(bid => bid.Version > 0) : item.Bids.Count > 0,
            builder && result?.Invoke(item.Package.TenderId) is "Won" or "Lost"));
        return Application.Attention.For(today, builder, tenders, profile.Tasks ?? [], profile.ScheduleStart, priced, profile.WorkCalendar);
    }
}
