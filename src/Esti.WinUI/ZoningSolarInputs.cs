using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static Esti.WinUI.RegionalZoningWindow;

namespace Esti.WinUI;

internal sealed class ZoningSolarInputs
{
    private static readonly (string Use, string Basis, decimal Divisor)[] Rates =
    [
        ("Restaurant", "Seating or serving area (m²)", 40), ("Lodging", "Guest rooms", 3),
        ("Hostel or guest house", "Beds or design occupants", 6), ("Industrial canteen", "Workers", 50),
        ("Hospital or nursing home", "Beds", 4), ("Community, marriage or convention hall", "Floor area (m²)", 30),
        ("Recreational club", "Floor area (m²)", 100), ("Single dwelling", "Dwelling floor area (m²)", 0),
        ("Multifamily dwelling", "Dwelling units", 5)
    ];

    private readonly ComboBox use = Choice("Solar occupancy", Rates.Select(row => row.Use).ToArray());
    private readonly TextBox quantity = Field("Solar assessment quantity");

    internal ZoningSolarInputs(Action invalidate)
    {
        Panel = new Expander
        {
            Header = "Solar water heating and lighting",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Content = Pair(use, quantity)
        };
        quantity.Visibility = Visibility.Collapsed;
        use.SelectionChanged += (_, _) =>
        {
            quantity.Visibility = use.SelectedIndex < 0 ? Visibility.Collapsed : Visibility.Visible;
            if (use.SelectedIndex >= 0)
            {
                quantity.Header = Rates[use.SelectedIndex].Basis;
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(quantity, (string)quantity.Header);
            }
            quantity.Text = "";
            invalidate();
        };
        quantity.TextChanged += (_, _) => invalidate();
    }

    internal Expander Panel { get; }
    internal (string Key, Control Field, bool Numeric)[] Fields =>
        [("solarUse", use, false), ("solarQuantity", quantity, true)];

    internal (string Label, string Value)[] Evaluate(decimal plotArea, string table)
    {
        if (use.SelectedIndex < 0) return [("Solar water heating", $"Select the solar occupancy to check {table}.")];
        if (!decimal.TryParse(quantity.Text, System.Globalization.NumberStyles.Number & ~System.Globalization.NumberStyles.AllowThousands,
            System.Globalization.CultureInfo.CurrentCulture, out var amount) || amount <= 0)
            throw new ArgumentException($"Enter a positive value for {quantity.Header}.");
        var rate = Rates[use.SelectedIndex];
        if ((use.SelectedIndex is 1 or 2 or 3 or 4 or 8) && amount != decimal.Truncate(amount))
            throw new ArgumentException($"Enter a whole number for {quantity.Header}.");
        var capacity = use.SelectedIndex switch
        {
            0 when amount < 100 => 0,
            7 => amount >= 200 || plotArea > 400 ? 100m : 0m,
            8 => decimal.Ceiling(amount / rate.Divisor) * 500,
            _ => decimal.Ceiling(amount / rate.Divisor) * 100
        };
        var rows = new List<(string Label, string Value)>
        {
            ("Solar assessment basis", $"{rate.Use} · {amount:0.##} {rate.Basis}"),
            ("Solar hot water", capacity > 0 ? $"{capacity:N0} litres/day · {table}" : $"Threshold not reached · {table}")
        };
        if (use.SelectedIndex == 8)
        {
            if (amount % 5 != 0) rows.Add(("Solar capacity basis", "Rounded to the next five-unit block for screening. Confirm partial blocks with the authority."));
            rows.Add(("Solar photovoltaic lighting", amount > 5 ? "Required for setbacks, driveways and internal corridors." : "Multifamily threshold not reached."));
        }
        return rows.ToArray();
    }
}
