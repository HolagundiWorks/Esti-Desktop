using System.Globalization;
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
        public string Label => $"{Entry.Number} · r{Entry.Revision} · {Entry.Label}";
    }

    private sealed record WorkItemChoice(DraftItem Item, string Unit)
    {
        public string Label => $"{Item.Description} · {Unit}";
    }

    /// <summary>
    /// Drawing register and takeoff: import PDF or DXF drawings as numbered revisions, calibrate a PDF page against a
    /// known length (or confirm DXF units), trace lengths, areas and counts or select vector paths, and link the
    /// measured quantity to a work item as a measurement row that keeps its drawing evidence.
    /// </summary>
    private void ShowDrawings(Estimate estimate)
    {
        var path = projectPath!;
        var owner = project!;
        var editable = !readOnly;
        var page = Show("drawings", $"{estimate.Details.Name} · Drawings",
            [.. EstimateBreadcrumbs(), new("Measurements", () => ShowDraft(estimate))], "Drawings", estimateTabContext: estimate);

        // ---- State
        DrawingEntry? selected = null;
        byte[]? bytes = null;
        DxfTakeoff? dxf = null;
        var pageIndex = 0;
        var pageCount = 0;
        decimal scale = 0;
        decimal? knownMetres = null;
        IReadOnlyList<DrawingPoint>? calibrationPoints = null;
        var calibrating = false;
        var trace = new List<DrawingPoint>();
        IReadOnlyList<DrawingPath> displayPaths = [];
        var updating = false;
        var busy = false;
        const string AllLayers = "(all layers)";
        Func<DrawingEntry, Task> openDrawing = _ => Task.CompletedTask;

        // ---- Register
        var register = new ComboBox { Header = "Drawing", DisplayMemberPath = nameof(DrawingChoice.Label), MinWidth = 320 };
        AutomationProperties.SetName(register, "Drawing register");
        var info = Label("");
        var status = Label("Import or choose a drawing.");
        void RefreshRegister(string? id)
        {
            var items = workbook.ListDrawings(path).Select(entry => new DrawingChoice(entry)).ToArray();
            updating = true;
            register.ItemsSource = items;
            register.SelectedItem = items.FirstOrDefault(item => item.Entry.Id == id) ?? items.FirstOrDefault();
            updating = false;
        }
        page.Children.Add(register);
        if (editable)
        {
            var import = new StackPanel { Spacing = WorkspaceSpacing.Related };
            page.Children.Add(new Expander { Header = "Import a drawing", Content = import, HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch });
            var number = AddText(import, "Drawing number", "");
            var title = AddText(import, "Title", "");
            import.Children.Add(Label("Importing a number that already exists creates its next revision."));
            import.Children.Add(Action("Import PDF or DXF…", async () =>
            {
                if (string.IsNullOrWhiteSpace(number.Text) || string.IsNullOrWhiteSpace(title.Text))
                    throw new ArgumentException("Enter a drawing number and title.");
                var file = await PickOpen(".pdf", ".dxf");
                if (file is null) return;
                var (n, t) = (number.Text, title.Text);
                var entry = await Task.Run(() => workbook.AddDrawing(path, owner.Id, n, t, file));
                RefreshRegister(entry.Id);
                await openDrawing(entry);
                ReportStatus($"Imported {entry.Number} revision {entry.Revision}.");
            }));
        }

        // ---- Viewer
        var image = new Image { Stretch = Stretch.None, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        var overlay = new Canvas();
        var surface = new Grid { Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent), Children = { image, overlay } };
        var scroller = new ScrollViewer
        {
            Content = surface, ZoomMode = ZoomMode.Enabled, MinZoomFactor = 0.2f, MaxZoomFactor = 5f, Height = 520,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollMode = ScrollMode.Auto, VerticalScrollMode = ScrollMode.Auto,
            BorderBrush = (Brush)CarbonDesktop.Resources["CardStrokeColorDefaultBrush"], BorderThickness = new Thickness(1)
        };
        AutomationProperties.SetName(scroller, "Drawing viewer");

        var mode = new ComboBox { Header = "Takeoff", ItemsSource = new[] { "Length", "Area", "Count" }, SelectedIndex = 0 };
        var known = new TextBox { Header = "Known length (m)", PlaceholderText = "e.g. 5.000", MinWidth = 140 };
        var units = new ComboBox { Header = "DXF drawing units", ItemsSource = new[] { "mm", "cm", "m", "in", "ft" }, MinWidth = 140, Visibility = Visibility.Collapsed };
        var layers = new ComboBox { Header = "Layer", MinWidth = 160, Visibility = Visibility.Collapsed };
        var entities = new ListView { Header = "Vector paths (select one instead of tracing)", MaxHeight = 160, DisplayMemberPath = nameof(DrawingPath.Id) };
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = WorkspaceSpacing.Related };
        bar.Children.Add(mode);
        bar.Children.Add(known);
        bar.Children.Add(units);
        bar.Children.Add(layers);
        page.Children.Add(bar);

        var commands = new List<Button>
        {
            Action("Calibrate page", () =>
            {
                if (dxf is not null || bytes is null) throw new ArgumentException("Calibration applies to PDF pages. Confirm DXF units instead.");
                if (!decimal.TryParse(known.Text.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var metres) || metres <= 0)
                    throw new ArgumentException("Enter a positive known length in metres using a decimal point.");
                Clear();
                knownMetres = metres;
                scale = 0;
                calibrationPoints = null;
                calibrating = true;
                status.Text = "Click the two ends of the known distance.";
                return Task.CompletedTask;
            }),
            Action("Clear points", () => { Clear(); return Task.CompletedTask; }),
            Action("Zoom in", () => { scroller.ChangeView(null, null, Math.Min(5f, scroller.ZoomFactor * 1.25f)); return Task.CompletedTask; }),
            Action("Zoom out", () => { scroller.ChangeView(null, null, Math.Max(0.2f, scroller.ZoomFactor * 0.8f)); return Task.CompletedTask; }),
            Action("Previous page", () => Turn(-1)),
            Action("Next page", () => Turn(1))
        };
        page.Children.Add(Actions([.. commands]));
        page.Children.Add(info);
        page.Children.Add(scroller);
        page.Children.Add(entities);
        page.Children.Add(status);

        // ---- Preview and link
        page.Children.Add(SectionHeading("Quantity"));
        var draft = workbook.ReadDraft(path, owner.Id, estimate.Id);
        var choices = draft.Items.Select(item => new WorkItemChoice(item, MeasurementTemplate.Find(item.Template).Unit)).ToArray();
        var target = new ComboBox { Header = "Link to work item", ItemsSource = choices, DisplayMemberPath = nameof(WorkItemChoice.Label),
            MinWidth = 320, IsEnabled = editable && !draft.Approved };
        var rowName = AddText(page, "Row description", "Drawing takeoff");
        var commandRow = new List<Button>
        {
            Action("Preview quantity", () =>
            {
                var evidence = Evidence();
                status.Text = $"{evidence.Quantity():G29} {evidence.Unit}";
                return Task.CompletedTask;
            })
        };
        if (editable && !draft.Approved)
        {
            page.Children.Add(target);
            commandRow.Add(Action("Link to work item", () =>
            {
                var evidence = Evidence();
                if (target.SelectedItem is not WorkItemChoice choice) throw new ArgumentException("Choose a work item to link.");
                if (evidence.Unit != choice.Unit)
                    throw new ArgumentException($"{evidence.Mode} takeoff measures {evidence.Unit}; choose a work item measured in {evidence.Unit}.");
                var quantity = evidence.Quantity();
                var latest = workbook.ReadDraft(path, owner.Id, estimate.Id);
                var row = new MeasurementRow(Guid.NewGuid().ToString("N"), rowName.Text.Trim().Length == 0 ? "Drawing takeoff" : rowName.Text.Trim(),
                    false, "1", "", "", "", "", "") { Evidence = evidence };
                workbook.SaveDraft(path, owner.Id, estimate.Id, latest with
                {
                    Items = latest.Items.Select(item => item.Id == choice.Item.Id ? item with { Rows = item.Rows.Append(row).ToArray() } : item).ToArray()
                });
                status.Text = $"Linked {quantity:G29} {evidence.Unit} to {choice.Item.Description}.";
                ReportStatus(status.Text);
                Clear();
                return Task.CompletedTask;
            }, true));
        }
        else page.Children.Add(Label(draft.Approved ? "This revision is approved. Start the next revision to link takeoffs." : "This workbook is open read-only."));
        page.Children.Add(Actions([.. commandRow]));

        // ---- Behaviour
        register.SelectionChanged += async (_, _) =>
        {
            if (!updating && register.SelectedItem is DrawingChoice choice) await Guard(() => Open(choice.Entry));
        };
        mode.SelectionChanged += (_, _) => Clear();
        units.SelectionChanged += (_, _) =>
        {
            if (dxf is null || units.SelectedItem is not string unit) return;
            scale = MeasurementCalculator.ConvertQuantity(1, unit, "m");
            status.Text = $"DXF unit confirmed · {unit}";
        };
        layers.SelectionChanged += async (_, _) =>
        {
            if (updating || dxf is not { } model || layers.SelectedItem is not string layer) return;
            await Guard(() => RenderDxf(model, layer == AllLayers ? null : layer));
        };
        entities.SelectionChanged += (_, _) =>
        {
            if (entities.SelectedIndex >= 0) { trace.Clear(); calibrating = false; }
            Redraw();
        };
        surface.PointerPressed += (_, args) => OnPointer(args);
        openDrawing = Open;
        RefreshRegister(null);
        if (register.SelectedItem is DrawingChoice first) _ = Guard(() => Open(first.Entry));

        async Task Guard(Func<Task> action)
        {
            if (busy) return;
            busy = true;
            try { await action(); }
            catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException or InvalidOperationException
                or System.Data.Common.DbException or UnauthorizedAccessException or OverflowException or NotSupportedException
                or PDFtoImage.Exceptions.PdfException)
            { status.Text = error.Message; }
            finally { busy = false; }
        }

        async Task Open(DrawingEntry entry)
        {
            selected = entry;
            bytes = null;
            dxf = null;
            pageIndex = 0;
            Reset();
            image.Source = null;
            var data = await Task.Run(() => workbook.ReadDrawing(path, entry.Id));
            bytes = data;
            if (System.IO.Path.GetExtension(entry.FileName).Equals(".dxf", StringComparison.OrdinalIgnoreCase))
            {
                var model = await Task.Run(() => DxfTakeoff.Read(data));
                dxf = model;
                pageCount = 1;
                updating = true;
                layers.ItemsSource = new[] { AllLayers }.Concat(model.Paths.Select(item => item.Layer).Distinct().Order()).ToArray();
                layers.SelectedIndex = 0;
                units.SelectedIndex = -1;
                updating = false;
                layers.Visibility = units.Visibility = Visibility.Visible;
                await RenderDxf(model, null);
            }
            else
            {
                layers.Visibility = units.Visibility = Visibility.Collapsed;
                await RenderPdf(data);
            }
            var newer = workbook.ListDrawings(path).Any(other => string.Equals(other.Number, entry.Number, StringComparison.OrdinalIgnoreCase)
                && other.Revision > entry.Revision);
            info.Text = (newer ? "Superseded revision · " : "") + (dxf is { } cad ? $"DXF unit hint {cad.UnitHint} · {cad.Skipped} unsupported entities" : $"Page {pageIndex + 1}/{pageCount}");
            status.Text = dxf is null ? "Calibrate the page against a known length before measuring." : "Confirm the DXF units before measuring.";
        }

        async Task RenderPdf(byte[] data)
        {
            var current = pageIndex;
            var rendered = await Task.Run(() => DrawingRenderer.RenderPdf(data, current));
            pageCount = rendered.PageCount;
            displayPaths = rendered.Paths;
            entities.ItemsSource = displayPaths;
            await ShowPicture(rendered);
        }

        async Task RenderDxf(DxfTakeoff model, string? layer)
        {
            var resources = Microsoft.UI.Xaml.Application.Current.Resources;
            var theme = (ResourceDictionary)CarbonDesktop.ThemeDictionaries[ShellRoot.ActualTheme == ElementTheme.Dark ? "Default" : "Light"];
            SKColor Color(string key) { var c = ((SolidColorBrush)theme[key]).Color; return new SKColor(c.R, c.G, c.B, c.A); }
            var (background, foreground) = (Color("EstiLayer"), Color("EstiText"));
            var rendered = await Task.Run(() => DrawingRenderer.RenderDxf(model, layer, background, foreground));
            trace.Clear();
            displayPaths = rendered.Paths;
            // Measure on the drawing's own coordinates; the overlay uses the projected copies by index.
            entities.ItemsSource = layer is null ? model.Paths : model.Paths.Where(item => item.Layer == layer).ToArray();
            await ShowPicture(rendered);
        }

        async Task ShowPicture(RenderedDrawing rendered)
        {
            using var stream = new InMemoryRandomAccessStream();
            await stream.WriteAsync(rendered.Png.AsBuffer());
            stream.Seek(0);
            var bitmap = new BitmapImage();
            await bitmap.SetSourceAsync(stream);
            image.Source = bitmap;
            surface.Width = rendered.Width;
            surface.Height = rendered.Height;
            overlay.Width = rendered.Width;
            overlay.Height = rendered.Height;
            Redraw();
        }

        Task Turn(int delta)
        {
            if (dxf is not null || bytes is not { } data || pageIndex + delta < 0 || pageIndex + delta >= pageCount) return Task.CompletedTask;
            return Guard(async () =>
            {
                pageIndex += delta;
                Reset();
                await RenderPdf(data);
                info.Text = $"Page {pageIndex + 1}/{pageCount}";
                status.Text = displayPaths.Count == 0 ? "Calibrate this page and trace on the image." : "Calibrate this page, then trace or select a vector path.";
            });
        }

        void Reset()
        {
            trace.Clear();
            calibrationPoints = null;
            knownMetres = null;
            scale = 0;
            calibrating = false;
            displayPaths = [];
            entities.ItemsSource = null;
            overlay.Children.Clear();
        }

        void Clear()
        {
            trace.Clear();
            entities.SelectedIndex = -1;
            calibrating = false;
            Redraw();
        }

        void OnPointer(PointerRoutedEventArgs args)
        {
            if (image.Source is null) return;
            var position = args.GetCurrentPoint(overlay).Position;
            var point = new DrawingPoint(position.X, position.Y);
            if (dxf is not null)
            {
                if (displayPaths.Count == 0) return;
                var closest = displayPaths.Select((item, index) => (index, distance: HitDistance(item, point))).MinBy(candidate => candidate.distance);
                if (closest.distance <= 12 / Math.Max(0.2, scroller.ZoomFactor)) entities.SelectedIndex = closest.index;
                return;
            }
            if (trace.Count >= 10000) return;
            entities.SelectedIndex = -1;
            trace.Add(point);
            if (calibrating && trace.Count == 2)
            {
                try
                {
                    scale = DrawingEvidence.Calibrate(trace[0], trace[1], knownMetres!.Value);
                    calibrationPoints = trace.ToArray();
                    status.Text = "Page calibrated. Select a vector path or trace points.";
                }
                catch (ArgumentException error) { status.Text = error.Message; }
                calibrating = false;
                trace.Clear();
            }
            Redraw();
        }

        void Redraw()
        {
            overlay.Children.Clear();
            if (calibrationPoints is not null) Draw(calibrationPoints, "SystemFillColorCriticalBrush");
            var points = entities.SelectedIndex >= 0 && entities.SelectedIndex < displayPaths.Count ? displayPaths[entities.SelectedIndex].Points : trace;
            Draw(points, "AccentFillColorDefaultBrush");

            void Draw(IEnumerable<DrawingPoint> source, string brushKey)
            {
                var brush = (Brush)Microsoft.UI.Xaml.Application.Current.Resources[brushKey];
                var line = new Polyline { StrokeThickness = 2, Stroke = brush };
                foreach (var point in source)
                {
                    line.Points.Add(new Windows.Foundation.Point(point.X, point.Y));
                    var mark = new Ellipse { Width = 6, Height = 6, Fill = brush };
                    Canvas.SetLeft(mark, point.X - 3);
                    Canvas.SetTop(mark, point.Y - 3);
                    overlay.Children.Add(mark);
                }
                overlay.Children.Add(line);
            }
        }

        DrawingEvidence Evidence()
        {
            if (selected is null || image.Source is not BitmapImage bitmap) throw new ArgumentException("Open a drawing first.");
            if (scale <= 0) throw new ArgumentException("Confirm DXF units or calibrate this PDF page before measuring.");
            var kind = (string)mode.SelectedItem;
            var vector = entities.SelectedItem as DrawingPath;
            if (kind == "Area" && vector is { Closed: false }) throw new ArgumentException("Select a closed vector path for area.");
            var points = vector?.Points ?? trace.ToArray();
            if (kind == "Count" && vector is not null) points = [vector.Points[0]];
            return new(selected.Id, selected.Hash, pageIndex + 1, kind, kind switch { "Length" => "m", "Area" => "m²", _ => "each" },
                scale, points, vector?.Id ?? "", calibrationPoints, knownMetres)
            { ViewWidth = bitmap.PixelWidth, ViewHeight = bitmap.PixelHeight };
        }

        static double HitDistance(DrawingPath item, DrawingPoint point)
        {
            static double Distance(DrawingPoint a, DrawingPoint b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));
            var best = Distance(item.Points[0], point);
            for (var i = 1; i < item.Points.Count; i++)
            {
                var a = item.Points[i - 1];
                var b = item.Points[i];
                var x = b.X - a.X;
                var y = b.Y - a.Y;
                var length = x * x + y * y;
                if (length == 0) continue;
                var fraction = Math.Clamp(((point.X - a.X) * x + (point.Y - a.Y) * y) / length, 0, 1);
                best = Math.Min(best, Distance(new(a.X + fraction * x, a.Y + fraction * y), point));
            }
            return best;
        }
    }
}
