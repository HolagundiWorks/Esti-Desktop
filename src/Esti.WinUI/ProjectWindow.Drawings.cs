using System.Runtime.InteropServices.WindowsRuntime;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using SkiaSharp;
using Windows.Storage.Streams;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private sealed record DrawingChoice(DrawingEntry Entry)
    {
        public string Label => $"{Entry.Number} · r{Entry.Revision}";
    }

    private sealed record WorkItemChoice(DraftItem Item, string Unit)
    {
        public string Label => $"{Item.Description} · {Unit}";
    }

    /// <param name="Path">In drawing units, for measuring.</param>
    private sealed record PathChoice(int Index, DrawingPath Path)
    {
        public string Label => $"{Path.Layer} · {(Path.Points.Count == 1 ? "point" : Path.Closed ? "closed" : "open")} · {Path.Id}";
    }

    /// <summary>
    /// DXF takeoff: load a drawing, confirm its units, select shapes and add their length, area or count to a work item as
    /// measurement rows that keep the drawing evidence. Loading a file of the same name makes its next revision.
    /// </summary>
    private void ShowDrawings(Estimate estimate)
    {
        var path = projectPath!;
        var owner = project!;
        var draft = workbook.ReadDraft(path, owner.Id, estimate.Id);
        var editable = !readOnly && !draft.Approved;
        var page = Show("drawings", $"{estimate.Details.Name} · DXF takeoff",
            [.. EstimateBreadcrumbs(), new("Measurements", () => ShowDraft(estimate))], "DXF takeoff", estimateTabContext: estimate);

        DrawingEntry? selected = null;
        DxfTakeoff? model = null;
        decimal scale = 0;
        IReadOnlyList<DrawingPath> display = [];
        var updating = false;
        var loading = false;
        const string AllLayers = "(all layers)";

        var register = new ComboBox { Header = "Drawing", DisplayMemberPath = nameof(DrawingChoice.Label), MinWidth = 320 };
        var units = new ComboBox { Header = "Drawing units", ItemsSource = new[] { "mm", "cm", "m", "in", "ft" }, MinWidth = 140 };
        var layers = new ComboBox { Header = "Layer", MinWidth = 200 };
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = WorkspaceSpacing.Related };
        foreach (var box in new[] { register, units, layers }) bar.Children.Add(box);

        var panel = new StackPanel { Spacing = WorkspaceSpacing.Related };
        var boxes = new Dictionary<string, TextBox>();
        var targets = new Dictionary<string, ComboBox>();
        TextBox? rowName = null;
        // The Esti CAD Kit's take-off tools as a menu bar over the drawing.
        var tool = CadTools.All[0];
        var menu = new MenuBar();
        AutomationProperties.SetName(menu, "CAD Kit tools");
        page.Children.Add(menu);
        page.Children.Add(bar);

        var image = new Image { Stretch = Stretch.None, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        AutomationProperties.SetName(image, "Loaded DXF drawing");
        var overlay = new Canvas();
        var surface = new Grid { Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent), Children = { image, overlay } };
        var scroller = new ScrollViewer
        {
            Content = surface, ZoomMode = ZoomMode.Enabled, MinZoomFactor = 0.2f, MaxZoomFactor = 5f, Height = 460,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollMode = ScrollMode.Auto, VerticalScrollMode = ScrollMode.Auto,
            BorderBrush = (Brush)CarbonDesktop.Resources["CardStrokeColorDefaultBrush"], BorderThickness = new Thickness(1)
        };
        AutomationProperties.SetName(scroller, "Drawing viewer");
        var info = Label("");
        var entities = new ListView
        {
            Header = "Shapes (click here or on the drawing to select)", MaxHeight = 200, SelectionMode = ListViewSelectionMode.Multiple,
            DisplayMemberPath = nameof(PathChoice.Label)
        };
        var status = Label("Load a DXF drawing.");

        var commands = new List<Button>
        {
            Action("Select all shown", () => { entities.SelectAll(); return Task.CompletedTask; }),
            Action("Clear selection", () => { entities.SelectedItems.Clear(); return Task.CompletedTask; }),
            Action("Zoom in", () => { scroller.ChangeView(null, null, Math.Min(5f, scroller.ZoomFactor * 1.25f)); return Task.CompletedTask; }),
            Action("Zoom out", () => { scroller.ChangeView(null, null, Math.Max(0.2f, scroller.ZoomFactor * 0.8f)); return Task.CompletedTask; })
        };
        if (!readOnly)
            commands.Insert(0, Action("Load DXF…", async () =>
            {
                var file = await PickOpen(".dxf");
                if (file is null) return;
                var name = System.IO.Path.GetFileNameWithoutExtension(file);
                var entry = await Task.Run(() => workbook.AddDrawing(path, owner.Id, name, name, file));
                RefreshRegister(entry.Id);
                await Guard(() => Open(entry));
                ReportStatus($"Loaded {entry.Number} revision {entry.Revision}.");
            }));
        page.Children.Add(Actions([.. commands]));
        page.Children.Add(info);
        page.Children.Add(scroller);
        page.Children.Add(entities);
        page.Children.Add(status);

        page.Children.Add(panel);
        foreach (var group in CadTools.All.Append(CadTools.Steel).GroupBy(item => item.Menu))
        {
            var top = new MenuBarItem { Title = group.Key };
            foreach (var item in group)
            {
                var entry = new MenuFlyoutItem { Text = item.Name };
                entry.Click += (_, _) => Choose(item);
                top.Items.Add(entry);
            }
            menu.Items.Add(top);
        }
        Choose(tool);

        register.SelectionChanged += async (_, _) =>
        {
            if (!updating && register.SelectedItem is DrawingChoice choice) await Guard(() => Open(choice.Entry));
        };
        units.SelectionChanged += (_, _) =>
        {
            if (model is null || units.SelectedItem is not string unit) return;
            scale = MeasurementCalculator.ConvertQuantity(1, unit, "m");
            status.Text = $"Units confirmed: {unit}.";
        };
        layers.SelectionChanged += async (_, _) =>
        {
            if (!updating && model is { } current && layers.SelectedItem is string layer)
                await Guard(() => Render(current, layer == AllLayers ? null : layer));
        };
        entities.SelectionChanged += (_, _) => Redraw();
        surface.PointerPressed += (_, args) => Pick(args);
        RefreshRegister(null);
        if (register.SelectedItem is DrawingChoice first) _ = Guard(() => Open(first.Entry));

        void RefreshRegister(string? id)
        {
            var items = workbook.ListDrawings(path)
                .Where(entry => entry.FileName.EndsWith(".dxf", StringComparison.OrdinalIgnoreCase))
                .Select(entry => new DrawingChoice(entry)).ToArray();
            updating = true;
            register.ItemsSource = items;
            register.SelectedItem = items.FirstOrDefault(item => item.Entry.Id == id) ?? items.FirstOrDefault();
            updating = false;
        }

        async Task Guard(Func<Task> action)
        {
            if (loading) return;
            loading = true;
            try { await action(); }
            catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException or InvalidOperationException
                or System.Data.Common.DbException or UnauthorizedAccessException or OverflowException or NotSupportedException)
            { status.Text = error.Message; }
            finally { loading = false; }
        }

        async Task Open(DrawingEntry entry)
        {
            selected = entry;
            model = null;
            scale = 0;
            image.Source = null;
            entities.ItemsSource = null;
            var read = await Task.Run(() => DxfTakeoff.Read(workbook.ReadDrawing(path, entry.Id)));
            model = read;
            updating = true;
            layers.ItemsSource = new[] { AllLayers }.Concat(read.Paths.Select(item => item.Layer).Distinct().Order()).ToArray();
            layers.SelectedIndex = 0;
            units.SelectedIndex = -1;
            updating = false;
            await Render(read, null);
            var newer = workbook.ListDrawings(path).Any(other => string.Equals(other.Number, entry.Number, StringComparison.OrdinalIgnoreCase)
                && other.Revision > entry.Revision);
            info.Text = (newer ? "Superseded revision · " : "") + $"{read.Paths.Count} shapes · file units: {read.UnitHint}"
                + (read.Skipped > 0 ? $" · {read.Skipped} unsupported entities left out" : "");
            status.Text = "Confirm the drawing units before measuring.";
        }

        async Task Render(DxfTakeoff drawing, string? layer)
        {
            var theme = (ResourceDictionary)CarbonDesktop.ThemeDictionaries[ShellRoot.ActualTheme == ElementTheme.Dark ? "Default" : "Light"];
            SKColor Color(string key) { var c = ((SolidColorBrush)theme[key]).Color; return new SKColor(c.R, c.G, c.B, c.A); }
            var (background, foreground) = (Color("EstiLayer"), Color("EstiText"));
            var rendered = await Task.Run(() => DrawingRenderer.RenderDxf(drawing, layer, background, foreground));
            // Measure on the drawing's own coordinates; the overlay uses the projected copies in the same order.
            display = rendered.Paths;
            entities.ItemsSource = drawing.Paths.Where(item => layer is null || item.Layer == layer)
                .Select((item, index) => new PathChoice(index, item)).ToArray();
            using var stream = new InMemoryRandomAccessStream();
            await stream.WriteAsync(rendered.Png.AsBuffer());
            stream.Seek(0);
            var bitmap = new BitmapImage();
            await bitmap.SetSourceAsync(stream);
            image.Source = bitmap;
            surface.Width = overlay.Width = rendered.Width;
            surface.Height = overlay.Height = rendered.Height;
            // Show the whole drawing to begin with.
            var room = scroller.ActualWidth > 0 ? scroller.ActualWidth : rendered.Width;
            scroller.ChangeView(0, 0, (float)Math.Clamp(Math.Min(room / rendered.Width, scroller.Height / rendered.Height), 0.2, 1), true);
            Redraw();
        }

        void Pick(PointerRoutedEventArgs args)
        {
            if (image.Source is null || display.Count == 0 || entities.ItemsSource is not PathChoice[] shown) return;
            var position = args.GetCurrentPoint(overlay).Position;
            var point = new DrawingPoint(position.X, position.Y);
            var closest = display.Select((item, index) => (index, distance: HitDistance(item, point))).MinBy(candidate => candidate.distance);
            if (closest.distance > 12 / Math.Max(0.2, scroller.ZoomFactor) || closest.index >= shown.Length) return;
            var choice = shown[closest.index];
            if (!entities.SelectedItems.Remove(choice)) entities.SelectedItems.Add(choice);
        }

        void Redraw()
        {
            overlay.Children.Clear();
            var brush = (Brush)Microsoft.UI.Xaml.Application.Current.Resources["AccentFillColorDefaultBrush"];
            foreach (var choice in entities.SelectedItems.OfType<PathChoice>().Where(item => item.Index < display.Count))
            {
                var line = new Polyline { StrokeThickness = 3, Stroke = brush };
                foreach (var point in display[choice.Index].Points) line.Points.Add(new Windows.Foundation.Point(point.X, point.Y));
                overlay.Children.Add(line);
                var start = display[choice.Index].Points[0];
                var mark = new Ellipse { Width = 6, Height = 6, Fill = brush };
                Canvas.SetLeft(mark, start.X - 3);
                Canvas.SetTop(mark, start.Y - 3);
                overlay.Children.Add(mark);
            }
        }

        // Shows the chosen tool's sizes and the work items its quantities go to.
        void Choose(CadTool chosen)
        {
            tool = chosen;
            panel.Children.Clear();
            boxes.Clear();
            targets.Clear();
            panel.Children.Add(SectionHeading(tool.Name));
            panel.Children.Add(Label(tool.Hint));
            var sizes = new StackPanel { Orientation = Orientation.Horizontal, Spacing = WorkspaceSpacing.Related };
            foreach (var field in tool.Fields)
                boxes[field.Key] = new TextBox { Header = field.Label, Text = field.Default, MinWidth = 180 };
            foreach (var box in boxes.Values) sizes.Children.Add(box);
            if (boxes.Count > 0) panel.Children.Add(sizes);
            foreach (var output in tool.Outputs)
            {
                var choices = draft.Items.Select(item => new WorkItemChoice(item, MeasurementTemplate.Find(item.Template).Unit))
                    .Where(item => item.Unit == output.Unit).ToList();
                var box = new ComboBox
                {
                    Header = $"{output.Label} · work item in {output.Unit}" + (output.Required ? "" : " (optional)"),
                    ItemsSource = choices, DisplayMemberPath = nameof(WorkItemChoice.Label), MinWidth = 320, IsEnabled = editable,
                    PlaceholderText = choices.Count == 0 ? $"No work item in {output.Unit}" : "Choose a work item"
                };
                targets[output.Key] = box;
                panel.Children.Add(box);
            }
            rowName = AddText(panel, "Row description", "Drawing takeoff");
            var buttons = new List<Button>();
            if (tool != CadTools.Steel)
                buttons.Add(Action("Show quantity", () => { status.Text = Totals(Build()); return Task.CompletedTask; }));
            if (editable) buttons.Add(Action("Add to measurements", () => { Add(); return Task.CompletedTask; }, true));
            else panel.Children.Add(Label(draft.Approved ? "This revision is approved. Start the next revision to add takeoffs." : "This workbook is open read-only."));
            if (buttons.Count > 0) panel.Children.Add(Actions([.. buttons]));
        }

        // The rows the chosen tool makes from the selected shapes.
        IReadOnlyList<(CadToolLine Line, DrawingEvidence Evidence)> Build()
        {
            if (selected is null || image.Source is not BitmapImage bitmap) throw new ArgumentException("Load a drawing first.");
            if (scale <= 0) throw new ArgumentException("Confirm the drawing units before measuring.");
            var shapes = entities.SelectedItems.OfType<PathChoice>().OrderBy(item => item.Index)
                .Select(item => new CadToolShape(item.Path.Id, item.Path.Layer, item.Path.Points, item.Path.Closed)).ToArray();
            var values = boxes.ToDictionary(pair => pair.Key, pair => Number(pair.Key, pair.Value.Text));
            return CadTools.Measure(tool, shapes, values).Select(line =>
            {
                var dimension = line.Factors.Count + (line.Mode == "Length" ? 1 : line.Mode == "Area" ? 2 : 0);
                var unit = dimension == 0 ? "each" : dimension == 1 ? "m" : dimension == 2 ? "m²" : "m³";
                return (line, new DrawingEvidence(selected.Id, selected.Hash, 1, line.Mode, unit, scale, line.Points, line.Entity)
                {
                    ViewWidth = bitmap.PixelWidth, ViewHeight = bitmap.PixelHeight,
                    Factors = line.Factors.Count == 0 ? null : line.Factors
                });
            }).ToArray();
        }

        decimal Number(string key, string text)
        {
            var field = tool.Fields.First(item => item.Key == key);
            if (text.Trim().Length == 0 && field.Optional) return 0;
            return decimal.TryParse(text.Trim(), System.Globalization.NumberStyles.AllowDecimalPoint,
                System.Globalization.CultureInfo.InvariantCulture, out var value) && value > 0
                ? value : throw new ArgumentException($"Enter {field.Label} as a number greater than zero.");
        }

        string Totals(IReadOnlyList<(CadToolLine Line, DrawingEvidence Evidence)> rows) => string.Join(" · ", tool.Outputs
            .Select(output => (output, mine: rows.Where(row => row.Line.Output == output.Key).ToArray()))
            .Where(pair => pair.mine.Length > 0)
            .Select(pair => $"{pair.output.Label} {pair.mine.Sum(row => (row.Line.Deduct && pair.output.Key != "deduct" ? -1 : 1) * row.Evidence.Quantity()):0.##} {pair.output.Unit}"));

        void Add()
        {
            var latest = workbook.ReadDraft(path, owner.Id, estimate.Id);
            var chosen = targets.Where(pair => pair.Value.SelectedItem is WorkItemChoice)
                .ToDictionary(pair => pair.Key, pair => ((WorkItemChoice)pair.Value.SelectedItem).Item.Id);
            var missing = tool.Outputs.FirstOrDefault(output => output.Required && !chosen.ContainsKey(output.Key));
            if (missing is not null) throw new ArgumentException($"Choose a work item for {missing.Label}.");
            if (chosen.Count == 0) throw new ArgumentException("Choose at least one work item.");
            var name = rowName!.Text.Trim().Length == 0 ? "Drawing takeoff" : rowName.Text.Trim();
            var number = latest.Items.SelectMany(item => item.Rows).Select(row => MarkNumber(row.Description)).DefaultIfEmpty(0).Max();
            var added = new List<(string Item, MeasurementRow Row)>();
            var summary = "";

            if (tool == CadTools.Steel)
            {
                var count = Number("count", boxes["count"].Text);
                var length = Number("length", boxes["length"].Text) / 1000;
                var mass = Number("mass", boxes["mass"].Text);
                if (count != decimal.Truncate(count)) throw new ArgumentException("Enter a whole bar count.");
                var item = latest.Items.First(entry => entry.Id == chosen["steel"]);
                var culture = System.Globalization.CultureInfo.InvariantCulture;
                var total = count * length * mass;
                added.Add((item.Id, item.Template == "steel"
                    ? new(Guid.NewGuid().ToString("N"), $"{name} · {tool.Code}-{++number:000}", false, count.ToString(culture),
                        length.ToString(culture), mass.ToString(culture), "", "", "")
                    : new(Guid.NewGuid().ToString("N"), $"{name} · {tool.Code}-{++number:000}", false, "1", total.ToString(culture), "", "", "",
                        $"{count} bars × {length} m × {mass} kg/m")));
                summary = $"{total:0.##} kg";
            }
            else
            {
                var rows = Build().Where(row => chosen.ContainsKey(row.Line.Output)).ToArray();
                if (rows.Length == 0) throw new ArgumentException("These shapes give no quantity for the chosen work items.");
                // The same shape is not counted twice in one work item.
                foreach (var (line, evidence) in rows)
                {
                    var item = latest.Items.First(entry => entry.Id == chosen[line.Output]);
                    if (item.Rows.Any(row => row.Evidence is { } held && held.DrawingId == evidence.DrawingId
                        && held.Entity == evidence.Entity && row.Deduct == line.Deduct))
                        throw new ArgumentException($"{line.Source} is already measured in {item.Description}. Remove that row first.");
                    added.Add((item.Id, new(Guid.NewGuid().ToString("N"), $"{name} · {tool.Code}-{++number:000} · {line.Source}",
                        line.Deduct, "1", "", "", "", "", "") { Evidence = evidence }));
                }
                summary = Totals(rows);
            }

            var updated = latest with
            {
                Items = latest.Items.Select(item => item with { Rows = item.Rows.Concat(added.Where(row => row.Item == item.Id).Select(row => row.Row)).ToArray() }).ToArray()
            };
            var short1 = updated.Items.FirstOrDefault(item => added.Any(row => row.Item == item.Id && row.Row.Deduct)
                && MeasurementCalculator.Calculate(item).Net < 0);
            if (short1 is not null) throw new ArgumentException($"The deductions are more than the quantity in {short1.Description}. Measure the walls first.");
            workbook.SaveDraft(path, owner.Id, estimate.Id, updated);
            status.Text = $"Added {added.Count} rows · {summary}.";
            ReportStatus(status.Text);
            entities.SelectedItems.Clear();
        }

        static int MarkNumber(string description) => description.Split(" · ") is { Length: > 1 } parts
            && parts[1].Split('-') is [_, var digits] && int.TryParse(digits, out var value) ? value : 0;

        static double HitDistance(DrawingPath item, DrawingPoint point)
        {
            static double Distance(DrawingPoint a, DrawingPoint b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));
            var best = Distance(item.Points[0], point);
            for (var i = 1; i < item.Points.Count; i++)
            {
                var a = item.Points[i - 1];
                var b = item.Points[i];
                var (x, y) = (b.X - a.X, b.Y - a.Y);
                var length = x * x + y * y;
                if (length == 0) continue;
                var fraction = Math.Clamp(((point.X - a.X) * x + (point.Y - a.Y) * y) / length, 0, 1);
                best = Math.Min(best, Distance(new(a.X + fraction * x, a.Y + fraction * y), point));
            }
            return best;
        }
    }
}
