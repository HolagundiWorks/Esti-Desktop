using Esti.Domain;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

/// <summary>Estimates by kind of work: civil, finishing, carpentry and the rest, each with main items and sub items.</summary>
public sealed partial class ProjectWindow
{
    /// <summary>On the estimate register: tick the kinds of work the project needs and create an estimate for each.</summary>
    private Expander TradeEstimates(IReadOnlyList<Estimate> estimates)
    {
        var panel = new StackPanel { Spacing = WorkspaceSpacing.Related };
        panel.Children.Add(Label("One estimate for each kind of work, each with its own measurements, total and tender."));
        var boxes = new List<(CheckBox Box, WorkTrade Trade)>();
        foreach (var group in WorkBreakdown.Trades.GroupBy(trade => trade.Group))
        {
            panel.Children.Add(SectionHeading(group.Key));
            foreach (var trade in group)
            {
                var exists = estimates.Any(estimate => estimate.Details.Name.Equals(trade.Name, StringComparison.OrdinalIgnoreCase));
                var box = new CheckBox { Content = exists ? $"{trade.Name} (already created)" : trade.Name, IsEnabled = !exists };
                boxes.Add((box, trade));
                panel.Children.Add(box);
            }
        }
        panel.Children.Add(Action("Create estimates", () =>
        {
            var chosen = boxes.Where(entry => entry.Box.IsChecked == true).Select(entry => entry.Trade).ToArray();
            if (chosen.Length == 0) throw new ArgumentException("Tick at least one kind of work.");
            foreach (var trade in chosen)
                workbook.CreateEstimate(projectPath!, project!.Id, new(trade.Name, trade.Type, $"{trade.Group}: {trade.Name.ToLowerInvariant()}"));
            ShowEstimates();
            ReportStatus($"{chosen.Length} estimate(s) created.");
            return Task.CompletedTask;
        }, true));
        return new Expander { Header = "Estimates by kind of work", Content = panel, HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch };
    }

    /// <summary>Shares out one estimate's items into an estimate for each kind of work. The original is left as it is.</summary>
    private void ShowSplit(Estimate estimate)
    {
        var path = projectPath!;
        var owner = project!;
        var draft = workbook.ReadDraft(path, owner.Id, estimate.Id);
        var page = Show("estimate-edit", "Split by kind of work", EstimateBreadcrumbs());
        if (draft.Items.Count == 0)
        {
            page.Children.Add(Label($"{estimate.Details.Name} has no work items to split."));
            return;
        }
        page.Children.Add(Label($"Check the kind of work suggested for each item of {estimate.Details.Name}. "
            + "Each kind gets its own estimate with these measurements and rates; the original is kept unchanged."));
        var names = WorkBreakdown.Trades.Select(trade => trade.Name).ToArray();
        var pickers = new Dictionary<string, ComboBox>();
        var rows = new StackPanel { Spacing = WorkspaceSpacing.Related };
        foreach (var (item, number) in draft.Items.Select((item, index) => (item, index + 1)))
        {
            var row = new Grid { ColumnSpacing = WorkspaceSpacing.Gutter };
            row.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new() { Width = new GridLength(300) });
            row.Children.Add(Label($"{number}. {item.Description}"));
            var picker = new ComboBox { ItemsSource = names, SelectedItem = WorkBreakdown.Suggest(item).Name, HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Top, IsEnabled = item.CoveredBy is null };
            AutomationProperties.SetName(picker, $"Kind of work for item {number}");
            Grid.SetColumn(picker, 1);
            row.Children.Add(picker);
            pickers[item.Id] = picker;
            rows.Children.Add(row);
        }
        page.Children.Add(rows);
        page.Children.Add(Actions(Action("Create separate estimates", () =>
        {
            var groups = WorkBreakdown.Split(draft.Items, pickers.ToDictionary(entry => entry.Key, entry => (string)entry.Value.SelectedItem));
            var existing = workbook.ListEstimates(path, owner.Id).Select(item => item.Details.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var taken = groups.FirstOrDefault(group => existing.Contains($"{estimate.Details.Name} · {group.Trade.Name}"));
            if (taken.Trade is not null) throw new ArgumentException($"{estimate.Details.Name} · {taken.Trade.Name} already exists.");
            foreach (var (trade, items) in groups)
            {
                var created = workbook.CreateEstimate(path, owner.Id,
                    new($"{estimate.Details.Name} · {trade.Name}", trade.Type, $"Split from {estimate.Details.Name}"));
                var empty = workbook.ReadDraft(path, owner.Id, created.Id);
                workbook.SaveDraft(path, owner.Id, created.Id, empty with { Items = items, PricingPolicy = draft.PricingPolicy });
            }
            ShowEstimates();
            ReportStatus($"{groups.Count} estimate(s) made from {estimate.Details.Name}.");
            return Task.CompletedTask;
        }, true), Action("Cancel", () => { ShowEstimates(estimate.Id); return Task.CompletedTask; })));
    }

