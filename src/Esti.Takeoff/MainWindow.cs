using System.Globalization;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Storage.Pickers;
using Windows.System;

namespace Esti.Takeoff;

/// <summary>
/// The CAD-style shell: menu bar, tool bar, layers, model view, tool properties, takeoff schedule, command line and
/// status bar.
/// </summary>
internal sealed class MainWindow : Window
{
    private const long MaxDxfBytes = 64 * 1024 * 1024;

    private readonly Grid shell = new();
    private readonly DrawingCanvas canvas = new();
    private readonly StackPanel layers = new() { Spacing = 0 };
    private readonly StackPanel properties = new() { Spacing = 8, Padding = new Thickness(12) };
    private readonly ListView schedule = new() { SelectionMode = ListViewSelectionMode.Single };
    private readonly TextBlock history = new() { TextWrapping = TextWrapping.NoWrap, MaxLines = 3, Height = 54, IsTextSelectionEnabled = true };
    private readonly TextBox command = new() { PlaceholderText = "Type a command (HELP lists them)" };
    private readonly TextBlock coordinates = new() { VerticalAlignment = VerticalAlignment.Center, MinWidth = 260 };
    private readonly TextBlock selection = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly ComboBox units = new() { ItemsSource = new[] { "mm", "cm", "m", "in", "ft" }, PlaceholderText = "Units", MinWidth = 96 };
    private readonly ToggleButton snap = new() { Content = "SNAP", IsChecked = true, MinWidth = 0 };
    private readonly ToggleButton ortho = new() { Content = "ORTHO", MinWidth = 0 };
    private readonly Dictionary<string, TextBox> sizes = [];
    private readonly List<string> log = [];
    private TextBox? description;
    private ComboBox? deductFrom;
    private CadTool tool = CadTools.All[0];
    private TakeoffSheet sheet = new("drawing");
    private string? drawing, sheetFile;
    private Measuring measuring = Measuring.None;
    private int pickedShapes;
    private bool unsaved, closing, dialogOpen;

    private enum Measuring { None, Distance, Outline }

    public MainWindow()
    {
        Title = "Esti Takeoff";
        SystemBackdrop = null;
        shell.RequestedTheme = ElementTheme.Dark;
        Build();
        Content = shell;
        var icon = Path.Combine(AppContext.BaseDirectory, "Assets", "esti.ico");
        if (File.Exists(icon)) AppWindow.SetIcon(icon);
        AppWindow.TitleBar.PreferredTheme = Microsoft.UI.Windowing.TitleBarTheme.Dark;
        AppWindow.Resize(new(1400, 900));
        AppWindow.Closing += async (_, args) =>
        {
            if (closing || !unsaved) return;
            args.Cancel = true;
            if (await Discard()) { closing = true; Close(); }
        };
        canvas.CursorMoved += point => coordinates.Text = FormattableString.Invariant($"X {point.X:0.###}   Y {point.Y:0.###}");
        canvas.SelectionChanged += () => selection.Text = canvas.Selected.Count == 0 ? "Nothing selected" : $"{canvas.Selected.Count} selected";
        canvas.PointPicked += Pick;
        Choose(tool);
        Say("Open a DXF drawing to start (Ctrl+O).");
    }

    public void OpenWhenReady(string file) => shell.Loaded += async (_, _) => await Guard(() => OpenDrawing(file));

    public void Report(string message) => Say(message);

    private static SolidColorBrush Brush(byte shade) => new(Windows.UI.Color.FromArgb(255, shade, shade, shade));

    private void Build()
    {
        shell.Background = Brush(0x26);
        foreach (var host in new Control[] { command, units, snap, ortho, schedule })
            host.FontFamily = (FontFamily)Microsoft.UI.Xaml.Application.Current.Resources["EstiFont"];
        foreach (var height in new[] { GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star), new GridLength(200), GridLength.Auto, GridLength.Auto })
            shell.RowDefinitions.Add(new RowDefinition { Height = height });

        void Row(FrameworkElement element, int row) { Grid.SetRow(element, row); shell.Children.Add(element); }
        Row(Menu(), 0);
        Row(ToolBar(), 1);

        var work = new Grid();
        foreach (var width in new[] { new GridLength(220), new GridLength(1, GridUnitType.Star), new GridLength(280) })
            work.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        work.Children.Add(Panel("Layers", new ScrollViewer { Content = layers }, 0));
        Grid.SetColumn(canvas, 1);
        work.Children.Add(canvas);
        work.Children.Add(Panel("Tool", new ScrollViewer { Content = properties }, 2));
        Row(work, 2);

