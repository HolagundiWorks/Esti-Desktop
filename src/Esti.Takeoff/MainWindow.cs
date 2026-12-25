using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Esti.Application;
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
/// The CAD-style shell. It opens an ESTI project, shows a DXF drawing as an external reference and saves each line, area
/// or set of points drawn over it as a measurement row of the chosen estimate item.
/// </summary>
internal sealed class MainWindow : Window
{
    private const long MaxDxfBytes = 64 * 1024 * 1024;
    private static readonly string Recent = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Esti Takeoff Data", "references.json");

    private readonly IProjectWorkbook workbook = new SqliteProjectWorkbook();
    private readonly Grid shell = new();
    private readonly DrawingCanvas canvas = new();
    private readonly StackPanel layers = new() { Spacing = 0 };
    private readonly StackPanel properties = new() { Spacing = 8, Padding = new Thickness(12) };
    private readonly ListView schedule = new() { SelectionMode = ListViewSelectionMode.Single };
    private readonly TextBlock history = new() { TextWrapping = TextWrapping.NoWrap, MaxLines = 3, Height = 54, IsTextSelectionEnabled = true };
    private readonly TextBox command = new() { PlaceholderText = "Type a command (HELP lists them)" };
    private readonly TextBlock coordinates = new() { VerticalAlignment = VerticalAlignment.Center, MinWidth = 260 };
    private readonly TextBlock drawingName = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly ComboBox estimates = new() { PlaceholderText = "Estimate", Width = 220, DisplayMemberPath = nameof(EstimateChoice.Label) };
    private readonly ComboBox items = new() { PlaceholderText = "Estimate item", Width = 360, DisplayMemberPath = nameof(ItemChoice.Label) };
    private readonly ComboBox units = new() { ItemsSource = new[] { "mm", "cm", "m", "in", "ft" }, PlaceholderText = "Units", MinWidth = 96 };
    private readonly ToggleButton snap = new() { Content = "SNAP", IsChecked = true, MinWidth = 0 };
    private readonly ToggleButton ortho = new() { Content = "ORTHO", MinWidth = 0 };
    private readonly List<TextBox> sizes = [];
    private readonly List<string> log = [];
    // Sizes last typed for each item, so the next wall keeps its thickness and height.
    private readonly Dictionary<string, Dictionary<string, string>> typed = [];
    private readonly TextBlock total = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly StackPanel pickBar = new() { Orientation = Orientation.Horizontal, Spacing = 4, Padding = new Thickness(8, 0, 8, 6) };
    private readonly StackPanel fields = new() { Spacing = 8 };
    private XrefOption? option;
    private TextBox? nos, description, picking;
    private CheckBox? deduct;
    private string? projectPath, projectId, drawing, drawingHash, selected;
    private DraftEstimate? draft;
    private bool distance, drawingShape, listing, dialogOpen;

