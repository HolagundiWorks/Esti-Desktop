using Esti.Domain;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;

namespace Esti.WinUI;

/// <summary>
/// The ARCHICAL architect calculator for the keyboard: type dimensions separated by x or ×, using ' for feet
/// and " for inches. One factor is a running length, two an area, three or more a volume, and every result
/// shows in metres and feet. Enter calculates, Esc clears, and clicking a result copies it.
/// </summary>
internal sealed partial class CalculatorWindow : Window
{
    private readonly TextBox input = new()
    {
        Padding = new Thickness(WorkspaceSpacing.Related, WorkspaceSpacing.Gutter,
            WorkspaceSpacing.Related, WorkspaceSpacing.Gutter),
        Height = (double)CarbonDesktop.Resources["EstiCalculatorInputHeight"],
        MinHeight = 0,
        VerticalContentAlignment = VerticalAlignment.Top
    };
    private readonly TextBlock imperial = ToolWindows.Heading("");
    private readonly TextBlock metric = ToolWindows.Heading("");
    private readonly TextBlock imperialUnit = ToolWindows.Heading("");
    private readonly TextBlock metricUnit = ToolWindows.Heading("");
    private readonly TextBlock feet = ToolWindows.Heading("");
    private readonly TextBlock footMark = ToolWindows.Heading("'");
    private readonly StackPanel linearValue = new() { Orientation = Orientation.Horizontal, Spacing = WorkspaceSpacing.Micro };
    private readonly TextBlock wholeInches = ToolWindows.Heading("");
    private readonly TextBlock numerator = ToolWindows.Heading("");
    private readonly TextBlock denominator = ToolWindows.Heading("");
    private readonly TextBlock inchUnit = ToolWindows.Heading("\"");
    private readonly StackPanel fraction = new() { Orientation = Orientation.Horizontal };
    private readonly Button imperialButton;
    private readonly Button metricButton;
    private string imperialResult = "";
    private readonly TextBlock note = ToolWindows.Caption("");
    private readonly DispatcherTimer copyNoteTimer = new() { Interval = TimeSpan.FromSeconds(3) };
    private ArchitectMeasure current = new(0, 0, 0, MeasureKind.Length, false);
    private bool evaluated;
    private string filled = "";

