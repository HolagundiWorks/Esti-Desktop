using System.Globalization;
using Esti.Application;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Automation;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private void ShowDashboard()
    {
        if (project is not { } owner || projectPath is not { } path) return;
        var saved = workbook.OpenReadOnly(path);
        var profile = saved.Project.Details.Profile;
        var agreements = workbook.ReadAgreements(path, owner.Id);
        var bills = workbook.ReadBills(path, owner.Id);
        var finalBills = bills.Where(bill => bill.Final).ToArray();
        var billAmounts = finalBills.Select(bill => Sum(bill.Lines, line => line.ThisAmount)).ToArray();
        decimal? certified = billAmounts.All(amount => amount.HasValue) ? billAmounts.Sum() : null;

        var page = Show("dashboard", "Project dashboard", ProjectBreadcrumbs());
        page.Children.Add(Label(saved.Project.Details.Name));
        if (readOnly) page.Children.Add(Label("Read-only project"));

        var facts = ProjectOverview.Facts(workbook, path, saved, IsBuilder, TenderResult);
        var notices = ProjectOverview.NeedsAttention(workbook, path, saved, DateOnly.FromDateTime(DateTime.Today), IsBuilder, TenderResult);
        if (notices.Count > 0)
        {
            var attention = WorkspaceSection("Needs attention");
            foreach (var notice in notices)
            {
                var open = OpenArea("Open", () => ShowStage(notice.Section));
                AutomationProperties.SetName(open, $"Open: {notice.Text}");
                attention.Children.Add(Label(notice.Text));
                attention.Children.Add(open);
            }
            page.Children.Add(attention);
        }
        page.Children.Add(WorkflowPanel(ProjectWorkflow.Stages(facts)));

        var design = WorkspaceSection("Design and measurements");
        design.Children.Add(SummaryRow("Building elements", Number(profile.ElementSetup?.Families.Count(item => item.Enabled) ?? 0)));
        design.Children.Add(SummaryRow("Saved measurements", Number(profile.MeasuredElements?.Count ?? 0)));
        design.Children.Add(Actions(OpenArea("Scope of work", ShowElements), OpenArea("Measured elements", ShowMeasuredElements)));

        var estimating = WorkspaceSection("Estimating");
        estimating.Children.Add(SummaryRow("Estimates", Number(saved.Estimates.Count)));
        estimating.Children.Add(OpenArea("Estimate register", () => ShowEstimates()));

        var contract = WorkspaceSection("Contracts and billing");
        contract.Children.Add(SummaryRow("Contractor schedules with a frozen version",
            Number(agreements.Count(agreement => agreement.FrozenVersions().Any()))));
        contract.Children.Add(SummaryRow("Draft RA bills", Number(bills.Count(bill => !bill.Final))));
        contract.Children.Add(SummaryRow("Final RA bills", Number(finalBills.Length)));
        contract.Children.Add(SummaryRow("Certified work amount (₹)", finalBills.Length == 0 ? "No final bills"
            : certified is { } total ? MeasurementBook.Money(total) : "Incomplete bill amounts"));
        contract.Children.Add(Actions(OpenArea("Agreement schedule", () => ShowAgreement()), OpenArea("RA bill register", () => ShowBilling())));

        // A project that arrived as a tender has no design of its own to report.
        if (!facts.ReceivedTender || saved.Estimates.Count > 0) page.Children.Add(Compose(WorkspaceComposition.Paired, design, estimating));
        page.Children.Add(contract);
    }

    // The estimating workflow in order. The first incomplete stage is the next action and carries the primary command.
    private StackPanel WorkflowPanel(IReadOnlyList<WorkflowStage> stages)
    {
        var section = WorkspaceSection("Project workflow");
        var done = stages.Count(stage => stage.State == WorkflowState.Done);
        section.Children.Add(Label($"{done} of {stages.Count} stages complete."));
        var grid = new Grid { RowSpacing = WorkspaceSpacing.Micro, ColumnSpacing = WorkspaceSpacing.Gutter };
        grid.ColumnDefinitions.Add(new() { Width = new GridLength(72) });
        grid.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star), MaxWidth = 200 });
        grid.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        for (var row = 0; row < stages.Count; row++)
        {
            var stage = stages[row];
            grid.RowDefinitions.Add(new() { Height = GridLength.Auto });
            var state = Label(stage.State switch { WorkflowState.Done => "Done", WorkflowState.Next => "Next",
                _ => stage.Optional ? "Optional" : "To do" });
            if (stage.State == WorkflowState.Next) state.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
            var title = Label($"{row + 1}. {stage.Title}");
            var detail = Label(stage.Detail);
            var open = CreateCommandButton(stage.State == WorkflowState.Done ? "Review" : "Open", stage.State == WorkflowState.Next);
            AutomationProperties.SetName(open, $"Open {stage.Title}");
            var target = stage.Section;
            open.Click += async (_, _) => await NavigateToSection(target);
            open.VerticalAlignment = VerticalAlignment.Center;
            foreach (var (cell, column) in new (UIElement, int)[] { (state, 0), (title, 1), (detail, 2), (open, 3) })
            {
                Grid.SetRow((FrameworkElement)cell, row);
                Grid.SetColumn((FrameworkElement)cell, column);
                grid.Children.Add(cell);
                if (cell is TextBlock text) text.VerticalAlignment = VerticalAlignment.Center;
            }
        }
        section.Children.Add(grid);
        return section;
    }

    private Button OpenArea(string label, System.Action open) => Action(label, () =>
    {
        open();
        return Task.CompletedTask;
    });

    private static string Number(int value) => value.ToString("N0", CultureInfo.CurrentCulture);
}
