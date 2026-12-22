using System.Globalization;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

/// <summary>Rates taken from the market, kept apart from the PWD rate card.</summary>
public sealed partial class ProjectWindow
{
    private MarketRateStore MarketRates => new(Path.Combine(company.Folder, "market-rates.json"));

    private sealed record MarketChoice(MarketItem Item)
    {
        public required RateType Type { get; init; }
        public string Label => $"{Item.Code} · {Item.Name} · ₹{MeasurementBook.Money(Item.BillingRate(Type))} per {Item.Unit}";
    }

    private void ShowMarketRates(string trade = "All trades", string? selected = null)
    {
        var all = MarketRates.Items();
        var page = Show("market-rates", "Market rates");
        page.Children.Add(Label("Rates from the market, not the PWD schedule. The starting figures are web price guides read in December 2026: confirm them with local quotes, then save your own."));
        var trades = all.Select(item => item.Trade).Distinct().Prepend("All trades").ToArray();
        var filter = new ComboBox { Header = "Trade", ItemsSource = trades, SelectedItem = trades.Contains(trade) ? trade : trades[0], MinWidth = 260 };
        page.Children.Add(filter);
        var shown = all.Where(item => trade == "All trades" || item.Trade == trade).ToArray();
        var list = new ListView { ItemsSource = shown, MaxHeight = 320 };
        AutomationProperties.SetName(list, "Market rates");
        AsTable(list, Column<MarketItem>("Code", 1, item => item.Code), Column<MarketItem>("Item", 3, item => item.Name),
            Column<MarketItem>("Quoted per", 1, item => item.QuotedUnit),
            Column<MarketItem>("Complete (₹)", 1, item => Shown(item.CompleteRate), true),
            Column<MarketItem>("With material (₹)", 1.2, item => Shown(item.MaterialRate), true),
            Column<MarketItem>("Labour only (₹)", 1.2, item => Shown(item.Rate), true));
        static string Shown(decimal? rate) => rate is null ? "Quote" : MeasurementBook.Money(rate);
        page.Children.Add(list);
        var detail = new StackPanel { Spacing = WorkspaceSpacing.Related };
        page.Children.Add(detail);
        filter.SelectionChanged += async (_, _) => await Run(async () =>
        {
            if (filter.SelectedItem is string choice && choice != trade && await CanLeave()) ShowMarketRates(choice);
        });
        list.SelectionChanged += (_, _) =>
        {
            if (list.SelectedItem is MarketItem item) Detail(item);
        };
        list.SelectedItem = shown.FirstOrDefault(item => item.Code == selected) ?? shown.FirstOrDefault();

        if (!readOnly)
        {
            var add = new Expander { Header = "Add your own market item", HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch };
            var panel = new StackPanel { Spacing = WorkspaceSpacing.Related };
            add.Content = panel;
            var fields = FormFields(panel);
            var code = AddText(fields, "Code", "");
            var group = AddText(fields, "Trade", trade == "All trades" ? "" : trade);
            var name = AddText(fields, "Item", "");
            var unit = AddChoice(fields, "Quoted per", MarketItem.SquareFoot, [MarketItem.SquareFoot, MarketItem.RunningFoot, MarketItem.Each, MarketItem.Point]);
            var complete = AddText(fields, "Complete rate (₹)", "");
            var material = AddText(fields, "With material rate (₹)", "");
            var rate = AddText(fields, "Labour only rate (₹)", "");
            var specification = AddText(panel, "Specification", "");
            var scope = AddText(panel, "Scope of work", "");
            var excluded = AddText(panel, "Excluded", "");
            panel.Children.Add(Action("Add item", () =>
            {
                if (all.Any(item => item.Code.Equals(code.Text.Trim(), StringComparison.OrdinalIgnoreCase)))
                    throw new ArgumentException("That code is already used.");
                var quoted = (string)unit.SelectedItem;
                MarketRates.Save(new(code.Text.Trim(), group.Text.Trim(), name.Text.Trim(), quoted, ParseOverride(rate.Text, code.Text.Trim()), "",
                    quoted == MarketItem.SquareFoot ? "area" : quoted == MarketItem.RunningFoot ? "length" : "count",
                    specification.Text.Trim(), scope.Text.Trim(), excluded.Text.Trim(), "Own entry")
                    { CompleteRate = ParseOverride(complete.Text, code.Text.Trim()), MaterialRate = ParseOverride(material.Text, code.Text.Trim()) });
                ShowMarketRates(group.Text.Trim(), code.Text.Trim());
                ReportStatus("Market item added.");
                return Task.CompletedTask;
            }));
            page.Children.Add(add);
        }

        void Detail(MarketItem item)
        {
            detail.Children.Clear();
            var card = WorkspaceSection($"{item.Code} · {item.Name}");
            foreach (var type in RateTypes.All)
                card.Children.Add(SummaryRow($"{type.Label()} in estimates (₹)", item.BillingRate(type) is { } billing
                    ? $"{MeasurementBook.Money(billing)} per {item.Unit}" : "Quote"));
            card.Children.Add(SummaryRow("Published range", item.Range));
            card.Children.Add(SummaryRow("Specification", item.Specification));
            card.Children.Add(SummaryRow("Scope of work", item.Scope));
            card.Children.Add(SummaryRow("Excluded", item.Excluded));
            card.Children.Add(SummaryRow("Source", item.Source));
            if (!readOnly)
            {
                card.Children.Add(SectionHeading($"Your rates per {item.QuotedUnit}"));
                var own = FormFields(card);
                var complete = AddText(own, "Complete (₹)", FormatRate(item.CompleteRate));
                var material = AddText(own, "With material (₹)", FormatRate(item.MaterialRate));
                var rate = AddText(own, "Labour only (₹)", FormatRate(item.Rate));
                card.Children.Add(Actions(Action("Save rates", () =>
                {
                    MarketRates.Save(item with { CompleteRate = ParseOverride(complete.Text, item.Code),
                        MaterialRate = ParseOverride(material.Text, item.Code), Rate = ParseOverride(rate.Text, item.Code), Source = "Own rate" });
                    ShowMarketRates(trade, item.Code);
                    ReportStatus($"Rate saved for {item.Name}.");
                    return Task.CompletedTask;
                }, true)));
            }
            detail.Children.Add(card);
        }
    }

