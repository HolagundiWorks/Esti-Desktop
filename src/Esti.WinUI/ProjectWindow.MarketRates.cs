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
        public string Label => $"{Item.Code} · {Item.Name} · {Item.RateType} · ₹{MeasurementBook.Money(Item.BillingRate)} per {Item.Unit}";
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
            Column<MarketItem>("Rate type", 1.2, item => item.RateType), Column<MarketItem>("Quoted per", 1, item => item.QuotedUnit),
            Column<MarketItem>("Rate (₹)", 1, item => item.Rate is null ? "Quote" : MeasurementBook.Money(item.Rate), true),
            Column<MarketItem>("Published range", 1.2, item => item.Range));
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
            var type = AddChoice(fields, "Rate type", "Labour only", ["Labour only", "With material"]);
            var rate = AddText(fields, "Rate (₹)", "");
            var specification = AddText(panel, "Specification", "");
            var scope = AddText(panel, "Scope of work", "");
            var excluded = AddText(panel, "Excluded", "");
            panel.Children.Add(Action("Add item", () =>
            {
                if (all.Any(item => item.Code.Equals(code.Text.Trim(), StringComparison.OrdinalIgnoreCase)))
                    throw new ArgumentException("That code is already used.");
                var quoted = (string)unit.SelectedItem;
                MarketRates.Save(new(code.Text.Trim(), group.Text.Trim(), name.Text.Trim(), quoted, ParseOverride(rate.Text, code.Text.Trim()), "",
                    (string)type.SelectedItem == "With material",
                    quoted == MarketItem.SquareFoot ? "area" : quoted == MarketItem.RunningFoot ? "length" : "count",
                    specification.Text.Trim(), scope.Text.Trim(), excluded.Text.Trim(), "Own entry"));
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
            card.Children.Add(SummaryRow("Rate type", item.RateType));
            card.Children.Add(SummaryRow("Rate in estimates (₹)", item.BillingRate is { } billing
                ? $"{MeasurementBook.Money(billing)} per {item.Unit}" : "Enter a quoted rate to use this item"));
            card.Children.Add(SummaryRow("Specification", item.Specification));
            card.Children.Add(SummaryRow("Scope of work", item.Scope));
            card.Children.Add(SummaryRow("Excluded", item.Excluded));
            card.Children.Add(SummaryRow("Source", item.Source));
            if (!readOnly)
            {
                var rate = AddText(card, $"Your rate per {item.QuotedUnit} (₹)", FormatRate(item.Rate));
                card.Children.Add(Actions(Action("Save rate", () =>
                {
                    MarketRates.Save(item with { Rate = ParseOverride(rate.Text, item.Code), Source = "Own rate" });
                    ShowMarketRates(trade, item.Code);
                    ReportStatus($"Rate saved for {item.Name}.");
                    return Task.CompletedTask;
                }, true)));
            }
            detail.Children.Add(card);
        }
    }

    /// <summary>A picker of the market items that have a rate, with the button that takes the chosen one.</summary>
    private Expander MarketPicker(string button, Action<MarketItem> take)
    {
        var panel = new StackPanel { Spacing = WorkspaceSpacing.Related };
        var choices = MarketRates.Items().Where(item => item.Rate is not null).Select(item => new MarketChoice(item)).ToArray();
        var picker = new ComboBox { Header = "Market item", ItemsSource = choices, DisplayMemberPath = nameof(MarketChoice.Label),
            HorizontalAlignment = HorizontalAlignment.Stretch };
        panel.Children.Add(picker);
        panel.Children.Add(Action(button, () =>
        {
            if (picker.SelectedItem is not MarketChoice choice) throw new ArgumentException("Choose a market item.");
            take(choice.Item);
            return Task.CompletedTask;
        }));
        return new Expander { Header = "Add from market rates", Content = panel, HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch };
    }

    private static string MarketSource(MarketItem item) =>
        $"Market rate, {item.RateType.ToLowerInvariant()}, taken {DateTime.Today.ToString("d MMM yyyy", CultureInfo.InvariantCulture)}";
}
