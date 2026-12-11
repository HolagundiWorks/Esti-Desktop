using Esti.Domain;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.ApplicationModel.DataTransfer;

namespace Esti.WinUI;

/// <summary>
/// The ARCHICAL architect calculator for the keyboard: type dimensions separated by x or ×, using ' for feet
/// and " for inches. One factor is a running length, two an area, three or more a volume, and every result
/// shows in metres and feet. Enter calculates, Esc clears, and clicking a result copies it.
/// </summary>
internal sealed class CalculatorWindow : Window
{
    private readonly TextBox input = new()
    {
        Header = "Dimensions",
        PlaceholderText = "e.g. 2 × 3 or 10'6\" × 20'",
        TextAlignment = TextAlignment.Right
    };
    private readonly TextBlock imperial = ToolWindows.Heading("");
    private readonly TextBlock metric = ToolWindows.Heading("");
    private readonly TextBlock note = ToolWindows.Caption("");
    private ArchitectMeasure current = new(0, 0, 0, MeasureKind.Length, false);
    private bool evaluated;
    private string filled = "";

    public CalculatorWindow(ElementTheme theme)
    {
        ToolWindows.StyleControl(input);
        input.FontFamily = ToolWindows.NumericFont;
        AutomationProperties.SetName(input, "Dimensions");
        AutomationProperties.SetHelpText(input, "Type dimensions separated by x. Use ' for feet and \" for inches. Enter calculates, Escape clears.");

        ToolTipService.SetToolTip(input, "Separate dimensions with ×. Press Enter to calculate or Esc to clear.");

        var results = new Grid { RowSpacing = WorkspaceSpacing.Micro, ColumnSpacing = WorkspaceSpacing.Gutter };
        results.ColumnDefinitions.Add(new());
        results.ColumnDefinitions.Add(new());
        results.RowDefinitions.Add(new() { Height = GridLength.Auto });
        results.RowDefinitions.Add(new() { Height = GridLength.Auto });
        AddResult("Imperial", imperial, 0);
        AddResult("Metric", metric, 1);

        void AddResult(string label, TextBlock value, int column)
        {
            var caption = ToolWindows.Caption(label);
            caption.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(caption, column);
            results.Children.Add(caption);

            value.FontFamily = ToolWindows.NumericFont;
            value.TextWrapping = TextWrapping.NoWrap;
            value.TextTrimming = TextTrimming.CharacterEllipsis;
            var button = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Right,
                Padding = CarbonDesktop.ControlPadding,
                Style = (Style)CarbonDesktop.Resources["SubtleButtonStyle"],
                Content = value
            };
            ToolWindows.StyleControl(button);
            AutomationProperties.SetName(button, $"Copy {label} result");
            ToolTipService.SetToolTip(button, $"Copy {label} result");
            button.Click += (_, _) => Copy(value.Text, label);
            Grid.SetRow(button, 1);
            Grid.SetColumn(button, column);
            results.Children.Add(button);
        }

        var layout = new StackPanel { Padding = ToolWindows.PagePadding, Spacing = WorkspaceSpacing.Related,
            Children = { results, input, note } };
        ToolWindows.Prepare(this, new ScrollViewer { Content = layout },
            "ESTI · Architect Calculator", 380, 238, theme);

        ShowNote("");
        input.KeyDown += OnKey;
        input.TextChanged += (_, _) => Preview();
        input.Loaded += (_, _) => input.Focus(FocusState.Programmatic);
        Render();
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
            ShowNote("");
            Render();
            return;
        }
        try
        {
            current = ArchitectCalculator.Measure(text);
            ShowNote("");
            Render();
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
            Render();
            // Like the Android app, the result becomes the input so the next operator continues from it.
            // The results keep showing the evaluated expression until the input changes again.
            evaluated = true;
            filled = current.Value().ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            input.Text = filled;
            input.SelectionStart = input.Text.Length;
        }
        catch (Exception error) when (error is FormatException or DivideByZeroException or OverflowException)
        {
            ShowNote(error.Message);
        }
    }

    private void Clear()
    {
        input.Text = "";
        evaluated = false;
        ShowNote("");
        current = new(0, 0, 0, MeasureKind.Length, false);
        Render();
    }

    private void Render()
    {
        var (imperialValue, imperialUnit, metricValue, metricUnit) = current.Kind switch
        {
            MeasureKind.Area => (current.SquareFeet(), "sq ft", current.SquareMetres, "sqm"),
            MeasureKind.Volume => (current.CubicFeet(), "cu ft", current.CubicMetres, "cum"),
            _ => (current.Feet(), "ft", current.Metres, "m")
        };
        imperial.Text = $"{ArchitectCalculator.Number(imperialValue)} {imperialUnit}";
        metric.Text = $"{ArchitectCalculator.Number(metricValue)} {metricUnit}";
    }

    private void ShowNote(string message)
    {
        note.Text = message;
        note.Visibility = message.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Copy(string value, string label)
    {
        var package = new DataPackage();
        package.SetText(value.Split(' ', 2)[0].Replace(",", ""));
        Clipboard.SetContent(package);
        ShowNote($"Copied {value} ({label}).");
        input.Focus(FocusState.Programmatic);
    }
}
