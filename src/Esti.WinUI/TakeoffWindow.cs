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

namespace Esti.WinUI;

/// <summary>
/// The CAD-style window that measures drawings for the open project. It shows a DXF drawing as an external reference and
/// saves each line, area or set of points drawn over it as a measurement row of the chosen estimate item.
/// </summary>
internal sealed class TakeoffWindow : Window
{
    private const long MaxDxfBytes = 64 * 1024 * 1024;
    private static string Recent => Path.Combine(ProjectWindow.DataFolder(), "takeoff-references.json");
    // Where the separate takeoff app kept them.
    private static string EarlierRecent => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Esti Takeoff Data", "references.json");

    private readonly IProjectWorkbook workbook = new SqliteProjectWorkbook();
    private readonly Grid shell = new();
    private readonly TakeoffCanvas canvas = new();
    private readonly StackPanel layers = new() { Spacing = 0 };
    private readonly StackPanel properties = new() { Spacing = 8, Padding = new Thickness(12) };
    private readonly ListView schedule = new() { SelectionMode = ListViewSelectionMode.Single };
    private readonly TextBlock history = new() { TextWrapping = TextWrapping.NoWrap, MaxLines = 3, Height = 54, IsTextSelectionEnabled = true };
    private readonly TextBox command = new() { PlaceholderText = "Type a command (HELP lists them)" };
    private readonly TextBlock coordinates = new() { VerticalAlignment = VerticalAlignment.Center, MinWidth = 260 };
    private readonly TextBlock drawingName = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly ComboBox estimates = new() { PlaceholderText = "Estimate", HorizontalAlignment = HorizontalAlignment.Stretch, DisplayMemberPath = nameof(EstimateChoice.Label) };
    private readonly ComboBox items = new() { PlaceholderText = "Estimate item", HorizontalAlignment = HorizontalAlignment.Stretch, DisplayMemberPath = nameof(ItemChoice.Label) };
    // Set in the project details; metres unless changed there.
    private string unit = "m";
    private readonly ToggleButton snap = new() { Content = "Snap", IsChecked = true, MinWidth = 0 };
    private readonly ToggleButton ortho = new() { Content = "Ortho", MinWidth = 0 };
    private readonly List<TextBox> sizes = [];
    private readonly List<string> log = [];
    // Sizes last typed for each item, so the next wall keeps its thickness and height.
    private readonly Dictionary<string, Dictionary<string, string>> typed = [];
    private readonly TextBlock total = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly StackPanel pickBar = new() { Orientation = Orientation.Horizontal, Spacing = 4, Padding = new Thickness(8, 0, 8, 6) };
    private readonly StackPanel fields = new() { Spacing = 8 };
    private XrefOption? option;
    private readonly ComboBox levels = new() { PlaceholderText = "Level", HorizontalAlignment = HorizontalAlignment.Stretch, DisplayMemberPath = nameof(TakeoffLevel.Name) };
    private readonly CheckBox defaults = new() { Content = "Default heights", IsChecked = true, MinWidth = 0, Margin = new Thickness(8, 0, 0, 0) };
    private readonly HashSet<string> hiddenItems = [];
    private IReadOnlyList<TakeoffLevel> projectLevels = [];
    private BuildingSetup? setup;
    // An outline waiting for its height, and the row being copied.
    private List<DrawingPoint>? outline;
    private string? copying;
    private TextBox? nos, description, picking;
    private CheckBox? deduct;
    private readonly string projectPath;
    private readonly Action<string> saved;
    private string? projectId, drawing, drawingHash, selected;
    private DraftEstimate? draft;
    private bool distance, drawingShape, listing, dialogOpen;

    private sealed record EstimateChoice(string Id, string Label);
    private sealed record ItemChoice(string Id, string Label);

