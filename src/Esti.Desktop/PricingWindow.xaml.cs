using System.Collections.ObjectModel;
using System.Data.Common;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Esti.Application;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.Win32;

namespace Esti.Desktop;

public partial class PricingWindow : WorkspaceView
{
    private readonly IProjectWorkbook store;
    private readonly string path;
    private readonly Project project;
    private readonly Estimate estimate;
    private readonly bool readOnly;
    private readonly IReadOnlyList<WorkDefinition> resources;
    private readonly ObservableCollection<ComponentEntry> components = [];
    private readonly ObservableCollection<MarkupEntry> markups = [];
    private DraftEstimate draft;
    private PricedEstimate price = null!;
    private bool refreshing;
    private string? selectedItemId;
    private sealed record ComponentEntry(RateComponent Value, string Label);
    private sealed record MarkupEntry(RateMarkup Value)
    {
        public string Label => $"{Value.Name} · {Value.Percent}%";
    }
    public sealed record SummaryRow(string Package, string Chapter, decimal? Amount);
    public sealed record IssueChoice(string Label, ApprovedEstimate? Snapshot);

    public PricingWindow(IProjectWorkbook store, string path, Project project, Estimate estimate, bool readOnly, string? itemId = null)
    {
        InitializeComponent();
        this.store = store;
        this.path = path;
        this.project = project;
        this.estimate = estimate;
        this.readOnly = readOnly;
        selectedItemId = itemId;
        Title = $"{estimate.Details.Name} · Pricing and issue";
        resources = store.OpenReadOnly(path).Resources;
        draft = store.ReadDraft(path, project.Id, estimate.Id);
        ComponentSource.ItemsSource = resources.Where(resource => resource.Rate.Length > 0 &&
            resource.Catalogue is "Materials" or "Labour" or "Machinery").ToArray();
        ComponentList.ItemsSource = components;
        MarkupList.ItemsSource = markups;
        Refresh();
    }

    private void Refresh()
    {
        refreshing = true;
        Currency.Text = draft.PricingPolicy.Currency;
        Decimals.Text = draft.PricingPolicy.Decimals.ToString(CultureInfo.InvariantCulture);
        Away.IsChecked = draft.PricingPolicy.RoundAwayFromZero;
        var issues = store.ReadApprovals(path, project.Id, estimate.Id);
        var current = issues.FirstOrDefault(i => draft.Approved && i.Revision == draft.RevisionNumber);
        Issues.ItemsSource = new[] { new IssueChoice($"Revision {draft.RevisionNumber}",current) }
            .Concat(issues.Where(i => i != current).Select(i => new IssueChoice($"Approved {i.Revision}",i))).ToArray();
        Issues.SelectedIndex = 0;
        refreshing = false;
        Display();
    }

    private void SelectIssue(object sender, SelectionChangedEventArgs args)
    {
        if (!refreshing) Display();
    }

    private void Display()
    {
        var issue = (Issues.SelectedItem as IssueChoice)?.Snapshot;
        price = issue?.Pricing ?? EstimatePricing.Calculate(draft, resources);
        Lines.ItemsSource = price.Lines;
        Lines.SelectedItem = price.Lines.FirstOrDefault(line => line.ItemId == selectedItemId) ?? price.Lines.FirstOrDefault();
        Abstract.ItemsSource = price.Lines.GroupBy(line => (line.Package, line.Chapter))
            .Select(group => new SummaryRow(group.Key.Package, group.Key.Chapter,
                group.All(line => line.Amount.HasValue) ? group.Sum(line => line.Amount) : null)).ToArray();
        Statement.ItemsSource = price.Lines.SelectMany(line => line.Resources).GroupBy(use =>
            (use.ResourceId,use.Version,use.Description,use.Unit)).Select(group =>
            new {group.Key.Description, group.Key.Unit, Quantity = group.Sum(use => use.Quantity)}).ToArray();
        Editor.IsEnabled = !readOnly && !draft.Approved && issue is null;
        ApproveButton.IsEnabled = Editor.IsEnabled && price.CanApprove;
        BranchButton.IsEnabled = !readOnly && draft.Approved && Issues.SelectedIndex == 0;
        Status.Text = (issue is null ? $"Draft {draft.RevisionNumber}" : $"Approved {issue.Revision} · {issue.ApprovedBy}") +
            (price.Total is { } total ? $" · {price.Policy.Currency} {total}" : " · Resolve pricing and measurement diagnostics.");
    }