    /// <summary>A picker of the market items that have a rate, with the button that takes the chosen one.</summary>
    private Expander MarketPicker(string button, Action<MarketItem, RateType> take)
    {
        var panel = new StackPanel { Spacing = WorkspaceSpacing.Related };
        var items = MarketRates.Items();
        var fields = FormFields(panel);
        // Open on labour only, the rate most market items are quoted at.
        var type = AddChoice(fields, "Rate type", RateType.LabourOnly.Label(), RateTypes.All.Select(value => value.Label()));
        var picker = new ComboBox { Header = "Market item", DisplayMemberPath = nameof(MarketChoice.Label),
            HorizontalAlignment = HorizontalAlignment.Stretch };
        panel.Children.Add(picker);
        void ListItems()
        {
            var chosen = RateTypes.Parse((string)type.SelectedItem);
            picker.ItemsSource = items.Where(item => item.Quoted(chosen) is not null).Select(item => new MarketChoice(item) { Type = chosen }).ToArray();
        }
        type.SelectionChanged += (_, _) => ListItems();
        ListItems();
        panel.Children.Add(Action(button, () =>
        {
            if (picker.SelectedItem is not MarketChoice choice) throw new ArgumentException("Choose a market item.");
            take(choice.Item, choice.Type);
            return Task.CompletedTask;
        }));
        return new Expander { Header = "Add from market rates", Content = panel, HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch };
    }

    private static string MarketSource(RateType type) =>
        $"Market rate, {type.Label().ToLowerInvariant()}, taken {DateTime.Today.ToString("d MMM yyyy", CultureInfo.InvariantCulture)}";
}