    /// <summary>Under a draft: pick a main item and add its sub items to the estimate.</summary>
    private Expander TradePicker(Estimate estimate, Action<IReadOnlyList<DraftItem>> add)
    {
        var panel = new StackPanel { Spacing = WorkspaceSpacing.Related };
        var fields = FormFields(panel);
        var names = WorkBreakdown.Trades.Select(trade => trade.Name).ToArray();
        // An estimate made for one kind of work opens on it.
        var own = names.FirstOrDefault(name => estimate.Details.Name.EndsWith(name, StringComparison.OrdinalIgnoreCase)) ?? names[0];
        var trade = AddChoice(fields, "Kind of work", own, names);
        var main = AddChoice(fields, "Main item", WorkBreakdown.Find(own).MainItems[0].Name, WorkBreakdown.Find(own).MainItems.Select(item => item.Name));
        var rate = AddChoice(fields, "Rate type", RateType.Complete.Label(), RateTypes.All.Select(value => value.Label()));
        var list = new StackPanel();
        panel.Children.Add(list);
        var boxes = new List<(CheckBox Box, SubItem Item)>();
        void ListSubItems()
        {
            list.Children.Clear();
            boxes.Clear();
            if (main.SelectedItem is not string chosen) return;
            foreach (var sub in WorkBreakdown.Find((string)trade.SelectedItem).MainItems.First(item => item.Name == chosen).SubItems)
            {
                var box = new CheckBox { Content = sub.Name };
                boxes.Add((box, sub));
                list.Children.Add(box);
            }
        }
        trade.SelectionChanged += (_, _) =>
        {
            var items = WorkBreakdown.Find((string)trade.SelectedItem).MainItems.Select(item => item.Name).ToArray();
            main.ItemsSource = items;
            main.SelectedItem = items[0];
        };
        main.SelectionChanged += (_, _) => ListSubItems();
        ListSubItems();
        panel.Children.Add(Action("Add ticked sub items", () =>
        {
            var market = MarketRates.Items().ToDictionary(item => item.Code, StringComparer.OrdinalIgnoreCase);
            var type = RateTypes.Parse((string)rate.SelectedItem);
            var items = boxes.Where(entry => entry.Box.IsChecked == true).Select(entry =>
            {
                var found = entry.Item.Market is { } code ? market.GetValueOrDefault(code) : null;
                var price = found?.BillingRate(type);
                return new DraftItem(Guid.NewGuid().ToString("N"), (string)trade.SelectedItem, (string)main.SelectedItem,
                    RateTypes.Describe(found is null ? $"{entry.Item.Name}." : $"{entry.Item.Name}. {found.Specification}", type),
                    entry.Item.Template, null, null, [])
                {
                    RateType = type,
                    Pricing = price is null ? null : new ItemPricing(price, MarketSource(type), 1, [], []) { ManualUnit = found!.Unit }
                };
            }).ToArray();
            if (items.Length == 0) throw new ArgumentException("Tick at least one sub item.");
            add(items);
            return Task.CompletedTask;
        }));
        return new Expander { Header = "Add main and sub items", Content = panel, HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch };
    }
}