    /// <param name="projectPath">The project open in the main window, which closes this window when it changes project.</param>
    /// <param name="estimateId">The estimate to start with, or null for the first.</param>
    /// <param name="saved">Told the estimate each time its measurements change here.</param>
    public TakeoffWindow(string projectPath, string? estimateId, Action<string> saved)
    {
        (this.projectPath, this.saved) = (projectPath, saved);
        Title = "Takeoff";
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", ProjectWindow.IsBuilder ? "cobit.ico" : "arto.ico"));
        SystemBackdrop = null;
        Build();
        Content = shell;
        // The shell is light; the drawing keeps a dark model space, as CAD does, so layer colours read the same.
        contrast = Microsoft.UI.System.ThemeSettings.CreateForWindowId(AppWindow.Id);
        contrast.Changed += (_, _) => DispatcherQueue.TryEnqueue(ApplyTheme);
        shell.Loaded += (_, _) => ApplyTheme();
        ApplyTheme();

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
        levels.SelectionChanged += async (_, _) => await Guard(() =>
        {
            if (!listing) { selected = null; Stop(); ShowItem(); Arm(); }
            return Task.CompletedTask;
        });
        defaults.Click += async (_, _) => await Guard(() => { FillHeights(); return Task.CompletedTask; });
        Activated += async (_, args) => await Guard(async () =>
        {
            if (args.WindowActivationState == WindowActivationState.Deactivated || dialogOpen || projectId is null) return;
            var project = await Task.Run(() => workbook.OpenReadOnly(projectPath).Project);
            unit = project.Details.Profile.DrawingUnit;
            ShowReference();
            // The estimate may have been changed in the main window. A shape being picked is left to finish.
            if (!canvas.Picked.Any() && outline is null && copying is null && Changed()) Reload();
        });
        ShowItem();
        var loaded = false;
        shell.Loaded += async (_, _) =>
        {
            if (loaded) return;
            loaded = true;
            await Guard(() => OpenProject(estimateId));
        };
    }

    public string ProjectPath => projectPath;

    // Shared by the shell and recoloured together: the light tokens, or the Windows contrast theme.
    private readonly SolidColorBrush layerBrush = new(), lineBrush = new(), mutedBrush = new(), bandBrush = new();
    private readonly Windows.UI.ViewManagement.UISettings system = new();
    private readonly Microsoft.UI.System.ThemeSettings contrast;

    private void ApplyTheme()
    {
        static Windows.UI.Color Token(string name) => (Windows.UI.Color)Microsoft.UI.Xaml.Application.Current.Resources["Carbon" + name];
        AppWindow.TitleBar.PreferredTheme = contrast.HighContrast
            ? Microsoft.UI.Windowing.TitleBarTheme.UseDefaultAppMode : Microsoft.UI.Windowing.TitleBarTheme.Light;
        if (contrast.HighContrast)
        {
            layerBrush.Color = bandBrush.Color = system.GetColorValue(Windows.UI.ViewManagement.UIColorType.Background);
            lineBrush.Color = mutedBrush.Color = system.GetColorValue(Windows.UI.ViewManagement.UIColorType.Foreground);
            return;
        }
        layerBrush.Color = Token("Gray10");
        lineBrush.Color = Token("Gray30");
        mutedBrush.Color = Token("Gray70");
        bandBrush.Color = Token("Gray20");
    }