    private void SelectLine(object sender, SelectionChangedEventArgs args)
    {
        if (Lines.SelectedItem is not PricedLine line) return;
        selectedItemId = line.ItemId;
        var source = (Issues.SelectedItem as IssueChoice)?.Snapshot?.Draft ?? draft;
        NestedSource.ItemsSource = source.Items.Where(item => item.Id != line.ItemId).ToArray();
        var settings = source.Items.First(item => item.Id == line.ItemId).Pricing;
        Manual.Text = settings?.ManualRate?.ToString(CultureInfo.InvariantCulture) ?? "";
        ManualUnit.Text = settings?.ManualUnit ?? "";
        ManualUnit.ToolTip = $"Leave blank to use the measurement unit ({line.QuantityUnit}).";
        Reason.Text = settings?.Reason ?? "";
        Basis.Text = settings?.Basis.ToString(CultureInfo.InvariantCulture) ?? "1";
        components.Clear();
        foreach (var component in settings?.Components ?? [])
            components.Add(new(component, ComponentLabel(component)));
        markups.Clear();
        foreach (var markup in settings?.Markups ?? []) markups.Add(new(markup));
    }

    private string ComponentLabel(RateComponent component) =>
        $"{(component.NestedItemId is { } id ? draft.Items.FirstOrDefault(item => item.Id == id)?.Description ?? id :
            resources.FirstOrDefault(r => r.Id == component.ResourceId && r.Version == component.Version)?.Name ?? component.ResourceId)}" +
        $" · {component.Consumption} {component.Unit}";

    private static decimal Number(string text, string label) =>
        decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number)
            ? number : throw new ArgumentException($"Enter {label} as a decimal using a point.");

    private void AddComponent(object sender, RoutedEventArgs args) => Run(() =>
    {
        if (ComponentSource.SelectedItem is not WorkDefinition resource) throw new ArgumentException("Select a pinned component.");
        var unit = ComponentUnit.Text.Trim();
        if (unit.Length == 0) unit = resource.Unit;
        if (unit.Length == 0) throw new ArgumentException("Enter the billing unit specified for this rate.");
        var component = new RateComponent(resource.Id, resource.Version, Number(Consumption.Text, "consumption"), unit);
        components.Add(new(component, ComponentLabel(component)));
    });

    private void RemoveComponent(object sender, RoutedEventArgs args)
    {
        if (ComponentList.SelectedItem is ComponentEntry entry) components.Remove(entry);
    }

    private void AddNested(object sender, RoutedEventArgs args) => Run(() =>
    {
        if (NestedSource.SelectedItem is not DraftItem item) throw new ArgumentException("Select a nested work item.");
        var unit = ComponentUnit.Text.Trim();
        if (unit.Length == 0) unit = MeasurementTemplate.Find(item.Template).Unit;
        var component = new RateComponent("",0,Number(Consumption.Text,"consumption"),unit) { NestedItemId = item.Id };
        components.Add(new(component,ComponentLabel(component)));
    });

    private void AddMarkup(object sender, RoutedEventArgs args) => Run(() =>
        markups.Add(new(new(MarkupName.Text.Trim(), Number(MarkupPercent.Text, "markup percent")))));

    private void RemoveMarkup(object sender, RoutedEventArgs args)
    {
        if (MarkupList.SelectedItem is MarkupEntry entry) markups.Remove(entry);
    }

    private void Save(object sender, RoutedEventArgs args) => Run(() =>
    {
        if (Lines.SelectedItem is not PricedLine line) throw new ArgumentException("Select a work item first.");
        if (!int.TryParse(Decimals.Text, out var decimals)) throw new ArgumentException("Enter the number of decimal places.");
        var settings = new ItemPricing(string.IsNullOrWhiteSpace(Manual.Text) ? null : Number(Manual.Text, "manual rate"),
            Reason.Text.Trim(), Number(Basis.Text, "analysis basis"), components.Select(c => c.Value).ToArray(),
            markups.Select(m => m.Value).ToArray()) { ManualUnit = ManualUnit.Text.Trim() };
        if (settings.ManualRate is not null && settings.Components.Count > 0)
            throw new ArgumentException("Choose either a manual rate or component analysis.");
        if (settings.Markups.Count > 0 && settings.Components.Count == 0)
            throw new ArgumentException("Add components before applying markups.");
        var changed = draft with
        {
            PricingPolicy = new PricingPolicy(Currency.Text.Trim().ToUpperInvariant(), decimals, Away.IsChecked == true),
            Items = draft.Items.Select(item => item.Id == line.ItemId ? item with { Pricing = settings } : item).ToArray()
        };
        EstimatePricing.Calculate(changed, resources);
        draft = store.SaveDraft(path, project.Id, estimate.Id, changed);
        Display();
        Lines.SelectedItem = price.Lines.First(item => item.ItemId == line.ItemId);
    });

    private void Approve(object sender, RoutedEventArgs args) => Run(() =>
    {
        if (MessageBox.Show(Shell, "Approve the saved revision and freeze its inputs and totals?", Title,
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        store.Approve(path, project.Id, estimate.Id, draft.Version, Approver.Text);
        Reload();
    });

    private void Branch(object sender, RoutedEventArgs args) => Run(() =>
    {
        store.StartNextRevision(path, project.Id, estimate.Id, draft.Version);
        Reload();
    });

    private void Reload()
    {
        draft = store.ReadDraft(path, project.Id, estimate.Id);
        Refresh();
    }

    private void ExportPriced(object sender, RoutedEventArgs args) => Export(true);
    private void Review(object sender, RoutedEventArgs args) => Run(() =>
        _ = new IssueReviewWindow(store.ReadApprovals(path,project.Id,estimate.Id)).ShowInWorkspace());
    private void ExportUnpriced(object sender, RoutedEventArgs args) => Export(false);
    private void Export(bool priced) => Run(() =>
    {
        var dialog = new SaveFileDialog { AddExtension = true, Filter = "Excel (*.xlsx)|*.xlsx|PDF (*.pdf)|*.pdf|CSV (*.csv)|*.csv|JSON (*.json)|*.json" };
        if (dialog.ShowDialog(Shell) != true) return;
        var issue = (Issues.SelectedItem as IssueChoice)?.Snapshot;
        var title = $"{issue?.Project.Details.Name ?? project.Details.Name} · {issue?.Estimate.Name ?? estimate.Details.Name}";
        EstimateExport.Write(dialog.FileName, title, issue is null ? $"DRAFT · Revision {draft.RevisionNumber}" :
            $"APPROVED · Revision {issue.Revision} · {issue.ApprovedAt:yyyy-MM-dd}", price, priced,
            new EstimateExport.ReportContext(issue?.Project.Details ?? project.Details,
                issue?.Estimate ?? estimate.Details, issue?.Draft ?? draft, issue?.ApprovedBy,
                EstimateExport.RateBasisOf(issue?.Draft ?? draft, resources)));
        Status.Text = $"Exported {Path.GetFileName(dialog.FileName)}";
    });

    private void Run(Action action)
    {
        try { action(); }
        catch (Exception error) when (error is IOException or InvalidDataException or DbException or ArgumentException
            or InvalidOperationException or UnauthorizedAccessException or OverflowException)
        { Status.Text = error.Message; }
    }
}
