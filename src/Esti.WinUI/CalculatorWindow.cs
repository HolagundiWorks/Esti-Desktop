using Esti.Domain;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;
using Windows.UI;

namespace Esti.WinUI;

/// <summary>
/// The ARCHICAL architect calculator for the keyboard: type dimensions separated by x or ×, using ' for feet
/// and " for inches. One factor is a running length, two an area, three or more a volume, and every result
/// shows in metres and feet. Enter calculates, Esc clears, and clicking a result copies it.
/// </summary>
internal sealed class CalculatorWindow : Window
{
    // ARCHICAL Carbon palette with the HC Works orange accent.
    private static readonly Color Carbon100 = ColorHelper.FromArgb(255, 0x16, 0x16, 0x16);
    private static readonly Color Carbon90 = ColorHelper.FromArgb(255, 0x26, 0x26, 0x26);
    private static readonly Color Carbon80 = ColorHelper.FromArgb(255, 0x39, 0x39, 0x39);
    private static readonly Color Carbon30 = ColorHelper.FromArgb(255, 0xC6, 0xC6, 0xC6);
    private static readonly Color Carbon10 = ColorHelper.FromArgb(255, 0xF4, 0xF4, 0xF4);
    private static readonly Color Accent = ColorHelper.FromArgb(255, 0xC9, 0x6F, 0x45);

    private readonly TextBox input = new()
    {
        PlaceholderText = "Type dimensions, e.g. 10'6\" x 20'", MinHeight = 32, TextAlignment = TextAlignment.Right,
        Foreground = new SolidColorBrush(Carbon10), Background = new SolidColorBrush(Carbon90),
        BorderBrush = new SolidColorBrush(Accent), BorderThickness = new Thickness(0, 0, 0, 2)
    };
    private readonly TextBlock kind = Text(ToolWindows.Caption("RUNNING LENGTH"), Carbon100, semibold: true);
    private readonly TextBlock summary = Text(ToolWindows.Body(""), Carbon30);
    private readonly TextBlock display = Text(ToolWindows.Title("0"), Carbon10);
    private readonly TextBlock note = Text(ToolWindows.Caption(""), Carbon30);
    private readonly Dictionary<string, TextBlock> cells = [];
    private ArchitectMeasure current = new(0, 0, 0, MeasureKind.Length, false);
    private string lastExpression = "";
    private bool evaluated;
    private string filled = "";

    public CalculatorWindow(ElementTheme theme)
    {
        _ = theme; // The calculator keeps the ARCHICAL dark design in either app theme.
        summary.HorizontalAlignment = display.HorizontalAlignment = HorizontalAlignment.Right;
        summary.TextAlignment = TextAlignment.Right;
        display.TextWrapping = TextWrapping.NoWrap;
        display.TextTrimming = TextTrimming.CharacterEllipsis;
        AutomationProperties.SetName(input, "Dimensions");
        AutomationProperties.SetHelpText(input, "Type dimensions separated by x. Use ' for feet and \" for inches. Enter calculates, Escape clears.");
        AutomationProperties.SetName(display, "Result");
        AutomationProperties.SetLiveSetting(display, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);

        // Header: accent bar, brand, and the kind badge.
        var badge = new Border { Background = new SolidColorBrush(Accent), Padding = new Thickness(12, 0, 12, 0),
            MinWidth = 112, Height = 32, VerticalAlignment = VerticalAlignment.Center, Child = kind };
        kind.HorizontalAlignment = HorizontalAlignment.Center;
        kind.VerticalAlignment = VerticalAlignment.Center;
        var header = new Grid { ColumnSpacing = 12 };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.Children.Add(new Border { Width = 4, Height = 40, Background = new SolidColorBrush(Accent) });
        var brand = new StackPanel { VerticalAlignment = VerticalAlignment.Center,
            Children = { Text(ToolWindows.Heading("Architect Calculator"), Carbon10), Text(ToolWindows.Caption("Length · area · volume"), Carbon30) } };
        Grid.SetColumn(brand, 1);
        header.Children.Add(brand);
        Grid.SetColumn(badge, 2);
        header.Children.Add(badge);

        // Results: metres and feet for length, area and volume.
        var grid = new Grid { RowSpacing = 8, ColumnSpacing = 8 };
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        for (var row = 0; row < 3; row++) grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        (string Key, string Label, int Row, int Column)[] layout =
        [
            ("m", "METRES", 0, 0), ("ft", "FEET", 0, 1), ("m2", "SQUARE METRES", 1, 0),
            ("ft2", "SQUARE FEET", 1, 1), ("m3", "CUBIC METRES", 2, 0), ("ft3", "CUBIC FEET", 2, 1)
        ];
        foreach (var (key, label, row, column) in layout)
        {
            var value = Text(ToolWindows.Heading("0.00"), Carbon10);
            cells[key] = value;
            var cell = new Button
            {
                Background = new SolidColorBrush(Carbon90), BorderBrush = new SolidColorBrush(Carbon80), BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch, MinHeight = 64,
                Content = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Spacing = 2,
                    Children = { Text(ToolWindows.Caption(label), Carbon30), value } }
            };
            ((StackPanel)cell.Content).Children[1].SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            ((StackPanel)cell.Content).Children[0].SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            AutomationProperties.SetName(cell, $"Copy {label.ToLowerInvariant()}");
            ToolTipService.SetToolTip(cell, "Click to copy");
            cell.Click += (_, _) => Copy(value.Text, label.ToLowerInvariant());
            Grid.SetRow(cell, row);
            Grid.SetColumn(cell, column);
            grid.Children.Add(cell);
        }