    private sealed record EstimateChoice(string Id, string Label);
    private sealed record ItemChoice(string Id, string Label);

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
        canvas.CursorMoved += point => coordinates.Text = FormattableString.Invariant($"X {point.X:0.###}   Y {point.Y:0.###}");
        canvas.PointPicked += Pick;
        canvas.MeasurePicked += async key => await Guard(() => { Select(key); return Task.CompletedTask; });
        estimates.SelectionChanged += async (_, _) => await Guard(() => { if (!listing) LoadDraft(); return Task.CompletedTask; });
        items.SelectionChanged += async (_, _) => await Guard(() =>
        {
            if (!listing) { selected = null; Stop(); ShowItem(); Arm(); }
            return Task.CompletedTask;
        });
        units.SelectionChanged += async (_, _) => await Guard(() => { Arm(); canvas.Invalidate(); return Task.CompletedTask; });
        ShowItem();
        Say("Open an ESTI project to start (Ctrl+O).");
    }

    public void OpenWhenReady(string file) => shell.Loaded += async (_, _) => await Guard(() => OpenProject(file));

    public void Report(string message) => Say(message);

    private static SolidColorBrush Brush(byte shade) => new(Windows.UI.Color.FromArgb(255, shade, shade, shade));

    private void Build()
    {
        shell.Background = Brush(0x26);
        foreach (var host in new Control[] { command, estimates, items, units, snap, ortho, schedule })
            host.FontFamily = (FontFamily)Microsoft.UI.Xaml.Application.Current.Resources["EstiFont"];
        foreach (var height in new[] { GridLength.Auto, GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star), new GridLength(200), GridLength.Auto, GridLength.Auto })
            shell.RowDefinitions.Add(new RowDefinition { Height = height });

        void Row(FrameworkElement element, int row) { Grid.SetRow(element, row); shell.Children.Add(element); }
        Row(Menu(), 0);
        Row(ToolBar(), 1);
        Row(pickBar, 2);

        var work = new Grid();
        foreach (var width in new[] { new GridLength(200), new GridLength(1, GridUnitType.Star), new GridLength(280) })
            work.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        work.Children.Add(Panel("Layers", new ScrollViewer { Content = layers }, 0));
        Grid.SetColumn(canvas, 1);
        work.Children.Add(canvas);
        work.Children.Add(Panel("Measurement", new ScrollViewer { Content = properties }, 2));
        Row(work, 3);

        var takeoff = new Grid { BorderBrush = Brush(0x39), BorderThickness = new Thickness(0, 1, 0, 0) };
        takeoff.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        takeoff.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        takeoff.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var title = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Padding = new Thickness(12, 4, 12, 4) };
        title.Children.Add(Heading("Measurements of this item"));
        title.Children.Add(total);
        takeoff.Children.Add(title);
        var head = Cells("Description", "From the drawing", "Nos", "Quantity", "Unit", true);
        head.Padding = new Thickness(12, 0, 12, 2);
        Grid.SetRow(head, 1);
        takeoff.Children.Add(head);
        AutomationProperties.SetName(schedule, "Measurements of this item");
        schedule.SelectionChanged += async (_, _) => await Guard(() =>
        {
            if (!listing && schedule.SelectedItem is ListViewItem { Tag: string key }) Select(key);
            return Task.CompletedTask;
        });
        Grid.SetRow(schedule, 2);
        takeoff.Children.Add(schedule);
        Row(takeoff, 4);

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
        Row(line, 5);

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
        status.Children.Add(drawingName);
        drawingName.Text = "No reference drawing";
        Row(status, 6);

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
        Item(file, "Open project…", async () => await Guard(PickProject), VirtualKey.O);
        Item(file, "Reference drawing…", async () => await Guard(PickDrawing), VirtualKey.R);
        Item(file, "Reload from project", Reload, VirtualKey.F5, VirtualKeyModifiers.None);
        Item(file, "Exit", Close);
        var draw = Top("Draw");
        Item(draw, "Line (L)", () => Draw(XrefShape.Line));
        Item(draw, "Area (A)", () => Draw(XrefShape.Area));
        Item(draw, "Count points (C)", () => Draw(XrefShape.Count));
        var edit = Top("Edit");
        Item(edit, "Delete measurement", DeleteSelected);
        var view = Top("View");
        Item(view, "Zoom extents", canvas.Fit, VirtualKey.Number0);
        Item(view, "Zoom in", () => canvas.Zoom(1.25));
        Item(view, "Zoom out", () => canvas.Zoom(0.8));
        Item(Top("Inquiry"), "Distance (DIST)", BeginDistance);
        Item(Top("Help"), "Commands", Help, VirtualKey.F1, VirtualKeyModifiers.None);
        return menu;
    }

    private FrameworkElement ToolBar()
    {
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Padding = new Thickness(8, 2, 8, 6) };
        AutomationProperties.SetName(estimates, "Estimate");
        AutomationProperties.SetName(items, "Estimate item");
        AutomationProperties.SetName(units, "Drawing units");
        ToolTipService.SetToolTip(units, "Confirm the drawing units before measuring");
        bar.Children.Add(Icon("folder--open", "Open project (Ctrl+O)", async () => await Guard(PickProject)));
        bar.Children.Add(estimates);
        bar.Children.Add(items);
        bar.Children.Add(Icon("document--add", "Reference drawing (Ctrl+R)", async () => await Guard(PickDrawing)));
        bar.Children.Add(units);
        bar.Children.Add(Icon("ruler", "Distance", BeginDistance));
        bar.Children.Add(Icon("view", "Zoom extents (Ctrl+0)", canvas.Fit));
        return new ScrollViewer
        {
            Content = bar, HorizontalScrollMode = ScrollMode.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollMode = ScrollMode.Disabled
        };
    }

    /// <summary>A Carbon icon button; the text is its tooltip and accessible name.</summary>
    private Button Icon(string icon, string text, Action action)
    {
        var button = Command(text, action);
        var (size, data) = Esti.WinUI.CarbonIcons.Icons[icon];
        var glyph = (PathIcon)Microsoft.UI.Xaml.Markup.XamlReader.Load(
            $"<PathIcon xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" Data=\"{data}\" />");
        glyph.Data.Transform = new ScaleTransform { ScaleX = 16d / size, ScaleY = 16d / size };
        button.Content = new Viewbox { Width = 16, Height = 16, Child = new Grid { Width = 16, Height = 16, Children = { glyph } } };
        AutomationProperties.SetName(button, text);
        ToolTipService.SetToolTip(button, text);
        return button;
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

    private static Grid Cells(string text, string source, string nos, string quantity, string unit, bool header = false)
    {
        var grid = new Grid { ColumnSpacing = 8 };
        foreach (var width in new[] { new GridLength(2, GridUnitType.Star), new GridLength(3, GridUnitType.Star),
                     new GridLength(56), new GridLength(96), new GridLength(48) })
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        var values = new[] { text, source, nos, quantity, unit };
        for (var i = 0; i < values.Length; i++)
        {
            var cell = new TextBlock
            {
                Text = values[i], TextTrimming = TextTrimming.CharacterEllipsis,
                HorizontalAlignment = i is 2 or 3 ? HorizontalAlignment.Right : HorizontalAlignment.Left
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
            or UnauthorizedAccessException or OverflowException or FormatException or JsonException or System.Data.Common.DbException)
        { Say(error.Message); }
    }

    // ───── Project and reference drawing

    private async Task<string?> PickOpen(string extension)
    {
        if (dialogOpen) return null;
        dialogOpen = true;
        try
        {
            var picker = new FileOpenPicker();
            picker.FileTypeFilter.Add(extension);
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
            return (await picker.PickSingleFileAsync())?.Path;
        }
        finally { dialogOpen = false; }
    }

    private async Task PickProject()
    {
        if (await PickOpen(".esti") is { } file) await OpenProject(file);
    }

    private async Task OpenProject(string file)
    {
        var project = await Task.Run(() => workbook.Open(file));
        Cancel();
        (projectPath, projectId, selected, draft) = (file, project.Id, null, null);
        Title = $"{project.Details.Name} - Esti Takeoff";
        drawing = drawingHash = null;
        drawingName.Text = "No reference drawing";
        canvas.Load([]);
        ListLayers();
        listing = true;
        var choices = workbook.ListEstimates(file, project.Id).Select(item => new EstimateChoice(item.Id, item.Details.Name)).ToArray();
        estimates.ItemsSource = choices;
        estimates.SelectedIndex = choices.Length > 0 ? 0 : -1;
        listing = false;
        LoadDraft();
        Say(choices.Length == 0 ? "This project has no estimate. Create one with its items in ESTI."
            : $"Opened {project.Details.Name}. Choose an item, then attach a reference drawing.");
        if (References().TryGetValue(file, out var reference) && File.Exists(reference)) await OpenDrawing(reference);
    }

    private async Task PickDrawing()
    {
        if (projectPath is null) throw new InvalidOperationException("Open an ESTI project first.");
        if (await PickOpen(".dxf") is { } file) await OpenDrawing(file);
    }

    private async Task OpenDrawing(string file)
    {
        if (new FileInfo(file).Length > MaxDxfBytes) throw new InvalidDataException("The drawing is larger than 64 MiB.");
        var (read, hash) = await Task.Run(() =>
        {
            var bytes = File.ReadAllBytes(file);
            return (DxfTakeoff.Read(bytes), Convert.ToHexString(SHA256.HashData(bytes)));
        });
        Cancel();
        (drawing, drawingHash, selected) = (file, hash, null);
        drawingName.Text = $"Reference: {Path.GetFileName(file)}";
        // Measurements already taken from this drawing confirm its units.
        var scale = Rows().Select(entry => entry.Row.Evidence!).FirstOrDefault()?.Scale;
        units.SelectedItem = ((string[])units.ItemsSource).FirstOrDefault(unit => MeasurementCalculator.ConvertQuantity(1, unit, "m") == scale);
        units.PlaceholderText = read.UnitHint == "Unspecified" ? "Units" : $"File: {read.UnitHint}";
        canvas.Load(read.Paths);
        ListLayers();
        ShowItem();
        canvas.Fit();
        Arm();
        var changed = Rows().Count(entry => entry.Row.Evidence!.Hash != hash);
        Say($"{Path.GetFileName(file)}: {read.Paths.Count} shapes" + (read.Skipped > 0 ? $", {read.Skipped} unsupported entities left out" : "")
            + (changed > 0 ? $". {changed} measurements were taken before the drawing changed; check them." : "."));
        // Only this computer remembers where the reference is.
        var held = References();
        held[projectPath!] = file;
        Directory.CreateDirectory(Path.GetDirectoryName(Recent)!);
        File.WriteAllText(Recent, JsonSerializer.Serialize(held));
    }

    private static Dictionary<string, string> References()
    {
        try
        {
            if (File.Exists(Recent) && JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Recent)) is { } held)
                return new(held, StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception error) when (error is IOException or JsonException or UnauthorizedAccessException) { App.Log.Error("references", error); }
        return new(StringComparer.OrdinalIgnoreCase);
    }

    private void Reload()
    {
        LoadDraft();
        Arm();
        Say("Read the estimate again.");
    }

    private void LoadDraft()
    {
        var keep = (items.SelectedItem as ItemChoice)?.Id;
        draft = projectPath is not null && estimates.SelectedItem is EstimateChoice estimate
            ? workbook.ReadDraft(projectPath, projectId!, estimate.Id) : null;
        listing = true;
        var choices = draft?.Items.Where(item => XrefMeasure.Options(item).Count > 0)
            .Select(item => new ItemChoice(item.Id, $"{item.Description} · {Unit(item)}")).ToArray() ?? [];
        items.ItemsSource = choices;
        items.SelectedItem = choices.FirstOrDefault(choice => choice.Id == keep) ?? choices.FirstOrDefault();
        listing = false;
        selected = null;
        ShowItem();
    }

    private static string Unit(DraftItem item) => MeasurementTemplate.Find(item.Template).Unit;

    private DraftItem? Item => items.SelectedItem is ItemChoice choice ? draft?.Items.FirstOrDefault(item => item.Id == choice.Id) : null;

    /// <summary>Rows of the estimate measured over the open reference.</summary>
    private IEnumerable<(DraftItem Item, MeasurementRow Row)> Rows() => draft is null || drawing is null ? []
        : draft.Items.SelectMany(item => item.Rows.Select(row => (item, row)))
            .Where(entry => entry.row.Evidence is { Xref: not null } evidence
                && string.Equals(evidence.DrawingId, Path.GetFileName(drawing), StringComparison.OrdinalIgnoreCase));

    // ───── Panels

    private void ListLayers()
    {
        layers.Children.Clear();
        foreach (var group in canvas.Paths.GroupBy(path => path.Layer).OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase))
        {
            var name = group.Key;
            var color = canvas.ColorOf(name);
            var visible = new CheckBox { IsChecked = true, MinWidth = 0, MinHeight = 24, Content = name, Margin = new Thickness(12, 0, 8, 0) };
            visible.Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, color.Red, color.Green, color.Blue));
            visible.Click += (_, _) =>
            {
                if (visible.IsChecked == true) canvas.Hidden.Remove(name);
                else canvas.Hidden.Add(name);
                canvas.Invalidate();
            };
            layers.Children.Add(visible);
        }
    }

    /// <summary>The chosen item: its properties panel, its measurements and every shape on the drawing.</summary>
    private void ShowItem()
    {
        var item = Item;
        var row = item?.Rows.FirstOrDefault(held => held.Id == selected && held.Evidence?.Xref is not null);
        ShowProperties(item, row);
        listing = true;
        schedule.Items.Clear();
        if (item is not null)
        {
            var sheet = MeasurementCalculator.Calculate(item);
            foreach (var held in item.Rows)
            {
                var quantity = sheet.Rows.TryGetValue(held.Id, out var result) && result.Quantity is { } value
                    ? (held.Deduct ? -value : value).ToString("0.00", CultureInfo.InvariantCulture) : "";
                var source = held.Evidence?.Xref is null ? "Entered in ESTI" : held.Notes
                    + (drawing is not null && held.Evidence.Hash != drawingHash
                        && string.Equals(held.Evidence.DrawingId, Path.GetFileName(drawing), StringComparison.OrdinalIgnoreCase)
                            ? " · drawing changed" : "");
                var line = new ListViewItem
                {
                    Content = Cells(held.Description, source, held.Count, quantity, Unit(item)), Tag = held.Id,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch
                };
                AutomationProperties.SetName(line, $"{held.Description} {quantity} {Unit(item)}");
                schedule.Items.Add(line);
                if (held.Id == selected) schedule.SelectedItem = line;
            }
            total.Text = sheet.Net is { } net ? $"Total {net.ToString("0.00", CultureInfo.InvariantCulture)} {Unit(item)}" : "";
        }
        else total.Text = "";
        listing = false;
        canvas.Measures.Clear();
        foreach (var (owner, held) in Rows())
        {
            var evidence = held.Evidence!;
            var area = evidence.Mode == "Area";
            IReadOnlyList<DrawingPoint>[] shapes = evidence.Mode == "Count"
                ? [.. evidence.Points.Select(point => (IReadOnlyList<DrawingPoint>)[point])]
                : [area ? [.. evidence.Points, evidence.Points[0]] : evidence.Points];
            foreach (var points in shapes)
                canvas.Measures.Add(new(held.Id, new(held.Id, "", points, area), owner.Id == item?.Id, held.Deduct));
        }
        canvas.Selected = selected;
        canvas.Invalidate();
    }

    private void ShowProperties(DraftItem? item, MeasurementRow? row)
    {
        properties.Children.Clear();
        sizes.Clear();
        fields.Children.Clear();
        pickBar.Children.Clear();
        (option, nos, description, deduct, picking) = (null, null, null, null, null);
        void Note(string text) => properties.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap });
        if (item is null)
        {
            pickBar.Children.Add(new TextBlock { Text = "Choose an estimate item to get its pick tools.", Margin = new Thickness(4) });
            Note(projectPath is null ? "Open an ESTI project." : "Add items to the estimate in ESTI, then reload (F5).");
            return;
        }
        if (draft!.Approved) Note("This revision is approved. Start the next revision in ESTI to measure.");
        var options = XrefMeasure.Options(item);
        properties.Children.Add(new TextBlock { Text = $"{item.Description} · {Unit(item)}", TextWrapping = TextWrapping.Wrap,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        var evidence = row?.Evidence;
        properties.Children.Add(fields);
        var drawn = evidence is null ? null : options.FirstOrDefault(other => other.Field == evidence.Parameter
            && other.Shape.ToString() == (evidence.Mode == "Length" ? "Line" : evidence.Mode));
        var first = drawn ?? options.FirstOrDefault(other => other.Label == typed.GetValueOrDefault(item.Id)?.GetValueOrDefault(""))
            ?? XrefMeasure.Default(item)!;
        // A saved shape keeps what it measures; a new one can be switched.
        foreach (var choice in row is null ? options : [first])
        {
            var tool = new ToggleButton { Content = choice.Shape == XrefShape.Line ? $"Line: {choice.Field.ToLowerInvariant()}" : choice.Shape.ToString(),
                Tag = choice, MinWidth = 0 };
            ToolTipService.SetToolTip(tool, choice.Label);
            tool.Click += async (_, _) => await Guard(() => { Stop(); Choose(item, choice, evidence); Arm(); return Task.CompletedTask; });
            pickBar.Children.Add(tool);
        }
        Choose(item, first, evidence);
        nos = new TextBox { Header = "Nos", Text = row?.Count ?? "1" };
        description = new TextBox { Header = "Description or location", Text = row?.Description ?? "" };
        deduct = new CheckBox { Content = "Deduction (opening or cut-out)", IsChecked = row?.Deduct == true };
        properties.Children.Add(nos);
        properties.Children.Add(description);
        properties.Children.Add(deduct);
        if (row is null) { Note("Pick on the drawing, then press Enter to save into this item. Esc stops picking."); return; }
        var main = Command("Apply changes", ApplyChanges);
        main.Style = (Style)Microsoft.UI.Xaml.Application.Current.Resources["AccentButtonStyle"];
        main.IsEnabled = !draft.Approved;
        properties.Children.Add(main);
        var remove = Command("Delete measurement", DeleteSelected);
        remove.IsEnabled = !draft.Approved;
        properties.Children.Add(remove);
        properties.Children.Add(Command("New measurement", () => Select(null)));
    }

    /// <summary>Takes a shape for the item: its size boxes, and a button to pick each size off the drawing.</summary>
    private void Choose(DraftItem item, XrefOption choice, DrawingEvidence? evidence)
    {
        var previous = sizes.ToDictionary(box => (string)box.Tag, box => box.Text);
        option = choice;
        fields.Children.Clear();
        sizes.Clear();
        foreach (var tool in pickBar.Children.OfType<ToggleButton>()) tool.IsChecked = tool.Tag is XrefOption other && other.Label == choice.Label;
        foreach (var button in pickBar.Children.OfType<Button>().Where(button => button.Tag is TextBox).ToArray()) pickBar.Children.Remove(button);
        for (var i = 0; i < choice.Sizes.Count; i++)
        {
            var name = choice.Sizes[i];
            var box = new TextBox { Header = $"{name} (m)", Tag = name,
                Text = evidence?.Factors is { } factors && i < factors.Count ? factors[i].ToString(CultureInfo.InvariantCulture)
                    : previous.GetValueOrDefault(name) ?? typed.GetValueOrDefault(item.Id)?.GetValueOrDefault(name) ?? "" };
            sizes.Add(box);
            fields.Children.Add(box);
            var pick = Command($"Pick {name.ToLowerInvariant()}", () => PickSize(box));
            pick.Tag = box;
            pickBar.Children.Add(pick);
        }
    }

    private void Select(string? key)
    {
        selected = key;
        var owner = key is null ? null : draft?.Items.FirstOrDefault(item => item.Rows.Any(row => row.Id == key));
        if (owner is not null && items.ItemsSource is ItemChoice[] choices && owner.Id != (items.SelectedItem as ItemChoice)?.Id)
        {
            listing = true;
            items.SelectedItem = choices.FirstOrDefault(choice => choice.Id == owner.Id);
            listing = false;
        }
        ShowItem();
        if (key is null) Arm();
    }

    // ───── Saving into the project

    /// <summary>Changes the estimate as it is on disk now, so work saved from ESTI in the meantime is kept.</summary>
    private void Save(Func<DraftEstimate, DraftEstimate> change)
    {
        if (projectPath is null || estimates.SelectedItem is not EstimateChoice estimate)
            throw new InvalidOperationException("Open an ESTI project and choose an estimate.");
        var latest = workbook.ReadDraft(projectPath, projectId!, estimate.Id);
        if (latest.Approved) throw new InvalidOperationException("This revision is approved. Start the next revision in ESTI.");
        draft = workbook.SaveDraft(projectPath, projectId!, estimate.Id, change(latest));
        draft = workbook.ReadDraft(projectPath, projectId!, estimate.Id);
    }

    private static decimal Number(TextBox box, string name) =>
        decimal.TryParse(box.Text.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) && value > 0
            ? value : throw new ArgumentException($"Enter {name} as a number greater than zero.");

    private decimal[] Sizes() => sizes.Select(box => Number(box, ((string)box.Tag).ToLowerInvariant())).ToArray();

    private MeasurementRow Build(DraftItem item, XrefOption option, IReadOnlyList<DrawingPoint> points, decimal scale, string reference,
        string hash, string? id) =>
        XrefMeasure.Row(item, option, Sizes(), Number(nos!, "Nos"), deduct!.IsChecked == true, description!.Text, points, scale,
            reference, hash, id);

    private void ApplyChanges()
    {
        var item = Item ?? throw new InvalidOperationException("Choose an item.");
        var evidence = item.Rows.FirstOrDefault(row => row.Id == selected)?.Evidence
            ?? throw new InvalidOperationException("Select a measurement first.");
        if (option is null) throw new InvalidOperationException("This measurement cannot be changed here.");
        var row = Build(item, option, evidence.Points, evidence.Scale, evidence.Xref!, evidence.Hash, selected);
        Save(latest => XrefMeasure.Put(latest, item.Id, row));
        ShowItem();
        Say("Updated the measurement.");
    }

    private void DeleteSelected()
    {
        var item = Item;
        if (item is null || selected is not { } key || item.Rows.All(row => row.Id != key || row.Evidence?.Xref is null))
            throw new InvalidOperationException("Select a measurement drawn here first.");
        Save(latest => XrefMeasure.Remove(latest, item.Id, key));
        selected = null;
        ShowItem();
        Say("Deleted the measurement.");
    }

    // ───── Drawing over the reference

    private Task Run(string text)
    {
        var typed = text.Trim().ToUpperInvariant();
        if (typed.Length == 0) { Finish(); return Task.CompletedTask; }
        Say($"> {typed}");
        switch (typed)
        {
            case "OPEN": return PickProject();
            case "XR" or "XREF": return PickDrawing();
            case "L" or "LINE" or "PL": Draw(XrefShape.Line); break;
            case "A" or "AREA" or "AA": Draw(XrefShape.Area); break;
            case "C" or "COUNT": Draw(XrefShape.Count); break;
            case "E" or "ERASE": DeleteSelected(); break;
            case "DIST" or "DI": BeginDistance(); break;
            case "ZE" or "ZOOM": canvas.Fit(); break;
            case "HELP" or "?": Help(); break;
            default: Say($"Unknown command {typed}. Type HELP."); break;
        }
        return Task.CompletedTask;
    }

    private void Help() => Say("L line · A area · C count points · Enter saves the shape · E delete · DIST distance · ZE zoom extents · XR reference drawing · OPEN project");

    private decimal Scale() => units.SelectedItem is string unit ? MeasurementCalculator.ConvertQuantity(1, unit, "m")
        : throw new InvalidOperationException("Confirm the drawing units in the tool bar.");

    /// <summary>Picks with the chosen item's tool as soon as there is a drawing with known units.</summary>
    private void Arm()
    {
        if (Item is null || option is null || selected is not null || drawing is null || draft!.Approved || units.SelectedItem is null) return;
        Start(false);
        Say(option.Shape switch
        {
            XrefShape.Line => $"LINE gives {option.Field.ToLowerInvariant()}: pick the points, then press Enter.",
            XrefShape.Area => "AREA: pick the corners, then press Enter.",
            _ => "COUNT: pick each place, then press Enter."
        });
    }

    /// <summary>Starts drawing with a named shape; one the item cannot take is refused.</summary>
    private void Draw(XrefShape shape)
    {
        var item = Item ?? throw new InvalidOperationException("Choose an estimate item first.");
        if (drawing is null) throw new InvalidOperationException("Attach a reference drawing first (Ctrl+R).");
        if (draft!.Approved) throw new InvalidOperationException("This revision is approved. Start the next revision in ESTI.");
        _ = Scale();
        if (selected is not null) Select(null);
        Stop();
        if (option?.Shape != shape)
            Choose(item, XrefMeasure.Options(item).FirstOrDefault(other => other.Shape == shape)
                ?? throw new InvalidOperationException($"{item.Description} is in {Unit(item)} and cannot be measured with that shape."), null);
        Arm();
    }

    /// <summary>Two points on the drawing give one of the typed sizes, such as a wall's thickness.</summary>
    private void PickSize(TextBox box)
    {
        if (drawing is null) throw new InvalidOperationException("Attach a reference drawing first (Ctrl+R).");
        _ = Scale();
        picking = box;
        Start(true);
        Say($"Pick two points for {((string)box.Tag).ToLowerInvariant()}.");
    }

    private void BeginDistance()
    {
        if (canvas.Paths.Count == 0) throw new InvalidOperationException("Attach a reference drawing first.");
        _ = Scale();
        picking = null;
        Start(true);
        Say("DIST: pick the first point.");
    }

    private void Start(bool measureDistance)
    {
        (distance, drawingShape) = (measureDistance, !measureDistance);
        canvas.Picking = true;
        canvas.Picked.Clear();
        canvas.Focus(FocusState.Programmatic);
        canvas.Invalidate();
    }

    private void Cancel()
    {
        if (canvas.Picking) Say("Picking stopped. Click a measured shape to change it.");
        else if (selected is not null) Select(null);
        Stop();
    }

    private void Stop()
    {
        distance = drawingShape = false;
        canvas.Picking = false;
        canvas.Picked.Clear();
        canvas.Invalidate();
    }

    private void Pick(DrawingPoint point)
    {
        canvas.Picked.Add(point);
        if (!distance || canvas.Picked.Count < 2) return;
        var (a, b) = (canvas.Picked[0], canvas.Picked[1]);
        var scale = Scale();
        var metres = (decimal)DrawingView.Distance(a, b) * scale;
        Say(FormattableString.Invariant($"Distance {metres:0.000} m"));
        distance = false;
        canvas.Picking = false;
        canvas.Picked.Clear();
        if (picking is null) return;
        picking.Text = Math.Round(metres, 3).ToString("0.###", CultureInfo.InvariantCulture);
        picking = null;
        Arm();
    }

    /// <summary>Saves the drawn shape as a measurement row of the chosen item. Refused shapes stay for correction.</summary>
    private void Finish()
    {
        if (!drawingShape) return;
        var item = Item ?? throw new InvalidOperationException("Choose an estimate item.");
        if (option is null) throw new InvalidOperationException("Choose what the drawn shape gives.");
        var points = canvas.Picked.ToList();
        if (points.Count == 0) return;
        var chosen = option;
        // Store the reference relative to the project, or by name alone: never a path through someone's folders.
        var relative = Path.GetRelativePath(Path.GetDirectoryName(projectPath!)!, drawing!);
        var reference = relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative) ? Path.GetFileName(drawing!) : relative;
        // A refused row leaves the picked points in place, so the sizes can be corrected and Enter pressed again.
        var row = Build(item, chosen, points, Scale(), reference, drawingHash!, null);
        typed[item.Id] = sizes.ToDictionary(box => (string)box.Tag, box => box.Text);
        typed[item.Id][""] = chosen.Label;
        Save(latest => XrefMeasure.Put(latest, item.Id, row));
        Stop();
        ShowItem();
        Arm();
        var quantity = MeasurementCalculator.Calculate(Item!).Rows[row.Id].Quantity;
        Say($"Saved {quantity?.ToString("0.00", CultureInfo.InvariantCulture)} {Unit(item)} to {item.Description}. {total.Text}.");
    }
}
