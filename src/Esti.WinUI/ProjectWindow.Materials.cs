using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

/// <summary>The materials an estimate needs, and what is still to be ordered for it.</summary>
public sealed partial class ProjectWindow
{
    private string materialEstimate = "";

    private void ShowMaterialNeeds()
    {
        if (project is null || projectPath is null) return;
        var path = projectPath;
        var owner = project;
        var page = Show("material-needs", "Materials needed", ProjectBreadcrumbs());
        var estimates = workbook.ListEstimates(path, owner.Id);
        if (estimates.Count == 0)
        {
            page.Children.Add(EmptyState("documentation", "No estimates yet. Materials come from the rate analysis of an estimate's items."));
            return;
        }
        var estimate = estimates.FirstOrDefault(item => item.Id == materialEstimate) ?? estimates[0];
        // The latest approved revision is what is being built; a draft is used until there is one.
        var issue = workbook.ReadApprovals(path, owner.Id, estimate.Id).MaxBy(item => item.Revision);
        var resources = issue?.Resources ?? workbook.OpenReadOnly(path).Resources;
        var priced = issue?.Pricing ?? EstimatePricing.Calculate(workbook.ReadDraft(path, owner.Id, estimate.Id), resources);
        var list = MaterialRequirements.For(priced, resources);
        var code = owner.Details.Number.Trim();
        var plan = MaterialPlan.For(list.Materials, Stores, code);

        var source = WorkspaceSection("Estimate");
        var picker = Pick(FormFields(source), "Estimate", estimates.Select(item => new Choice(item.Id, item.Details.Name)), estimate.Id);
        picker.SelectionChanged += (_, _) =>
        {
            if (picker.SelectedItem is not Choice choice || choice.Id == estimate.Id) return;
            materialEstimate = choice.Id;
            ShowMaterialNeeds();
        };
        source.Children.Add(SummaryRow("Quantities from", issue is null ? "The draft" : $"Approved revision {issue.Revision}"));
        source.Children.Add(SummaryRow("Items without a rate analysis", Number(list.WithoutAnalysis.Count)));
        source.Children.Add(SummaryRow("Items not priced yet", Number(list.NotReady.Count)));
        if (list.WithoutAnalysis.Count + list.NotReady.Count > 0)
            source.Children.Add(Label("The materials of those items are not in the list below."));
        page.Children.Add(source);
        if (plan.Materials.Count == 0)
        {
            page.Children.Add(EmptyState("documentation", "No materials found. Add materials to the items under Pricing and issue, Rate analysis."));
            return;
        }

        var materials = new ListView { ItemsSource = plan.Materials.ToArray(), MaxHeight = 320, SelectedIndex = 0 };
        AutomationProperties.SetName(materials, "Materials in the estimate");
        AsTable(materials, Column<MaterialRow>("Material", 3, row => row.Material.Name), Column<MaterialRow>("Code", 1, row => row.Material.Code),
            Column<MaterialRow>("Quantity", 1, row => Quantity(row.Material.Quantity), true), Column<MaterialRow>("Unit", 0.7, row => row.Material.Unit),
            Column<MaterialRow>("Stock item", 2.2, row => row.Item is { } item ? $"{item.Code} · {item.Name}" : row.Problem));
        page.Children.Add(SectionHeading("Materials in the estimate"));
        page.Children.Add(materials);

        var link = WorkspaceSection("Stock item for the selected material");
        var items = Stores.Items();
        var choice = Pick(FormFields(link), "Stock item", ItemChoices(items));
        void Follow() => choice.SelectedItem = ((Choice[])choice.ItemsSource).FirstOrDefault(value => value.Id == (materials.SelectedItem as MaterialRow)?.Item?.Id);
        materials.SelectionChanged += (_, _) => Follow();
        Follow();
        MaterialRequirement Selected() => (materials.SelectedItem as MaterialRow ?? throw new ArgumentException("Select a material.")).Material;
        void Linked(string message)
        {
            ShowMaterialNeeds();
            ReportStatus(message);
        }
        link.Children.Add(Actions(Action("Link stock item", () =>
        {
            RequireRole(UserRole.Estimator, "change stores records");
            var material = Selected();
            var item = items.First(value => value.Id == Chosen(choice, "a stock item"));
            // Refuse units that cannot be converted here, where another item can be chosen.
            _ = MeasurementCalculator.ConvertQuantity(material.Quantity, material.Unit, item.Unit);
            Stores.LinkMaterial(material.ResourceId, item.Id);
            Linked("Stock item linked.");
            return Task.CompletedTask;
        }), Action("Add as stock item", () =>
        {
            RequireRole(UserRole.Estimator, "change stores records");
            var material = Selected();
            if (material.Code.Length == 0) throw new ArgumentException("This material has no code. Add the item under Stores, Items and warehouses, then link it here.");
            var item = Stores.AddItem(material.Code, material.Name, material.Unit, 0);
            Stores.LinkMaterial(material.ResourceId, item.Id);
            Linked($"{item.Code} added to the stock items.");
            return Task.CompletedTask;
        })));
        page.Children.Add(link);

        page.Children.Add(SectionHeading("Still to order"));
        if (plan.Needs.Count == 0)
        {
            page.Children.Add(Label("Link a material to a stock item to see what is still to be ordered."));
            return;
        }
        var needs = new ListView { ItemsSource = plan.Needs.ToArray(), MaxHeight = 320, SelectionMode = ListViewSelectionMode.None };
        AutomationProperties.SetName(needs, "Still to order");
        AsTable(needs, Column<MaterialNeed>("Stock item", 2.6, row => $"{row.Item.Code} · {row.Item.Name}"), Column<MaterialNeed>("Unit", 0.7, row => row.Item.Unit),
            Column<MaterialNeed>("Required", 1, row => Quantity(row.Required), true), Column<MaterialNeed>("Issued", 1, row => Quantity(row.Issued), true),
            Column<MaterialNeed>("On order", 1, row => Quantity(row.OnOrder), true), Column<MaterialNeed>("In stock", 1, row => Quantity(row.InStock), true),
            Column<MaterialNeed>("To order", 1, row => Quantity(row.ToOrder), true));
        page.Children.Add(needs);
        page.Children.Add(Label("Issued and on order are for this project, with draft orders counted. In stock is all the company holds, so other projects may need it too."));
        page.Children.Add(Actions(Action("New order for these", async () =>
        {
            var wanted = plan.Needs.Where(need => need.ToOrder > 0).ToArray();
            if (wanted.Length == 0) throw new ArgumentException("Nothing is left to order for this estimate.");
            var rates = Stores.AverageRates();
            // Ordered in hundredths, rounded up, so the printed quantity times the rate gives the printed amount.
            static decimal Whole(decimal quantity) => decimal.Round(quantity, 2, MidpointRounding.ToPositiveInfinity);
            if (!await CanLeave()) return;
            EditOrder(null, code, wanted.Select(need => new OrderLine(need.Item.Id, Whole(need.ToOrder), rates.GetValueOrDefault(need.Item.Id) ?? 0)).ToArray());
            ReportStatus("Choose the supplier and check each rate before placing the order.");
        }, true)));
    }
}