        var hint = Text(ToolWindows.Caption("Enter = calculate · Esc = clear · x or * multiplies · ' feet · \" inches · click a result to copy"), Carbon30);
        var layoutRoot = new Grid { Padding = ToolWindows.PagePadding, RowSpacing = ToolWindows.Spacing, Background = new SolidColorBrush(Carbon100) };
        // Header, expression, result, results grid, then the keyboard input at the bottom.
        foreach (var height in new[] { GridLength.Auto, GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto,
                     GridLength.Auto, GridLength.Auto })
            layoutRoot.RowDefinitions.Add(new RowDefinition { Height = height });
        UIElement[] rows = [header, summary, display, grid, note, input, hint];
        for (var index = 0; index < rows.Length; index++)
        {
            Grid.SetRow((FrameworkElement)rows[index], index);
            layoutRoot.Children.Add(rows[index]);
        }
        ToolWindows.Prepare(this, layoutRoot, "ESTI · Architect Calculator", 400, 640, ElementTheme.Dark);
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsAlwaysOnTop = true;
            presenter.IsMaximizable = false;
        }

        input.KeyDown += OnKey;
        input.TextChanged += (_, _) => Preview();
        Activated += (_, _) => input.Focus(FocusState.Programmatic);
        Render();
    }

    /// <summary>Colours a shell-styled text block with the ARCHICAL palette; sizes come from the shell's type ramp.</summary>
    private static TextBlock Text(TextBlock block, Color color, bool semibold = false)
    {
        block.Foreground = new SolidColorBrush(color);
        if (semibold) block.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
        return block;
    }

    private void OnKey(object sender, KeyRoutedEventArgs args)
    {
        switch (args.Key)
        {
            case Windows.System.VirtualKey.Enter:
                args.Handled = true;
                Evaluate();
                return;
            case Windows.System.VirtualKey.Escape:
                args.Handled = true;
                Clear();
                return;
        }
        // After a result, a new number starts a new calculation; an operator continues from the result.
        if (evaluated && IsStartOfNumber(args.Key))
        {
            input.Text = "";
            lastExpression = "";
        }
        evaluated = false;
    }

    private static bool IsStartOfNumber(Windows.System.VirtualKey key) =>
        key is >= Windows.System.VirtualKey.Number0 and <= Windows.System.VirtualKey.Number9
            or >= Windows.System.VirtualKey.NumberPad0 and <= Windows.System.VirtualKey.NumberPad9
            or Windows.System.VirtualKey.Decimal or (Windows.System.VirtualKey)190;

    /// <summary>Live results while typing. Incomplete input keeps the last complete result.</summary>
    private void Preview()
    {
        var text = input.Text.Trim();
        // TextChanged arrives after Evaluate has put the result in the box; keep the evaluated expression's results.
        if (evaluated && text == filled) return;
        if (text.Length == 0)
        {
            current = new(0, 0, 0, MeasureKind.Length, false);
            note.Text = "";
            Render();
            return;
        }
        try
        {
            current = ArchitectCalculator.Measure(text);
            note.Text = "";
            if (!evaluated) lastExpression = "";
            Render(text);
        }
        catch (Exception error) when (error is FormatException or DivideByZeroException or OverflowException) { }
    }

    private void Evaluate()
    {
        var text = input.Text.Trim().TrimEnd('x', 'X', '*', '×', '+', '-', '−', '/', '÷', '^', ' ');
        if (text.Length == 0) return;
        try
        {
            current = ArchitectCalculator.Measure(text);
            lastExpression = text;
            Render(text);
            // Like the Android app, the result becomes the input so the next operator continues from it.
            // The results keep showing the evaluated expression until the input changes again.
            evaluated = true;
            filled = current.Value().ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            input.Text = filled;
            input.SelectionStart = input.Text.Length;
            Render(text);
        }
        catch (Exception error) when (error is FormatException or DivideByZeroException or OverflowException)
        {
            note.Text = error.Message;
        }
    }

    private void Clear()
    {
        input.Text = "";
        lastExpression = "";
        evaluated = false;
        note.Text = "";
        current = new(0, 0, 0, MeasureKind.Length, false);
        Render();
    }

    private void Render(string? expression = null)
    {
        kind.Text = current.Kind switch { MeasureKind.Area => "AREA", MeasureKind.Volume => "VOLUME", _ => "RUNNING LENGTH" };
        var source = lastExpression.Length > 0 ? lastExpression : expression ?? "";
        summary.Text = source.Length > 0 ? ArchitectCalculator.Summary(source, current) : "";
        display.Text = source.Length == 0 ? "0" : $"{ArchitectCalculator.Number(current.Value())} {current.Unit()}";
        cells["m"].Text = ArchitectCalculator.Number(current.Metres);
        cells["ft"].Text = ArchitectCalculator.Number(current.Feet());
        cells["m2"].Text = ArchitectCalculator.Number(current.SquareMetres);
        cells["ft2"].Text = ArchitectCalculator.Number(current.SquareFeet());
        cells["m3"].Text = ArchitectCalculator.Number(current.CubicMetres);
        cells["ft3"].Text = ArchitectCalculator.Number(current.CubicFeet());
    }

    private void Copy(string value, string label)
    {
        var package = new DataPackage();
        package.SetText(value.Replace(",", ""));
        Clipboard.SetContent(package);
        note.Text = $"Copied {value} ({label}).";
        input.Focus(FocusState.Programmatic);
    }
}
