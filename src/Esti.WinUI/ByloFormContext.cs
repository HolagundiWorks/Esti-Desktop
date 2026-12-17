using Esti.Domain;
using Esti.Infrastructure.Reports;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

internal sealed record ByloFormContext(ProjectZoningDraft? Draft,
    Action<Func<ProjectZoningDraft>, Func<bool>, Action> Bind,
    Func<IReadOnlyList<(string Label, string Value)>> ReportDetails)
{
    internal void Register(params (string Key, Control Field, bool Numeric)[] fields) =>
        ProjectZoningForm.Bind(Draft, Bind, null, null, fields);

    internal ReportDocument IncludeProject(ReportDocument report) =>
        report with { Cover = [.. ReportDetails(), .. report.Cover] };
}
