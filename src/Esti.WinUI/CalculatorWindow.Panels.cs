using System.Collections.ObjectModel;
using System.Globalization;
using Esti.Domain;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Windows.Graphics;

namespace Esti.WinUI;

internal sealed partial class CalculatorWindow
{
    private const int CalculatorWidth = 260;
    private const int CalculatorHeight = 260;
    private const int PanelHeight = 260;
    private const int HistoryLimit = 50;
    private readonly ObservableCollection<CalculatorHistoryEntry> history = [];
    private readonly List<(TextBox Number, TextBlock Unit)> savedCells = [];
    private sealed record CalculatorHistoryEntry(string Input, string Expression, string Result);

    private void AddHistory(string expression, ArchitectMeasure measure)
    {
        history.Insert(0, new CalculatorHistoryEntry(expression,
            ArchitectCalculator.FormatExpression(expression, measure.Imperial),
            $"{ArchitectCalculator.Number(measure.Value())} {measure.Unit()}"));
        if (history.Count > HistoryLimit)
            history.RemoveAt(HistoryLimit);
    }

    private void SaveResult(string number, string unit)
    {
        // The table adds a blank row whenever its last row receives a value.
        var cell = savedCells.First(cell => string.IsNullOrWhiteSpace(cell.Number.Text));
        cell.Number.Text = number.Replace(",", "");
        cell.Unit.Text = unit;
        ShowNote($"Saved {number}.");
    }

    private Grid WithBottomPane(Grid calculator)
    {
        var historyContent = HistoryPane();
        var savedContent = SavedNumbersPane();
        var infoContent = InfoPane();
        var pane = ToolWindows.Layer(historyContent);
        pane.Height = PanelHeight;
        pane.Visibility = Visibility.Collapsed;

        var workspace = new Grid();
        workspace.RowDefinitions.Add(new());
        workspace.RowDefinitions.Add(new() { Height = GridLength.Auto });
        workspace.RowDefinitions.Add(new() { Height = GridLength.Auto });
        workspace.Children.Add(calculator);
        Grid.SetRow(pane, 2);
        workspace.Children.Add(pane);

        var historyToggle = new ToggleButton();
        var savedToggle = new ToggleButton();
        var infoToggle = new ToggleButton();
        IconCommand(historyToggle, Symbol.Clock, "History panel");
        IconCommand(savedToggle, Symbol.Favorite, "Saved numbers panel");
        ToolWindows.StyleIconCommand(infoToggle, "\uE946", "Info panel");
        var paneCommands = new StackPanel { Orientation = Orientation.Horizontal, Spacing = WorkspaceSpacing.Micro,
            HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, WorkspaceSpacing.Micro),
            Children = { historyToggle, savedToggle, infoToggle } };
        Grid.SetRow(paneCommands, 1);
        workspace.Children.Add(paneCommands);

        historyToggle.Click += (_, _) => SelectPane(historyContent);
        savedToggle.Click += (_, _) => SelectPane(savedContent);
        infoToggle.Click += (_, _) => SelectPane(infoContent);
        workspace.Loaded += (_, _) => ResizeForPane(show: false);
        return workspace;

        void SelectPane(FrameworkElement content)
        {
            var wasVisible = pane.Visibility == Visibility.Visible;
            var show = !wasVisible || pane.Child != content;
            pane.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (show)
                pane.Child = content;
            historyToggle.IsChecked = show && content == historyContent;
            savedToggle.IsChecked = show && content == savedContent;
            infoToggle.IsChecked = show && content == infoContent;
            if (wasVisible == show) return;
            ResizeForPane(show);
        }

