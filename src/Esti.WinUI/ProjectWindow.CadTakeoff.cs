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
        var batch = await Working("Reading the takeoff…", () => CadTakeoffCsv.Read(source));
        var page = Show("estimates", "Review Esti CAD Kit takeoff", EstimateBreadcrumbs());
        page.Children.Add(Label($"{batch.Rows.Count} measurement rows · Drawing {batch.DrawingId:D}"));
        var review = CadTakeoffReview.Build(batch, owner.Details.Profile);
        page.Children.Add(Label("Review the draft quantities and their source before creating an unpriced estimate."));
        page.Children.Add(Label(review.Describe()));
        var takeoff = new ListView { Header = "CAD takeoff rows", MaxHeight = 360, ItemsSource = batch.Rows.ToArray() };
        page.Children.Add(AsTable(takeoff, Column<CadTakeoffRow>("Mark", 1, row => row.Mark), Column<CadTakeoffRow>("Floor", 1, row => row.Floor),
            Column<CadTakeoffRow>("Work", 2, row => row.Work), Column<CadTakeoffRow>("Type", 1, row => row.Type),
            Column<CadTakeoffRow>("Quantity", 1, row => $"{row.Quantity}", true), Column<CadTakeoffRow>("Unit", 1, row => row.Unit),
            Column<CadTakeoffRow>("Basis", 3, row => row.Basis)));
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
