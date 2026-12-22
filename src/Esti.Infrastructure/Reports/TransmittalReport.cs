using System.Globalization;
using Esti.Domain;

namespace Esti.Infrastructure.Reports;

public static partial class ProjectReports
{
    /// <summary>The covering note that goes with the documents, with a place for the receiver to acknowledge.</summary>
    public static ReportDocument Transmittal(ProjectDetails project, Transmittal transmittal)
    {
        List<(string, string)> cover =
        [
            ("Project code", project.Number), ("Builder code", project.Profile.BuilderCode),
            ("Document", DocumentReference.For(project.Number, transmittal.Reference)), ("Project", project.Name), ("Date", transmittal.Date),
            (transmittal.Direction == "Sent" ? "To" : "From", transmittal.Party), ("Attention", transmittal.Attention),
            ("Subject", transmittal.Subject), ("Purpose", transmittal.Purpose), ("Method", transmittal.Method),
            ("Remarks", transmittal.Remarks),
            ("Acknowledged", transmittal.AcknowledgedDate.Length > 0
                ? $"{transmittal.AcknowledgedBy} on {transmittal.AcknowledgedDate}".Trim() : "Name, signature and date:")
        ];
        var documents = new ReportTable("Documents",
            [new("Sl", 6, ReportAlign.Right), new("Number", 18), new("Title", 50), new("Revision", 10), new("Copies", 8, ReportAlign.Right)],
            transmittal.Documents.Select((document, index) => new ReportRow([(index + 1).ToString(CultureInfo.InvariantCulture),
                document.Reference, document.Title, document.Revision, document.Copies.ToString(CultureInfo.InvariantCulture)])).ToList());
        return new ReportDocument($"Transmittal {DocumentReference.For(project.Number, transmittal.Reference)}", transmittal.Direction,
            cover.Where(row => row.Item2.Length > 0).ToList(), [documents]) { Logo = Logo(project.Profile.CompanyDirectoryDetails) };
    }
}