        void ResizeForPane(bool show)
        {
            var scale = workspace.XamlRoot.RasterizationScale;
            var workArea = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
            pane.Height = Math.Clamp(workArea.Height / scale - CalculatorHeight, 0, PanelHeight);
            var width = Math.Min(workArea.Width, (int)Math.Round(CalculatorWidth * scale));
            var height = Math.Min(workArea.Height, (int)Math.Round((CalculatorHeight + (show ? pane.Height : 0)) * scale));
            var x = Math.Clamp(AppWindow.Position.X, workArea.X, workArea.X + workArea.Width - width);
            var y = Math.Clamp(AppWindow.Position.Y, workArea.Y, workArea.Y + workArea.Height - height);
            AppWindow.MoveAndResize(new RectInt32(x, y, width, height));
        }
    }

    private static ScrollViewer InfoPane()
    {
        var content = new StackPanel
        {
            Spacing = WorkspaceSpacing.Related,
            Children =
            {
                ToolWindows.Heading("How to use Archi Calc"),
                Instruction("Enter one dimension for length, two for area, or three for volume. Separate them with × or x."),
                Instruction("Use ' for feet and \" for inches. For example, 10'6\" × 20'."),
                Instruction("Press Enter to calculate or Esc to clear. Click a result to copy it, or double-click to save it."),
                Instruction("Select a history entry to reuse it. In Saved numbers, Enter moves to the next row and Ctrl+Enter loads the number."),
                ToolWindows.Divider(),
                ToolWindows.Heading("Developer"),
                ToolWindows.DeveloperCredit()
            }
        };
        return new ScrollViewer { Content = content };

        static TextBlock Instruction(string text)
        {
            var instruction = ToolWindows.Caption(text);
            instruction.TextWrapping = TextWrapping.Wrap;
            return instruction;
        }
    }

    private Grid HistoryPane()
    {
        var clear = new Button();
        IconCommand(clear, Symbol.Delete, "Clear history");
        clear.IsEnabled = false;
        clear.Click += (_, _) => history.Clear();

        var empty = ToolWindows.Caption("No entries yet.");
        var list = new ListView
        {
            ItemsSource = history,
            ItemTemplate = (DataTemplate)CarbonDesktop.Resources["CalculatorListEntry"],
            ItemContainerStyle = (Style)CarbonDesktop.Resources["CalculatorListItem"],
            SelectionMode = ListViewSelectionMode.None,
            IsItemClickEnabled = true,
            Visibility = Visibility.Collapsed
        };
        AutomationProperties.SetName(list, "History");
        list.ContainerContentChanging += (_, args) =>
        {
            if (args.InRecycleQueue || args.Item is not CalculatorHistoryEntry entry ||
                args.ItemContainer.ContentTemplateRoot is not FrameworkElement row) return;
            ((TextBlock)row.FindName("HistoryExpression")).Text = entry.Expression;
            ((TextBlock)row.FindName("HistoryResult")).Text = entry.Result;
        };
        list.ItemClick += (_, args) =>
        {
            if (args.ClickedItem is not CalculatorHistoryEntry entry) return;
            LoadEntry(entry.Input);
        };
        history.CollectionChanged += (_, _) =>
        {
            var hasEntries = history.Count > 0;
            clear.IsEnabled = hasEntries;
            empty.Visibility = hasEntries ? Visibility.Collapsed : Visibility.Visible;
            list.Visibility = hasEntries ? Visibility.Visible : Visibility.Collapsed;
        };

        return PaneLayout(clear, new Grid { Children = { empty, list } });
    }

    private Grid SavedNumbersPane()
    {
        const int initialRows = 8;
        var rows = new StackPanel();
        var scroll = new ScrollViewer { Content = rows };
        var headings = TableRow(ToolWindows.Caption("#"), ToolWindows.Caption("Number"), ToolWindows.Caption("Unit"));
        var table = new Grid();
        table.RowDefinitions.Add(new() { Height = GridLength.Auto });
        table.RowDefinitions.Add(new());
        table.Children.Add(headings);
        Grid.SetRow(scroll, 1);
        table.Children.Add(scroll);

        var clear = new Button { IsEnabled = false };
        IconCommand(clear, Symbol.Delete, "Clear saved numbers");
        clear.Click += (_, _) =>
        {
            rows.Children.Clear();
            savedCells.Clear();
            for (var row = 0; row < initialRows; row++)
                AddCell();
            clear.IsEnabled = false;
            savedCells[0].Number.Focus(FocusState.Programmatic);
        };
        for (var row = 0; row < initialRows; row++)
            AddCell();
        return PaneLayout(clear, table);

        void AddCell()
        {
            var row = savedCells.Count;
            var cell = new TextBox
            {
                FontFamily = ToolWindows.Font,
                FontSize = (double)CarbonDesktop.Resources["EstiLabelSize"],
                HorizontalAlignment = HorizontalAlignment.Stretch,
                MinHeight = WorkspaceSpacing.Section,
                Padding = CarbonDesktop.ControlPadding,
                TextAlignment = TextAlignment.Right,
                InputScope = new Microsoft.UI.Xaml.Input.InputScope
                {
                    Names = { new Microsoft.UI.Xaml.Input.InputScopeName(Microsoft.UI.Xaml.Input.InputScopeNameValue.Number) }
                }
            };
            AutomationProperties.SetName(cell, $"Saved number, row {row + 1}");
            AutomationProperties.SetHelpText(cell, "Enter moves to the next row. Ctrl+Enter loads the number into the calculator.");
            var unit = ToolWindows.Caption("");
            unit.VerticalAlignment = VerticalAlignment.Center;
            cell.TextChanged += (_, _) =>
            {
                var hasValue = !string.IsNullOrWhiteSpace(cell.Text);
                if (!hasValue) unit.Text = "";
                if (row == savedCells.Count - 1 && hasValue)
                    AddCell();
                clear.IsEnabled = hasValue || savedCells.Any(item => !string.IsNullOrWhiteSpace(item.Number.Text));
            };
            cell.KeyDown += (_, args) =>
            {
                if (args.Key != Windows.System.VirtualKey.Enter) return;
                args.Handled = true;
                var control = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(Windows.System.VirtualKey.Control);
                if ((control & Windows.UI.Core.CoreVirtualKeyStates.Down) != 0)
                {
                    if (decimal.TryParse(cell.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
                        LoadEntry(number.ToString("G29", CultureInfo.InvariantCulture));
                    return;
                }
                if (row + 1 < savedCells.Count)
                    savedCells[row + 1].Number.Focus(FocusState.Keyboard);
            };
            savedCells.Add((cell, unit));
            var index = ToolWindows.Caption((row + 1).ToString(CultureInfo.InvariantCulture));
            index.VerticalAlignment = VerticalAlignment.Center;
            rows.Children.Add(TableRow(index, cell, unit));
        }

        static Border TableRow(FrameworkElement index, FrameworkElement value, FrameworkElement unit)
        {
            var row = new Grid { ColumnSpacing = WorkspaceSpacing.Micro };
            row.ColumnDefinitions.Add(new() { Width = new GridLength(WorkspaceSpacing.Major) });
            row.ColumnDefinitions.Add(new());
            row.ColumnDefinitions.Add(new() { Width = new GridLength(WorkspaceSpacing.Major) });
            row.Children.Add(index);
            Grid.SetColumn(value, 1);
            row.Children.Add(value);
            Grid.SetColumn(unit, 2);
            row.Children.Add(unit);
            var divider = ToolWindows.Divider();
            divider.Child = row;
            return divider;
        }
    }

    private void LoadEntry(string value)
    {
        evaluated = false;
        input.Text = value;
        input.SelectionStart = input.Text.Length;
        input.Focus(FocusState.Programmatic);
    }

    private static Grid PaneLayout(Button clear, FrameworkElement body)
    {
        var content = new Grid { RowSpacing = WorkspaceSpacing.Related };
        content.RowDefinitions.Add(new() { Height = GridLength.Auto });
        content.RowDefinitions.Add(new());
        clear.HorizontalAlignment = HorizontalAlignment.Right;
        content.Children.Add(clear);
        Grid.SetRow(body, 1);
        content.Children.Add(body);
        return content;
    }

    private static void IconCommand(ButtonBase button, Symbol symbol, string name)
    {
        ToolWindows.StyleIconCommand(button, char.ConvertFromUtf32((int)symbol), name);
    }
}