    /// <summary>A layer's name beside its colour, so the name keeps the theme's contrast.</summary>
    private static Grid LayerLabel(string text, Windows.UI.Color color)
    {
        var line = new Grid { ColumnSpacing = 8 };
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        line.Children.Add(new Border { Width = 12, Height = 12, Background = new SolidColorBrush(color),
            BorderBrush = new SolidColorBrush((Windows.UI.Color)Microsoft.UI.Xaml.Application.Current.Resources["CarbonGray70"]), BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 4, 0, 0) });
        // A long name wraps in the narrow panel; its tooltip has all of it.
        var name = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, MaxLines = 4, TextTrimming = TextTrimming.CharacterEllipsis };
        Grid.SetColumn(name, 1);
        line.Children.Add(name);
        return line;
    }

    private void Build()
    {
        shell.Background = layerBrush;
        // Denser lists than the main window, as in CAD.
        schedule.Resources["ListViewItemMinHeight"] = 24d;
        foreach (var host in new Control[] { command, estimates, levels, items, defaults, snap, ortho, schedule })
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

        var takeoff = new Grid { BorderBrush = lineBrush, BorderThickness = new Thickness(0, 1, 0, 0) };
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

        var line = new StackPanel { Padding = new Thickness(12, 4, 12, 4), Spacing = 4, BorderBrush = lineBrush, BorderThickness = new Thickness(0, 1, 0, 0) };
        history.Foreground = mutedBrush;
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
            Orientation = Orientation.Horizontal, Spacing = 16, Padding = new Thickness(12, 2, 12, 2), Background = bandBrush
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
        Item(file, "Reference drawing…", async () => await Guard(PickDrawing), VirtualKey.R);
        Item(file, "Reload from project", Reload, VirtualKey.F5, VirtualKeyModifiers.None);
        Item(file, "Close", Close, VirtualKey.W);
        var draw = Top("Draw");
        Item(draw, "Line (L)", () => Draw(XrefShape.Line));
        Item(draw, "Area (A)", () => Draw(XrefShape.Area));
        Item(draw, "Count points (C)", () => Draw(XrefShape.Count));
        var edit = Top("Edit");
        Item(edit, "Copy measurement (CO)", BeginCopy);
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
        // The lists give up width in a narrow window, so the icon buttons are always in view.
        var bar = new Grid { ColumnSpacing = 4, Padding = new Thickness(8, 2, 8, 6) };
        foreach (var (share, most) in new[] { (22, 220), (18, 180), (36, 360) })
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(share, GridUnitType.Star), MaxWidth = most });
        void Add(FrameworkElement element)
        {
            var column = bar.Children.Count;
            if (column >= bar.ColumnDefinitions.Count) bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(element, column);
            bar.Children.Add(element);
        }
        AutomationProperties.SetName(estimates, "Estimate");
        AutomationProperties.SetName(items, "Estimate item");
        AutomationProperties.SetName(levels, "Level");
        Add(estimates);
        Add(levels);
        Add(items);
        Add(Icon("document--add", "Reference drawing (Ctrl+R)", async () => await Guard(PickDrawing)));
        Add(Icon("ruler", "Distance", BeginDistance));
        Add(Icon("view", "Zoom extents (Ctrl+0)", canvas.Fit));
        return bar;
    }

    /// <summary>A Carbon icon button; the text is its tooltip and accessible name.</summary>
    private Button Icon(string icon, string text, Action action)
    {
        var button = Command(text, action);
        var (size, data) = CarbonIcons.Icons[icon];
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

    private Grid Panel(string title, FrameworkElement body, int column)
    {
        var panel = new Grid { BorderBrush = lineBrush, BorderThickness = column == 0 ? new Thickness(0, 1, 1, 0) : new Thickness(1, 1, 0, 0) };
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

    private async Task OpenProject(string? estimateId)
    {
        var project = await Task.Run(() => workbook.OpenReadOnly(projectPath).Project);
        projectId = project.Id;
        unit = project.Details.Profile.DrawingUnit;
        Title = $"{project.Details.Name} - Takeoff";
        listing = true;
        setup = project.Details.Profile.BuildingSetup;
        projectLevels = TakeoffLevel.Of(setup);
        levels.ItemsSource = projectLevels;
        levels.SelectedIndex = projectLevels.Count > 0 ? 0 : -1;
        levels.PlaceholderText = projectLevels.Count > 0 ? "Level" : "No levels in project";
        listing = false;
        ListEstimates(estimateId);
        LoadDraft();
        Say(estimates.SelectedItem is null ? "This project has no estimate. Create one with its items under Estimates."
            : $"Opened {project.Details.Name}. Choose an item, then attach a reference drawing.");
        if (References().TryGetValue(projectPath, out var reference) && File.Exists(reference)) await OpenDrawing(reference);
    }

    private void ListEstimates(string? chosen)
    {
        listing = true;
        var choices = workbook.ListEstimates(projectPath, projectId!).Select(item => new EstimateChoice(item.Id, item.Details.Name)).ToArray();
        estimates.ItemsSource = choices;
        estimates.SelectedItem = choices.FirstOrDefault(choice => choice.Id == chosen) ?? choices.FirstOrDefault();
        listing = false;
    }

    /// <summary>Whether the estimates or the chosen one's measurements differ from what is shown.</summary>
    private bool Changed()
    {
        var held = estimates.ItemsSource as EstimateChoice[] ?? [];
        if (!workbook.ListEstimates(projectPath, projectId!).Select(item => new EstimateChoice(item.Id, item.Details.Name)).SequenceEqual(held)) return true;
        return estimates.SelectedItem is EstimateChoice estimate
            && workbook.ReadDraft(projectPath, projectId!, estimate.Id).Version != draft?.Version;
    }

    private async Task PickDrawing()
    {
        if (projectId is null) return;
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
        ShowReference();
        canvas.Load(read.Paths);
        ListLayers();
        ShowItem();
        canvas.Fit();
        Arm();
        var changed = Rows().Count(entry => entry.Row.Evidence!.Hash != hash);
        Say($"{Path.GetFileName(file)}: {read.Paths.Count} shapes" + (read.Skipped > 0 ? $", {read.Skipped} unsupported entities left out" : "")
            + (changed > 0 ? $". {changed} measurements were taken before the drawing changed; check them." : "."));
        if (read.UnitHint != "Unspecified" && read.UnitHint != unit)
            Say($"The drawing says it is in {read.UnitHint} but the project uses {unit}. If that is wrong, change Drawing units in the project details.");
        // Only this computer remembers where the reference is.
        var held = References();
        held[projectPath] = file;
        Directory.CreateDirectory(Path.GetDirectoryName(Recent)!);
        File.WriteAllText(Recent, JsonSerializer.Serialize(held));
    }

    private static Dictionary<string, string> References()
    {
        try
        {
            var stored = File.Exists(Recent) ? Recent : EarlierRecent;
            if (File.Exists(stored) && JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(stored)) is { } held)
                return new(held, StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception error) when (error is IOException or JsonException or UnauthorizedAccessException) { App.Log.Error("references", error); }
        return new(StringComparer.OrdinalIgnoreCase);
    }

    private void Reload()
    {
        if (projectId is null) return;
        ListEstimates((estimates.SelectedItem as EstimateChoice)?.Id);
        LoadDraft();
        Arm();
        Say("Read the estimate again.");
    }

    private void LoadDraft()
    {
        var keep = (items.SelectedItem as ItemChoice)?.Id;
        draft = projectId is not null && estimates.SelectedItem is EstimateChoice estimate
            ? workbook.ReadDraft(projectPath, projectId!, estimate.Id) : null;
        listing = true;
        var choices = draft?.Items.Where(item => XrefMeasure.Options(item).Count > 0)
            .Select(item => new ItemChoice(item.Id, $"{item.Description} · {Unit(item)}")).ToArray() ?? [];
        items.ItemsSource = choices;
        items.SelectedItem = choices.FirstOrDefault(choice => choice.Id == keep) ?? choices.FirstOrDefault();
        listing = false;
        selected = null;
        ListLayers();
        ShowItem();
    }

    private TakeoffLevel? Level => levels.SelectedItem as TakeoffLevel;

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
            var visible = new CheckBox { IsChecked = true, MinWidth = 0, MinHeight = 24, Margin = new Thickness(12, 0, 8, 0),
                Content = LayerLabel(name, TakeoffCanvas.Shown(color)) };
            ToolTipService.SetToolTip(visible, name);
            AutomationProperties.SetName(visible, $"Show {name}");
            visible.Click += (_, _) =>
            {
                if (visible.IsChecked == true) canvas.Hidden.Remove(name);
                else canvas.Hidden.Add(name);
                canvas.Invalidate();
            };
            layers.Children.Add(visible);
        }
        if (draft is null) return;
        var title = Heading("Takeoff layers");
        title.Margin = new Thickness(12, 10, 12, 4);
        layers.Children.Add(title);
        foreach (var item in draft.Items.Where(item => XrefMeasure.Options(item).Count > 0))
        {
            var style = TakeoffStyle.For(draft.Items, item.Id);
            var visible = new CheckBox
            {
                IsChecked = !hiddenItems.Contains(item.Id), MinWidth = 0, MinHeight = 24, Margin = new Thickness(12, 0, 8, 0),
                Content = LayerLabel($"{style.Layer}  {style.Weight.ToString("0.00", CultureInfo.InvariantCulture)} mm{(style.Dashed ? " dashed" : "")}\n{item.Description}",
                    TakeoffCanvas.Shown(new((byte)(style.Rgb >> 16), (byte)(style.Rgb >> 8), (byte)style.Rgb)))
            };
            ToolTipService.SetToolTip(visible, item.Description);
            AutomationProperties.SetName(visible, $"Show {style.Layer} {item.Description}");
            visible.Click += (_, _) =>
            {
                if (visible.IsChecked == true) hiddenItems.Remove(item.Id);
                else hiddenItems.Add(item.Id);
                ShowItem();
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
                    ? value.ToString("0.00", CultureInfo.InvariantCulture) : "";
                var source = held.Evidence?.Xref is null ? "Typed in the estimate" : held.Notes
                    + (drawing is not null && held.Evidence.Hash != drawingHash
                        && string.Equals(held.Evidence.DrawingId, Path.GetFileName(drawing), StringComparison.OrdinalIgnoreCase)
                            ? " · drawing changed" : "");
                var line = new ListViewItem
                {
                    Content = Cells(held.Deduct ? $"Less: {held.Description}" : held.Description, source, held.Count, quantity, Unit(item)), Tag = held.Id,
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
            if (hiddenItems.Contains(owner.Id) || evidence.Level.Length > 0 && Level is { } level && evidence.Level != level.Name) continue;
            var style = TakeoffStyle.For(draft!.Items, owner.Id);
            var color = new SkiaSharp.SKColor((byte)(style.Rgb >> 16), (byte)(style.Rgb >> 8), (byte)style.Rgb);
            var area = evidence.Mode == "Area";
            // A line of length with a typed thickness or width is drawn as wide as the work.
            var band = 0d;
            if (evidence.Mode == "Length" && evidence.Factors is { } factors)
            {
                var names = MeasurementTemplate.Find(owner.Template).Fields.Select(field => field.Label)
                    .Where(name => name != evidence.Parameter).ToList();
                var across = names.FindIndex(name => name is "Thickness" or "Breadth" or "Width");
                if (across >= 0 && across < factors.Count) band = (double)(factors[across] / evidence.Scale);
            }
            foreach (var offset in new[] { new DrawingPoint(0, 0) }.Concat(evidence.Copies ?? []))
            {
                var placed = evidence.Points.Select(point => new DrawingPoint(point.X + offset.X, point.Y + offset.Y)).ToArray();
                IReadOnlyList<DrawingPoint>[] shapes = evidence.Mode == "Count"
                    ? [.. placed.Select(point => (IReadOnlyList<DrawingPoint>)[point])]
                    : [area ? [.. placed, placed[0]] : placed];
                foreach (var points in shapes)
                    canvas.Measures.Add(new(held.Id, new(held.Id, "", points, area), owner.Id == item?.Id, held.Deduct,
                        color, (float)(style.Weight * 6), style.Dashed, band));
            }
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
            Note("Add items to the estimate in the main window. They show here when you come back.");
            return;
        }
        if (draft!.Approved) Note("This revision is approved. Start the next revision under Pricing and issue to measure.");
        var options = XrefMeasure.Options(item);
        properties.Children.Add(new TextBlock { Text = $"{item.Description} · {Unit(item)}", TextWrapping = TextWrapping.Wrap,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        if (draft.Approved && row is null)
        {
            pickBar.Children.Add(new TextBlock { Text = "Approved revision: view only.", Margin = new Thickness(4) });
            return;
        }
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
        if (XrefMeasure.Options(item).Any(choice => choice.Sizes.Contains("Height"))) pickBar.Children.Add(defaults);
        Choose(item, first, evidence);
        nos = new TextBox { Header = "Nos", Text = row?.Count ?? "1" };
        description = new TextBox { Header = "Description or location", Text = row is null ? "" : XrefMeasure.Typed(row) };
        deduct = new CheckBox { Content = "Deduction (opening or cut-out)", IsChecked = row?.Deduct == true };
        properties.Children.Add(nos);
        properties.Children.Add(description);
        properties.Children.Add(deduct);
        // An opening takes the level's lintel height, everything else its floor height.
        deduct.Click += (_, _) => FillHeights();
        if (row is null) FillHeights();
        if (row is null) { Note("Pick on the drawing, then press Enter to save into this item. Esc stops picking."); return; }
        if (draft.Approved)
        {
            foreach (var box in sizes.Append(nos).Append(description)) box.IsReadOnly = true;
            deduct.IsEnabled = false;
            pickBar.Children.Clear();
            pickBar.Children.Add(new TextBlock { Text = "Approved revision: view only.", Margin = new Thickness(4) });
            return;
        }
        var main = Command("Apply changes", ApplyChanges);
        main.Style = (Style)Microsoft.UI.Xaml.Application.Current.Resources["AccentButtonStyle"];
        properties.Children.Add(main);
        var copy = Command("Copy to another place", BeginCopy);
        properties.Children.Add(copy);
        var remove = Command("Delete measurement", DeleteSelected);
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
        foreach (var tool in pickBar.Children.OfType<ToggleButton>())
            if (tool.Tag is XrefOption other) tool.IsChecked = other.Label == choice.Label;
        foreach (var button in pickBar.Children.OfType<Button>().Where(button => button.Tag is TextBox).ToArray()) pickBar.Children.Remove(button);
        for (var i = 0; i < choice.Sizes.Count; i++)
        {
            var name = choice.Sizes[i];
            var box = new TextBox { Header = $"{name} (m)", Tag = name,
                Text = evidence?.Factors is { } factors && i < factors.Count ? factors[i].ToString(CultureInfo.InvariantCulture)
                    : previous.GetValueOrDefault(name) ?? typed.GetValueOrDefault(item.Id)?.GetValueOrDefault(name)
                        ?? TakeoffLevel.UsualSize(setup, item, name)?.ToString("0.####", CultureInfo.InvariantCulture) ?? "" };
            sizes.Add(box);
            fields.Children.Add(box);
            var pick = Command($"Pick {name.ToLowerInvariant()}", () => PickSize(box));
            pick.Tag = box;
            pickBar.Children.Add(pick);
        }
    }

    /// <summary>Puts the level's predefined height in the height box when default heights are on.</summary>
    private void FillHeights()
    {
        if (defaults.IsChecked != true || sizes.FirstOrDefault(box => (string)box.Tag == "Height") is not { } height) return;
        var value = deduct?.IsChecked == true ? Level?.Lintel : Level?.Height;
        if (value is { } metres) height.Text = metres.ToString("0.###", CultureInfo.InvariantCulture);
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

    /// <summary>Changes the estimate as it is on disk now, so work saved from the main window in the meantime is kept.</summary>
    private void Save(Func<DraftEstimate, DraftEstimate> change)
    {
        if (projectId is null || estimates.SelectedItem is not EstimateChoice estimate)
            throw new InvalidOperationException("Choose an estimate.");
        var latest = workbook.ReadDraft(projectPath, projectId!, estimate.Id);
        if (latest.Approved) throw new InvalidOperationException(ApprovedMessage);
        workbook.SaveDraft(projectPath, projectId!, estimate.Id, change(latest));
        draft = workbook.ReadDraft(projectPath, projectId!, estimate.Id);
        saved(estimate.Id);
    }

    private const string ApprovedMessage = "This revision is approved. Start the next revision under Pricing and issue.";

    private static decimal Number(TextBox box, string name) =>
        decimal.TryParse(box.Text.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) && value > 0
            ? value : throw new ArgumentException($"Enter {name} as a number greater than zero.");

    private decimal[] Sizes() => sizes.Select(box => Number(box, ((string)box.Tag).ToLowerInvariant())).ToArray();

    private void ApplyChanges()
    {
        var item = Item ?? throw new InvalidOperationException("Choose an item.");
        var evidence = item.Rows.FirstOrDefault(row => row.Id == selected)?.Evidence
            ?? throw new InvalidOperationException("Select a measurement first.");
        if (option is null) throw new InvalidOperationException("This measurement cannot be changed here.");
        var row = XrefMeasure.Row(item, option, Sizes(), Number(nos!, "Nos"), deduct!.IsChecked == true, description!.Text,
            evidence.Points, evidence.Scale, evidence.Xref!, evidence.Hash, selected, evidence.Level, evidence.Copies);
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

    /// <summary>Places the selected shape again wherever the drawing is clicked, adding one to Nos each time.</summary>
    private void BeginCopy()
    {
        var item = Item;
        if (item is null || selected is not { } key || item.Rows.All(row => row.Id != key || row.Evidence?.Xref is null))
            throw new InvalidOperationException("Select a measurement first: press Esc, then click its shape or row.");
        if (draft!.Approved) throw new InvalidOperationException(ApprovedMessage);
        Stop();
        copying = key;
        canvas.Picking = true;
        canvas.Focus(FocusState.Programmatic);
        canvas.Invalidate();
        Say("COPY: the first corner goes where you click. Click each place, then Esc.");
    }

    private void Place(DrawingPoint point)
    {
        var item = Item!;
        var key = copying!;
        canvas.Picked.Clear();
        Save(latest =>
        {
            var row = latest.Items.FirstOrDefault(entry => entry.Id == item.Id)?.Rows.FirstOrDefault(held => held.Id == key)
                ?? throw new InvalidOperationException("The measurement is no longer in the estimate.");
            var from = row.Evidence!.Points[0];
            return XrefMeasure.Put(latest, item.Id, XrefMeasure.Copy(row, new(point.X - from.X, point.Y - from.Y)));
        });
        ShowItem();
        // Showing the item again leaves the copy tool running.
        (copying, canvas.Picking) = (key, true);
        Say($"Copied. Nos is now {Item!.Rows.First(row => row.Id == key).Count}. {total.Text}.");
    }

    // ───── Drawing over the reference

    private Task Run(string text)
    {
        var typed = text.Trim().ToUpperInvariant();
        if (typed.Length == 0) { Finish(); return Task.CompletedTask; }
        Say($"> {typed}");
        switch (typed)
        {
            case "XR" or "XREF": return PickDrawing();
            case "L" or "LINE" or "PL": Draw(XrefShape.Line); break;
            case "A" or "AREA" or "AA": Draw(XrefShape.Area); break;
            case "C" or "COUNT": Draw(XrefShape.Count); break;
            case "E" or "ERASE": DeleteSelected(); break;
            case "CO" or "COPY" or "CP": BeginCopy(); break;
            case "DIST" or "DI": BeginDistance(); break;
            case "ZE" or "ZOOM": canvas.Fit(); break;
            case "HELP" or "?": Help(); break;
            default: Say($"Unknown command {typed}. Type HELP."); break;
        }
        return Task.CompletedTask;
    }

    private void Help() => Say("L line · A area · C count points · Enter saves the shape · CO copy · E delete · DIST distance · ZE zoom extents · XR reference drawing");

    private decimal Scale() => MeasurementCalculator.ConvertQuantity(1, unit, "m");

    private void ShowReference()
    {
        if (drawing is not null) drawingName.Text = $"Reference: {Path.GetFileName(drawing)} · drawn in {unit}";
    }

    /// <summary>Picks with the chosen item's tool as soon as there is a drawing .</summary>
    private void Arm()
    {
        if (Item is null || option is null || selected is not null || drawing is null || draft!.Approved) return;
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
        if (draft!.Approved) throw new InvalidOperationException(ApprovedMessage);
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
        (outline, copying, picking) = (null, null, null);
        canvas.Picking = false;
        canvas.Picked.Clear();
        canvas.Invalidate();
    }

    private void Pick(DrawingPoint point)
    {
        if (copying is not null) { _ = Guard(() => { Place(point); return Task.CompletedTask; }); return; }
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
        if (outline is null) Arm();
        else _ = Guard(() => { Finish(); return Task.CompletedTask; });
    }

    /// <summary>Saves the drawn shape as a measurement row of the chosen item. Refused shapes stay for correction.</summary>
    private void Finish()
    {
        if (!drawingShape && outline is null) return;
        var item = Item ?? throw new InvalidOperationException("Choose an estimate item.");
        if (option is null) throw new InvalidOperationException("Choose what the drawn shape gives.");
        var points = outline ?? canvas.Picked.ToList();
        if (points.Count == 0) return;
        var chosen = option;
        if (outline is null && chosen.Shape == XrefShape.Area && sizes is [var height] && height.Text.Trim().Length == 0)
        {
            var name = ((string)height.Tag).ToLowerInvariant();
            _ = XrefMeasure.Row(item, chosen, [1m], 1, false, "", points, Scale(), "check.dxf", "");
            (outline, picking, drawingShape) = (points, height, false);
            (distance, canvas.Picking) = (true, true);
            canvas.Picked.Clear();
            canvas.Invalidate();
            Say($"Outline taken. Draw a line for its {name} (two points), or type it and press Enter.");
            return;
        }
        // Store the reference relative to the project, or by name alone: never a path through someone's folders.
        var relative = Path.GetRelativePath(Path.GetDirectoryName(projectPath)!, drawing!);
        var reference = relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative) ? Path.GetFileName(drawing!) : relative;
        // A refused row leaves the picked points in place, so the sizes can be corrected and Enter pressed again.
        var row = XrefMeasure.Row(item, chosen, Sizes(), Number(nos!, "Nos"), deduct!.IsChecked == true, description!.Text, points,
            Scale(), reference, drawingHash!, null, Level?.Name ?? "");
        typed[item.Id] = sizes.ToDictionary(box => (string)box.Tag, box => box.Text);
        typed[item.Id][""] = chosen.Label;
        Save(latest => XrefMeasure.Put(latest, item.Id, row));
        Stop();
        canvas.Picked.Clear();
        ShowItem();
        Arm();
        var quantity = MeasurementCalculator.Calculate(Item!).Rows[row.Id].Quantity;
        Say($"Saved {quantity?.ToString("0.00", CultureInfo.InvariantCulture)} {Unit(item)} to {item.Description}. {total.Text}.");
    }
}