    public CalculatorWindow()
    {
        ToolWindows.StyleControl(input);
        var light = (FontFamily)CarbonDesktop.Resources["EstiLightFont"];
        input.FontFamily = light;
        input.FontWeight = Microsoft.UI.Text.FontWeights.Light;
        input.FontSize = (double)CarbonDesktop.Resources["EstiLabelSize"];
        foreach (var themeKey in new[] { "Light", "Default", "HighContrast" })
        {
            var palette = (ResourceDictionary)CarbonDesktop.ThemeDictionaries[themeKey];
            input.Resources.ThemeDictionaries[themeKey] = new ResourceDictionary
            {
                ["TextControlBorderBrushFocused"] = palette[themeKey == "HighContrast" ? "EstiText" : "EstiBorder"]
            };
        }
        AutomationProperties.SetName(input, "Dimensions");
        const string exampleText = "e.g. 2 × 3 or 10'6\" × 20'";
        AutomationProperties.SetHelpText(input, $"Type dimensions separated by x, {exampleText}. Enter calculates, Escape clears.");

        var example = ToolWindows.Caption(exampleText);
        example.FontFamily = (FontFamily)CarbonDesktop.Resources["EstiExtraLightItalicFont"];
        example.FontWeight = Microsoft.UI.Text.FontWeights.ExtraLight;
        example.FontStyle = Windows.UI.Text.FontStyle.Italic;
        example.FontSize = input.FontSize;
        example.Margin = new Thickness(input.Padding.Left, 0, input.Padding.Right, 0);
        example.VerticalAlignment = VerticalAlignment.Center;
        example.IsHitTestVisible = false;
        AutomationProperties.SetAccessibilityView(example, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);

        ToolTipService.SetToolTip(input, "Separate dimensions with ×. Press Enter to calculate or Esc to clear.");

        var results = new Grid { RowSpacing = WorkspaceSpacing.Related, VerticalAlignment = VerticalAlignment.Center };
        for (var row = 0; row < 3; row++)
            results.RowDefinitions.Add(new() { Height = GridLength.Auto });
        var divider = ToolWindows.Divider();
        Grid.SetRow(divider, 1);
        results.Children.Add(divider);
        var resultSize = (double)CarbonDesktop.Resources["EstiCalculatorResultSize"];
        foreach (var text in new[] { metric, imperial, feet, footMark, wholeInches, metricUnit, imperialUnit, inchUnit, numerator, denominator })
        {
            text.FontFamily = ToolWindows.Font;
            text.FontWeight = Microsoft.UI.Text.FontWeights.Normal;
            text.FontSize = resultSize;
            text.VerticalAlignment = VerticalAlignment.Bottom;
            text.TextWrapping = TextWrapping.NoWrap;
            text.TextTrimming = TextTrimming.CharacterEllipsis;
        }
        footMark.VerticalAlignment = inchUnit.VerticalAlignment = VerticalAlignment.Top;
        numerator.FontSize = denominator.FontSize = input.FontSize;
        numerator.VerticalAlignment = VerticalAlignment.Top;
        denominator.VerticalAlignment = VerticalAlignment.Bottom;
        fraction.Height = WorkspaceSpacing.Section;
        var fractionSlash = ToolWindows.Body("⁄");
        fractionSlash.FontWeight = Microsoft.UI.Text.FontWeights.Normal;
        fractionSlash.FontSize = resultSize;
        fractionSlash.VerticalAlignment = VerticalAlignment.Center;
        fraction.Children.Add(numerator);
        fraction.Children.Add(fractionSlash);
        fraction.Children.Add(denominator);
        fraction.VerticalAlignment = VerticalAlignment.Center;
        linearValue.Children.Add(feet);
        linearValue.Children.Add(footMark);
        linearValue.Children.Add(wholeInches);
        linearValue.Children.Add(fraction);
        linearValue.Children.Add(inchUnit);
        var imperialValue = new Grid { Children = { imperial, linearValue } };
        var imperialDisplay = ResultRow(imperialValue, imperialUnit);
        var metricDisplay = ResultRow(metric, metricUnit);
        metricButton = AddResult("Metric", metricDisplay, 0);
        metricButton.Click += (_, _) => Copy(metric.Text, metricUnit.Text);
        metricButton.AddHandler(UIElement.DoubleTappedEvent, new DoubleTappedEventHandler((_, args) =>
        {
            SaveResult(metric.Text, metricUnit.Text);
            args.Handled = true;
        }), true);
        imperialButton = AddResult("Imperial", imperialDisplay, 2);
        imperialButton.Click += (_, _) => Copy(ImperialNumber(), ImperialUnit());
        imperialButton.AddHandler(UIElement.DoubleTappedEvent, new DoubleTappedEventHandler((_, args) =>
        {
            SaveResult(ImperialNumber(), ImperialUnit());
            args.Handled = true;
        }), true);

        static Grid ResultRow(FrameworkElement value, TextBlock unit)
        {
            var result = new Grid { ColumnSpacing = WorkspaceSpacing.Related };
            result.ColumnDefinitions.Add(new());
            result.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
            result.Children.Add(new Viewbox
            {
                Child = value,
                Stretch = Stretch.Uniform,
                StretchDirection = StretchDirection.DownOnly,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Bottom
            });
            unit.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(unit, 1);
            result.Children.Add(unit);
            return result;
        }

        Button AddResult(string label, UIElement content, int row)
        {
            var button = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Center,
                Padding = CarbonDesktop.ControlPadding,
                Style = (Style)CarbonDesktop.Resources["SubtleButtonStyle"],
                Content = content
            };
            ToolWindows.StyleControl(button);
            AutomationProperties.SetName(button, $"Copy {label} result");
            ToolTipService.SetToolTip(button, $"Copy {label} result");
            Grid.SetRow(button, row);
            results.Children.Add(button);
            return button;
        }

