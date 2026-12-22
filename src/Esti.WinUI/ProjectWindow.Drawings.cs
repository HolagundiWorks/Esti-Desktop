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
        var mode = new ComboBox { Header = "Measure", ItemsSource = new[] { "Length", "Area", "Count" }, SelectedIndex = 0, MinWidth = 140 };
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = WorkspaceSpacing.Related };
        foreach (var box in new[] { register, units, layers, mode }) bar.Children.Add(box);
        page.Children.Add(bar);

        var image = new Image { Stretch = Stretch.None, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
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

        page.Children.Add(SectionHeading("Quantity"));
        var choices = draft.Items.Select(item => new WorkItemChoice(item, MeasurementTemplate.Find(item.Template).Unit)).ToArray();
        var target = new ComboBox { Header = "Add to work item", ItemsSource = choices, DisplayMemberPath = nameof(WorkItemChoice.Label),
            MinWidth = 320, IsEnabled = editable };
        page.Children.Add(target);
        var rowName = AddText(page, "Row description", "Drawing takeoff");
        var add = Action("Add to measurements", () =>
        {
            var takeoff = Evidence();
            if (target.SelectedItem is not WorkItemChoice choice) throw new ArgumentException("Choose a work item.");
            var unit = takeoff[0].Evidence.Unit;
            if (unit != choice.Unit)
                throw new ArgumentException($"{takeoff[0].Evidence.Mode} is measured in {unit}; choose a work item measured in {unit}.");
            var name = rowName.Text.Trim().Length == 0 ? "Drawing takeoff" : rowName.Text.Trim();
            var latest = workbook.ReadDraft(path, owner.Id, estimate.Id);
            var rows = takeoff.Select(item => new MeasurementRow(Guid.NewGuid().ToString("N"),
                $"{name} · {item.Source}", false, "1", "", "", "", "", "") { Evidence = item.Evidence }).ToArray();
            workbook.SaveDraft(path, owner.Id, estimate.Id, latest with
            {
                Items = latest.Items.Select(item => item.Id == choice.Item.Id ? item with { Rows = item.Rows.Concat(rows).ToArray() } : item).ToArray()
            });
            status.Text = $"Added {takeoff.Sum(item => item.Evidence.Quantity()):0.##} {unit} to {choice.Item.Description}.";
            ReportStatus(status.Text);
            entities.SelectedItems.Clear();
            return Task.CompletedTask;
        }, true);
        var preview = Action("Show quantity", () =>
        {
            var takeoff = Evidence();
            status.Text = $"{takeoff.Sum(item => item.Evidence.Quantity()):0.##} {takeoff[0].Evidence.Unit}";
            return Task.CompletedTask;
        });
        if (editable) page.Children.Add(Actions(preview, add));
        else
        {
            page.Children.Add(Label(draft.Approved ? "This revision is approved. Start the next revision to add takeoffs." : "This workbook is open read-only."));
            page.Children.Add(Actions(preview));
        }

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

        // One measurement for each shape's length or area; one for the whole selection's count.
        IReadOnlyList<(DrawingEvidence Evidence, string Source)> Evidence()
        {
            if (selected is null || image.Source is not BitmapImage bitmap) throw new ArgumentException("Load a drawing first.");
            if (scale <= 0) throw new ArgumentException("Confirm the drawing units before measuring.");
            var shapes = entities.SelectedItems.OfType<PathChoice>().OrderBy(item => item.Index).Select(item => item.Path).ToArray();
            if (shapes.Length == 0) throw new ArgumentException("Select one or more shapes.");
            var kind = (string)mode.SelectedItem;
            if (kind == "Area" && shapes.Any(item => !item.Closed)) throw new ArgumentException("Area needs closed shapes only.");
            DrawingEvidence Make(string unit, IReadOnlyList<DrawingPoint> points, string entity) =>
                new(selected.Id, selected.Hash, 1, kind, unit, scale, points, entity) { ViewWidth = bitmap.PixelWidth, ViewHeight = bitmap.PixelHeight };
            if (kind == "Count")
                return [(Make("each", shapes.Select(item => item.Points[0]).ToArray(), shapes[0].Id), shapes[0].Layer)];
            return shapes.Select(item => (Make(kind == "Length" ? "m" : "m²", item.Points, item.Id), $"{item.Layer} {item.Id}")).ToArray();
        }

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