        var takeoff = new Grid { BorderBrush = Brush(0x39), BorderThickness = new Thickness(0, 1, 0, 0) };
        takeoff.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        takeoff.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        takeoff.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var title = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Padding = new Thickness(12, 4, 12, 4) };
        title.Children.Add(Heading("Takeoff schedule"));
        title.Children.Add(Command("Remove row", RemoveRow));
        takeoff.Children.Add(title);
        var head = Cells("Mark", "Description", "Work", "Quantity", "Unit", "Source", true);
        head.Padding = new Thickness(12, 0, 12, 2);
        Grid.SetRow(head, 1);
        takeoff.Children.Add(head);
        AutomationProperties.SetName(schedule, "Takeoff schedule");
        Grid.SetRow(schedule, 2);
        takeoff.Children.Add(schedule);
        Row(takeoff, 3);

        var line = new StackPanel { Padding = new Thickness(12, 4, 12, 4), Spacing = 4, BorderBrush = Brush(0x39), BorderThickness = new Thickness(0, 1, 0, 0) };
        history.Foreground = Brush(0xC6);
        line.Children.Add(history);
        AutomationProperties.SetName(command, "Command line");
        command.KeyDown += async (_, args) =>
        {
            if (args.Key == VirtualKey.Enter) { args.Handled = true; var text = command.Text; command.Text = ""; await Guard(() => Run(text)); }
            else if (args.Key == VirtualKey.Escape) { args.Handled = true; command.Text = ""; Cancel(); }
        };
        line.Children.Add(command);
        Row(line, 4);

        var status = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 16, Padding = new Thickness(12, 2, 12, 2), Background = Brush(0x16)
        };
        status.Children.Add(coordinates);
        ToolTipService.SetToolTip(snap, "Snap to ends and middles while picking points (F3)");
        ToolTipService.SetToolTip(ortho, "Pick level or plumb from the last point (F8)");
        snap.Click += (_, _) => canvas.Snap = snap.IsChecked == true;
        ortho.Click += (_, _) => canvas.Ortho = ortho.IsChecked == true;
        status.Children.Add(snap);
        status.Children.Add(ortho);
        status.Children.Add(new TextBlock { Text = "Model", VerticalAlignment = VerticalAlignment.Center });
        status.Children.Add(selection);
        selection.Text = "Nothing selected";
        Row(status, 5);

        Key(VirtualKey.Escape, VirtualKeyModifiers.None, Cancel);
        Key(VirtualKey.F3, VirtualKeyModifiers.None, () => { snap.IsChecked = !(snap.IsChecked == true); canvas.Snap = snap.IsChecked == true; });
        Key(VirtualKey.F8, VirtualKeyModifiers.None, () => { ortho.IsChecked = !(ortho.IsChecked == true); canvas.Ortho = ortho.IsChecked == true; });
        canvas.KeyDown += async (_, args) =>
        {
            if (args.Key == VirtualKey.Enter) { args.Handled = true; await Guard(() => { Finish(); return Task.CompletedTask; }); }
        };
    }

    private MenuBar Menu()
    {
        var menu = new MenuBar();
        MenuBarItem Top(string title)
        {
            var item = new MenuBarItem { Title = title };
            menu.Items.Add(item);
            return item;
        }
        void Item(MenuBarItem top, string text, Action action, VirtualKey? key = null, VirtualKeyModifiers modifiers = VirtualKeyModifiers.Control)
        {
            var item = new MenuFlyoutItem { Text = text };
            item.Click += async (_, _) => await Guard(() => { action(); return Task.CompletedTask; });
            if (key is { } value) item.KeyboardAccelerators.Add(new KeyboardAccelerator { Key = value, Modifiers = modifiers });
            top.Items.Add(item);
        }
        var file = Top("File");
        Item(file, "Open drawing…", async () => await Guard(PickDrawing), VirtualKey.O);
        Item(file, "Open schedule…", async () => await Guard(PickSchedule));
        Item(file, "Save schedule…", async () => await Guard(SaveSchedule), VirtualKey.S);
        Item(file, "Exit", Close);
        var edit = Top("Edit");
        Item(edit, "Select all", canvas.SelectAll, VirtualKey.A);
        Item(edit, "Clear selection", canvas.ClearSelection);
        Item(edit, "Remove schedule row", RemoveRow);
        var view = Top("View");
        Item(view, "Zoom extents", canvas.Fit, VirtualKey.Number0);
        Item(view, "Zoom in", () => canvas.Zoom(1.25));
        Item(view, "Zoom out", () => canvas.Zoom(0.8));
        var inquiry = Top("Inquiry");
        Item(inquiry, "Distance (DIST)", () => Begin(Measuring.Distance));
        Item(inquiry, "Draw an outline to measure (PL)", () => Begin(Measuring.Outline));
        foreach (var group in CadTools.All.Append(CadTools.Steel).GroupBy(item => item.Menu))
        {
            var top = Top(group.Key);
            foreach (var item in group) Item(top, $"{item.Name} ({item.Code})", () => Choose(item));
        }
        Item(Top("Help"), "Commands", Help, VirtualKey.F1, VirtualKeyModifiers.None);
        return menu;
    }

    private FrameworkElement ToolBar()
    {
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Padding = new Thickness(8, 2, 8, 6) };
        AutomationProperties.SetName(units, "Drawing units");
        ToolTipService.SetToolTip(units, "Confirm the drawing units before measuring");
        bar.Children.Add(units);
        bar.Children.Add(Command("Open drawing", async () => await Guard(PickDrawing)));
        bar.Children.Add(Command("Save schedule", async () => await Guard(SaveSchedule)));
        bar.Children.Add(Command("Zoom extents", canvas.Fit));
        bar.Children.Add(Command("Distance", () => Begin(Measuring.Distance)));
        bar.Children.Add(Command("Outline", () => Begin(Measuring.Outline)));
        foreach (var item in CadTools.All) bar.Children.Add(Command(item.Name, () => Choose(item)));
        bar.Children.Add(Command("Rebar", () => Choose(CadTools.Steel)));
        return new ScrollViewer
        {
            Content = bar, HorizontalScrollMode = ScrollMode.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollMode = ScrollMode.Disabled
        };
    }

    private Button Command(string text, Action action)
    {
        var button = new Button { Content = text, MinWidth = 0 };
        button.Click += async (_, _) => await Guard(() => { action(); return Task.CompletedTask; });
        return button;
    }

    private void Key(VirtualKey key, VirtualKeyModifiers modifiers, Action action)
    {
        var accelerator = new KeyboardAccelerator { Key = key, Modifiers = modifiers };
        accelerator.Invoked += (_, args) => { args.Handled = true; action(); };
        shell.KeyboardAccelerators.Add(accelerator);
        shell.KeyboardAcceleratorPlacementMode = KeyboardAcceleratorPlacementMode.Hidden;
    }

    private static TextBlock Heading(string text)
    {
        var heading = new TextBlock { Text = text, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetHeadingLevel(heading, Microsoft.UI.Xaml.Automation.Peers.AutomationHeadingLevel.Level2);
        return heading;
    }

    private static Grid Panel(string title, FrameworkElement body, int column)
    {
        var panel = new Grid { BorderBrush = Brush(0x39), BorderThickness = column == 0 ? new Thickness(0, 1, 1, 0) : new Thickness(1, 1, 0, 0) };
        panel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        panel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var heading = Heading(title);
        heading.Margin = new Thickness(12, 6, 12, 4);
        panel.Children.Add(heading);
        Grid.SetRow(body, 1);
        panel.Children.Add(body);
        Grid.SetColumn(panel, column);
        return panel;
    }

    private static Grid Cells(string mark, string text, string work, string quantity, string unit, string source, bool header = false)
    {
        var grid = new Grid { ColumnSpacing = 8 };
        foreach (var width in new[] { new GridLength(72), new GridLength(2, GridUnitType.Star), new GridLength(2, GridUnitType.Star),
                     new GridLength(96), new GridLength(48), new GridLength(1, GridUnitType.Star) })
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        var values = new[] { mark, text, work, quantity, unit, source };
        for (var i = 0; i < values.Length; i++)
        {
            var cell = new TextBlock
            {
                Text = values[i], TextTrimming = TextTrimming.CharacterEllipsis,
                HorizontalAlignment = i == 3 ? HorizontalAlignment.Right : HorizontalAlignment.Left
            };
            if (header) cell.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
            Grid.SetColumn(cell, i);
            grid.Children.Add(cell);
        }
        return grid;
    }

    private void Say(string message)
    {
        log.Add(message);
        history.Text = string.Join(Environment.NewLine, log.TakeLast(3));
        if (log.Count > 200) log.RemoveRange(0, 100);
    }

    private async Task Guard(Func<Task> action)
    {
        try { await action(); }
        catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException or InvalidOperationException
            or UnauthorizedAccessException or OverflowException or FormatException)
        { Say(error.Message); }
    }

    // ───── Files

    private async Task<bool> Discard()
    {
        if (!unsaved) return true;
        if (dialogOpen) return false;
        dialogOpen = true;
        try
        {
            var dialog = new ContentDialog
            {
                XamlRoot = shell.XamlRoot, RequestedTheme = ElementTheme.Dark, Title = "Discard the unsaved takeoff schedule?",
                PrimaryButtonText = "Discard", CloseButtonText = "Keep editing", DefaultButton = ContentDialogButton.Close
            };
            return await dialog.ShowAsync() == ContentDialogResult.Primary;
        }
        finally { dialogOpen = false; }
    }

    private void Initialize(object picker) =>
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));

    private async Task<string?> PickOpen(string extension)
    {
        var picker = new FileOpenPicker();
        picker.FileTypeFilter.Add(extension);
        Initialize(picker);
        return (await picker.PickSingleFileAsync())?.Path;
    }

    private async Task PickDrawing()
    {
        if (await PickOpen(".dxf") is { } file) await OpenDrawing(file);
    }

    private async Task OpenDrawing(string file)
    {
        if (!await Discard()) return;
        if (new FileInfo(file).Length > MaxDxfBytes) throw new InvalidDataException("The drawing is larger than 64 MiB.");
        var read = await Task.Run(() => DxfTakeoff.Read(File.ReadAllBytes(file)));
        drawing = Path.GetFileName(file);
        sheet = new TakeoffSheet(drawing);
        sheetFile = null;
        unsaved = false;
        pickedShapes = 0;
        units.SelectedIndex = -1;
        units.PlaceholderText = read.UnitHint == "Unspecified" ? "Units" : $"File: {read.UnitHint}";
        canvas.Load(read.Paths);
        Title = $"{drawing} - Esti Takeoff";
        ListLayers();
        ListRows();
        Say($"Opened {drawing}: {read.Paths.Count} shapes" + (read.Skipped > 0 ? $", {read.Skipped} unsupported entities left out" : "")
            + ". Confirm the drawing units before measuring.");
    }

    private async Task PickSchedule()
    {
        if (await PickOpen(".csv") is not { } file || !await Discard()) return;
        var opened = TakeoffSheet.Open(file);
        if (drawing is not null && opened.DrawingId != TakeoffSheet.IdFor(drawing))
            Say("This schedule was measured from a differently named drawing.");
        sheet = opened;
        sheetFile = file;
        unsaved = false;
        ListRows();
        Say($"Opened {sheet.Rows.Count} rows from {Path.GetFileName(file)}.");
    }

    private async Task SaveSchedule()
    {
        if (sheet.Rows.Count == 0) throw new ArgumentException("Measure at least one quantity before saving.");
        var picker = new FileSavePicker
        {
            SuggestedFileName = sheetFile is not null ? Path.GetFileNameWithoutExtension(sheetFile)
                : Path.GetFileNameWithoutExtension(drawing ?? "takeoff") + "-takeoff"
        };
        picker.FileTypeChoices.Add("Takeoff CSV for ESTI", [".csv"]);
        Initialize(picker);
        if ((await picker.PickSaveFileAsync())?.Path is not { } file) return;
        sheet.Save(file);
        sheetFile = file;
        unsaved = false;
        Say($"Saved {sheet.Rows.Count} rows to {Path.GetFileName(file)}. In ESTI, on Estimates, choose Import takeoff.");
    }

    // ───── Panels

    private void ListLayers()
    {
        layers.Children.Clear();
        foreach (var group in canvas.Paths.GroupBy(path => path.Layer).OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase))
        {
            var name = group.Key;
            var color = canvas.ColorOf(name);
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Padding = new Thickness(12, 0, 8, 0) };
            var visible = new CheckBox { IsChecked = true, MinWidth = 0, MinHeight = 24, Content = $"{name} ({group.Count()})" };
            visible.Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, color.Red, color.Green, color.Blue));
            visible.Click += (_, _) =>
            {
                if (visible.IsChecked == true) canvas.Hidden.Remove(name);
                else
                {
                    canvas.Hidden.Add(name);
                    canvas.Selected.RemoveWhere(path => path.Layer == name);
                    canvas.ClearSelectionNotice();
                }
                canvas.Invalidate();
            };
            var select = Command("Select", () => canvas.SelectLayer(name));
            AutomationProperties.SetName(select, $"Select layer {name}");
            row.Children.Add(select);
            row.Children.Add(visible);
            layers.Children.Add(row);
        }
    }

    private void ListRows()
    {
        schedule.Items.Clear();
        foreach (var row in sheet.Rows)
        {
            var cells = Cells(row.Mark, row.Floor, row.Work, row.Quantity.ToString("0.00", CultureInfo.InvariantCulture), row.Unit, row.Source);
            var item = new ListViewItem { Content = cells, Tag = row.Mark, HorizontalContentAlignment = HorizontalAlignment.Stretch };
            AutomationProperties.SetName(item, $"{row.Mark} {row.Work} {row.Quantity:0.00} {row.Unit}");
            schedule.Items.Add(item);
        }
        if (deductFrom is not null)
            deductFrom.ItemsSource = sheet.Rows.Where(row => row.Unit == "m3").Select(row => row.Mark).ToArray();
    }

    private void RemoveRow()
    {
        if (schedule.SelectedItem is not ListViewItem { Tag: string mark }) throw new ArgumentException("Select a schedule row first.");
        sheet.Remove(mark);
        unsaved = sheet.Rows.Count > 0;
        ListRows();
        Say($"Removed {mark}.");
    }

    private void Choose(CadTool chosen)
    {
        tool = chosen;
        properties.Children.Clear();
        sizes.Clear();
        deductFrom = null;
        properties.Children.Add(Heading($"{tool.Name} ({tool.Code})"));
        properties.Children.Add(new TextBlock { Text = tool.Hint, TextWrapping = TextWrapping.Wrap });
        foreach (var field in tool.Fields)
        {
            var box = new TextBox { Header = field.Label, Text = field.Default };
            sizes[field.Key] = box;
            properties.Children.Add(box);
        }
        if (tool.Code == "OP")
        {
            deductFrom = new ComboBox { Header = "Deduct from wall row", HorizontalAlignment = HorizontalAlignment.Stretch,
                ItemsSource = sheet.Rows.Where(row => row.Unit == "m3").Select(row => row.Mark).ToArray() };
            properties.Children.Add(deductFrom);
        }
        description = new TextBox { Header = "Description or floor", PlaceholderText = tool.Name };
        properties.Children.Add(description);
        var add = Command("Add to schedule", Add);
        add.Style = (Style)Microsoft.UI.Xaml.Application.Current.Resources["AccentButtonStyle"];
        properties.Children.Add(add);
    }

    private void Add()
    {
        decimal Number(string key)
        {
            var field = tool.Fields.First(item => item.Key == key);
            var text = sizes[key].Text.Trim();
            if (text.Length == 0 && field.Optional) return 0;
            return decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) && value > 0
                ? value : throw new ArgumentException($"Enter {field.Label} as a number greater than zero.");
        }
        if (tool == CadTools.Steel)
        {
            var mark = sheet.AddSteel(Number("count"), Number("length"), Number("mass"), description!.Text);
            Added([mark]);
            return;
        }
        if (units.SelectedItem is not string unit) throw new ArgumentException("Confirm the drawing units in the tool bar.");
        // Drawing order, so marks follow the drawing and not the order of clicking.
        var shapes = canvas.Paths.Where(canvas.Selected.Contains)
            .Select(path => new CadToolShape(path.Id, path.Layer, path.Points, path.Closed)).ToArray();
        var values = tool.Fields.ToDictionary(field => field.Key, field => Number(field.Key));
        var lines = CadTools.Measure(tool, shapes, values);
        Added(sheet.Add(tool, lines, MeasurementCalculator.ConvertQuantity(1, unit, "m"), description!.Text, deductFrom?.SelectedItem as string));
        canvas.ClearSelection();
    }

    private void Added(IReadOnlyList<string> marks)
    {
        unsaved = true;
        ListRows();
        Say(string.Join(" · ", sheet.Rows.Where(row => marks.Contains(row.Mark))
            .Select(row => $"{row.Mark} {row.Type} {row.Quantity.ToString("0.00", CultureInfo.InvariantCulture)} {row.Unit}")));
    }

    // ───── Command line and picking

    private Task Run(string text)
    {
        var typed = text.Trim().ToUpperInvariant();
        if (typed.Length == 0) { Finish(); return Task.CompletedTask; }
        Say($"> {typed}");
        var chosen = CadTools.All.Append(CadTools.Steel).FirstOrDefault(item => item.Code == typed || item.Name.ToUpperInvariant() == typed);
        if (chosen is not null) { Choose(chosen); return Task.CompletedTask; }
        switch (typed)
        {
            case "OPEN": return PickDrawing();
            case "SAVE": return SaveSchedule();
            case "DIST" or "DI": Begin(Measuring.Distance); break;
            case "PL" or "AA": Begin(Measuring.Outline); break;
            case "ADD": Add(); break;
            case "ZE" or "Z E" or "ZOOM": canvas.Fit(); break;
            case "ALL": canvas.SelectAll(); break;
            case "HELP" or "?": Help(); break;
            default: Say($"Unknown command {typed}. Type HELP."); break;
        }
        return Task.CompletedTask;
    }

    private void Help() => Say("DIST distance · PL outline · ZE zoom extents · ALL select all · ADD add to schedule · OPEN · SAVE · "
        + string.Join(" ", CadTools.All.Append(CadTools.Steel).Select(item => $"{item.Code} {item.Name.ToLowerInvariant()}")));

    private void Begin(Measuring kind)
    {
        if (canvas.Paths.Count == 0) throw new ArgumentException("Open a drawing first.");
        measuring = kind;
        canvas.Picking = true;
        canvas.Picked.Clear();
        canvas.Focus(FocusState.Programmatic);
        canvas.Invalidate();
        Say(kind == Measuring.Distance ? "DIST: pick the first point." : "PL: pick the corners, then press Enter.");
    }

    private void Cancel()
    {
        if (canvas.Picking) Say("Cancelled.");
        else canvas.ClearSelection();
        measuring = Measuring.None;
        canvas.Picking = false;
        canvas.Picked.Clear();
        canvas.Invalidate();
    }

    private decimal? Metres => units.SelectedItem is string unit ? MeasurementCalculator.ConvertQuantity(1, unit, "m") : null;

    private string Length(double drawingUnits) => Metres is { } scale
        ? FormattableString.Invariant($"{(decimal)drawingUnits * scale:0.000} m")
        : FormattableString.Invariant($"{drawingUnits:0.###} drawing units");

    private void Pick(DrawingPoint point)
    {
        canvas.Picked.Add(point);
        if (measuring != Measuring.Distance || canvas.Picked.Count < 2) return;
        var (a, b) = (canvas.Picked[0], canvas.Picked[1]);
        Say($"Distance {Length(DrawingView.Distance(a, b))} · dX {Length(Math.Abs(b.X - a.X))} · dY {Length(Math.Abs(b.Y - a.Y))}");
        measuring = Measuring.None;
        canvas.Picking = false;
        canvas.Picked.Clear();
    }

    /// <summary>Turns the picked corners into a selected shape that every tool can measure.</summary>
    private void Finish()
    {
        if (measuring != Measuring.Outline) return;
        var points = canvas.Picked.ToList();
        if (points.Count < 2) throw new ArgumentException("Pick at least two points.");
        var closed = points.Count > 2;
        if (closed) points.Add(points[0]);
        var shape = new DrawingPath($"P{++pickedShapes}", "Picked", points, closed);
        var perimeter = points.Zip(points.Skip(1)).Sum(pair => DrawingView.Distance(pair.First, pair.Second));
        var message = closed ? $"Perimeter {Length(perimeter)}" : $"Length {Length(perimeter)}";
        if (closed && Metres is { } scale)
            message += FormattableString.Invariant($" · Area {new DrawingEvidence("outline", "", 1, "Area", "m²", scale, points).Quantity():0.000} m²");
        measuring = Measuring.None;
        canvas.Picking = false;
        canvas.Picked.Clear();
        var added = !canvas.Paths.Any(path => path.Layer == "Picked");
        canvas.Paths.Add(shape);
        canvas.Selected.Clear();
        canvas.Selected.Add(shape);
        canvas.ClearSelectionNotice();
        if (added) ListLayers();
        canvas.Invalidate();
        Say(message);
    }
}
