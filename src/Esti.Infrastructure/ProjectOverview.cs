using Esti.Application;

namespace Esti.Infrastructure;

/// <summary>What a dashboard shows for one project, read from its workbook without changing it.</summary>
public sealed record ProjectSummary(string Path, string Code, string OwnCode, string Name, int Estimates, int Tenders, int Bids,
    int DraftBills, int FinalBills, int Unacknowledged, string NextDue, int Unanswered);

public static class ProjectOverview
{
    public static ProjectSummary Read(IProjectWorkbook workbook, string path)
    {
        var project = workbook.OpenReadOnly(path).Project;
        var tenders = workbook.ReadTenders(path, project.Id);
        var bills = workbook.ReadBills(path, project.Id);
        var profile = project.Details.Profile;
        return new(path, project.Details.Number, profile.BuilderCode, project.Details.Name,
            workbook.ListEstimates(path, project.Id).Count, tenders.Count, tenders.Sum(item => item.Bids.Count),
            bills.Count(bill => !bill.Final), bills.Count(bill => bill.Final),
            (profile.Transmittals ?? []).Count(item => item.Direction == "Sent" && item.AcknowledgedBy.Length == 0),
            tenders.Select(item => item.Package.DueDate).Where(due => due.Length > 0).Order(StringComparer.Ordinal).FirstOrDefault() ?? "",
            tenders.Count(item => item.Bids.Count == 0));
    }
}
