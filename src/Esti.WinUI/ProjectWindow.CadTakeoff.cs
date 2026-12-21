using Esti.Application;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private async Task ImportCadTakeoff()
    {
        if (readOnly || projectPath is not { } path || project is not { } owner) return;
        var source = await PickOpen(".csv");
        if (source is null) return;
        var batch = await Task.Run(() => CadTakeoffCsv.Read(source));
        var page = Show("estimates", "Review Esti CAD Kit takeoff", EstimateBreadcrumbs());
        page.Children.Add(Label($"{batch.Rows.Count} measurement rows · Drawing {batch.DrawingId:D}"));
        var review = CadTakeoffReview.Build(batch, owner.Details.Profile);
        page.Children.Add(Label("Review the draft quantities and their source before creating an unpriced estimate."));
        page.Children.Add(Label(review.Describe()));
        page.Children.Add(new ListView { Header = "CAD takeoff rows", MaxHeight = 360,
            ItemsSource = batch.Rows.Select(row => $"{row.Mark} · {row.Floor} · {row.Work} · {row.Type} · {row.Quantity} {row.Unit} · {row.Basis}").ToArray() });
        var name = AddText(page, "Estimate name (required)", Path.GetFileNameWithoutExtension(source));
        var create = Action("Create CAD takeoff draft", () =>
        {
            if (!CheckRequiredName(name, "Enter an estimate name.")) return Task.CompletedTask;
            var details = new EstimateDetails(name.Text, EstimateType.Detailed, "Reviewed CAD takeoff");
            var estimate = workbook.CreateEstimateFromCadTakeoff(path, owner, details, batch);
            project = workbook.OpenReadOnly(path).Project;
            ShowDraft(estimate);
            ReportStatus("Unpriced CAD takeoff draft created.");
            return Task.CompletedTask;
        }, true);
        create.IsEnabled = !review.AlreadyImported;
        page.Children.Add(Actions(create, Action("Cancel", () => { ShowEstimates(); return Task.CompletedTask; })));
    }
}
