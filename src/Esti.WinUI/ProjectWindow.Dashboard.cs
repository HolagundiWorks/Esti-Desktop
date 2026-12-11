using System.Globalization;
using Microsoft.UI.Xaml.Controls;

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

        var page = Show("dashboard", "Dashboard", ProjectBreadcrumbs());
        page.Children.Add(Label(saved.Project.Details.Name));
        if (readOnly) page.Children.Add(Label("Read-only workbook"));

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
        contract.Children.Add(SummaryRow("Certified work amount (INR)", finalBills.Length == 0 ? "No final bills"
            : certified is { } total ? MeasurementBook.Money(total) : "Incomplete bill amounts"));
        contract.Children.Add(Actions(OpenArea("Agreement schedule", () => ShowAgreement()), OpenArea("RA bill register", () => ShowBilling())));

        page.Children.Add(Compose(WorkspaceComposition.Paired, design, estimating));
        page.Children.Add(contract);
    }

    private Button OpenArea(string label, System.Action open) => Action(label, () =>
    {
        open();
        return Task.CompletedTask;
    });

    private static string Number(int value) => value.ToString("N0", CultureInfo.CurrentCulture);
}