        var inputHost = new Grid { Children = { input, example } };
        var layout = new Grid { Padding = new Thickness(WorkspaceSpacing.Padding, 0,
            WorkspaceSpacing.Padding, WorkspaceSpacing.Padding) };
        layout.RowDefinitions.Add(new());
        layout.RowDefinitions.Add(new() { Height = GridLength.Auto });
        layout.Children.Add(results);
        note.VerticalAlignment = VerticalAlignment.Bottom;
        note.Margin = new Thickness(0, 0, 0, WorkspaceSpacing.Micro);
        note.MaxLines = 1;
        note.TextTrimming = TextTrimming.CharacterEllipsis;
        layout.Children.Add(note);
        Grid.SetRow(inputHost, 1);
        layout.Children.Add(inputHost);
        ToolWindows.Prepare(this, WithBottomPane(layout), "ESTI · Architect Calculator", CalculatorWidth, CalculatorHeight,
            ElementTheme.Default, showPin: true, stripTitle: "Archi Calc");
        if (AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter)
            presenter.IsResizable = false;

        copyNoteTimer.Tick += (_, _) => ShowNote("");
        Closed += (_, _) => copyNoteTimer.Stop();
        ShowNote("");
        input.KeyDown += OnKey;
        input.TextChanged += (_, _) =>
        {
            example.Visibility = input.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            Preview();
        };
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
        if (text.Length == 0 || (evaluated && text == filled)) return;
        try
        {
            current = ArchitectCalculator.Measure(text);
            AddHistory(text, current);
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
        var (imperialValue, imperialSymbol, metricValue, metricSymbol) = current.Kind switch
        {
            MeasureKind.Area => (current.SquareFeet(), "ft²", current.SquareMetres, "m²"),
            MeasureKind.Volume => (current.CubicFeet(), "ft³", current.CubicMetres, "m³"),
            _ => (current.Feet(), "'", current.Metres, "m")
        };
        imperialResult = current.Kind == MeasureKind.Length
            ? ArchitectCalculator.FeetAndInches(imperialValue)
            : $"{ArchitectCalculator.Number(imperialValue)} {imperialSymbol}";
        metric.Text = ArchitectCalculator.Number(metricValue);
        metricUnit.Text = metricSymbol;
        imperialUnit.Text = imperialSymbol;
        AutomationProperties.SetHelpText(metricButton, $"{metric.Text} {metricSymbol}");
        AutomationProperties.SetHelpText(imperialButton, imperialResult);
        var isLength = current.Kind == MeasureKind.Length;
        imperial.Visibility = imperialUnit.Visibility = isLength ? Visibility.Collapsed : Visibility.Visible;
        linearValue.Visibility = isLength ? Visibility.Visible : Visibility.Collapsed;
        inchUnit.Visibility = isLength ? Visibility.Visible : Visibility.Collapsed;
        fraction.Visibility = wholeInches.Visibility = Visibility.Collapsed;
        if (!isLength)
        {
            imperial.Text = ArchitectCalculator.Number(imperialValue);
            return;
        }

        var feetEnd = imperialResult.IndexOf('\'');
        feet.Text = imperialResult[..feetEnd];
        var inches = imperialResult[(feetEnd + 2)..^1];
        var slash = inches.IndexOf('/');
        if (slash < 0)
        {
            wholeInches.Text = inches;
            wholeInches.Visibility = Visibility.Visible;
            return;
        }

        var separator = inches.LastIndexOf(' ', slash);
        if (separator >= 0)
        {
            wholeInches.Text = inches[..separator];
            wholeInches.Visibility = Visibility.Visible;
        }
        numerator.Text = inches[(separator + 1)..slash];
        denominator.Text = inches[(slash + 1)..];
        fraction.Visibility = Visibility.Visible;
    }

    private void ShowNote(string message)
    {
        copyNoteTimer.Stop();
        note.Text = message;
        note.Visibility = message.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private string ImperialNumber() => current.Kind == MeasureKind.Length
        ? current.Feet().ToString("0.############", System.Globalization.CultureInfo.InvariantCulture)
        : imperial.Text;

    private string ImperialUnit() => current.Kind == MeasureKind.Length ? "ft" : imperialUnit.Text;

    private void Copy(string number, string unit)
    {
        var package = new DataPackage();
        var copied = number.Replace(",", "");
        package.SetText(copied);
        Clipboard.SetContent(package);
        ShowNote($"Copied {copied} {unit}.");
        copyNoteTimer.Start();
        input.Focus(FocusState.Programmatic);
    }
}
