using System.Globalization;
using System.Text.Json;
using Esti.Application;
using Esti.Domain;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.System;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private sealed record MapperChoice(string Id, string Label);

    private const double MapperNodeWidth = 250, MapperHeaderHeight = 32, MapperPortSize = 24, MapperColumn = 290;

    private static string MapperTitle(MapperKind kind) => kind switch
    {
        MapperKind.Number => "Number", MapperKind.Measured => "Measured item", MapperKind.Add => "Add",
        MapperKind.Subtract => "Subtract", MapperKind.Multiply => "Multiply", MapperKind.Divide => "Divide",
        MapperKind.Waste => "Waste %", _ => "Item quantity"
    };

    private static double MapperNodeHeight(MapperKind kind) => kind switch
    {
        MapperKind.Number => 150, MapperKind.Measured or MapperKind.Waste => 122,
        MapperKind.Output => 150, _ => 96
    };

    // Ports sit at fixed heights so that wires can be drawn without waiting for layout.
    private static Point MapperInput(MapperNode node, int port) =>
        new(node.X, node.Y + MapperHeaderHeight + (QuantityMapper.Ports(node.Kind) == 2 ? 16 + port * 32 : 32));

    private static Point MapperOutput(MapperNode node) => new(node.X + MapperNodeWidth, node.Y + MapperHeaderHeight + 32);

    /// <summary>
    /// The quantity mapper: numbers and measured items wired through maths nodes into the estimate's items. It follows the
    /// specifications, whose items wait on the canvas as outputs.
    /// </summary>
    private void ShowMapper(Estimate? estimate = null)
    {
        if (projectPath is null || project is null) return;
        var path = projectPath;
        var owner = project;
        var estimates = workbook.OpenReadOnly(path).Estimates.ToArray();
        estimate ??= estimates.LastOrDefault();
        var page = Show("mapper", "Quantity mapper", ProjectBreadcrumbs());
        if (estimate is null)
        {
            page.Children.Add(EmptyState("documentation", "No estimate to fill yet."));
            var frozen = owner.Details.Profile.SpecificationsFrozenAt is not null;
            page.Children.Add(Label(frozen ? "Create an estimate from the frozen specifications. Its items are then ready to wire."
                : "Select and freeze the specifications first."));
            page.Children.Add(Actions(frozen
                ? Action("Create estimate", () => { EditEstimate(null, EstimateStart.FrozenSpecifications); return Task.CompletedTask; }, true)
                : Action("Specifications", () => { ShowSpecifications(); return Task.CompletedTask; }, true)));
            return;
        }

        var draft = workbook.ReadDraft(path, owner.Id, estimate.Id);
        var state = workbook.ReadMapper(path, owner.Id, estimate.Id);
        var editable = !readOnly && !draft.Approved;
        var items = draft.Items;
        var graph = state.Graph;
        var stored = JsonSerializer.Serialize(graph);
        // A new canvas starts with one output for each item, so only the calculation is left to wire.
        if (graph.Nodes.Count == 0 && editable)
        {
            graph = graph with { Nodes = OutputsFor(items, graph).ToArray() };
            stored = JsonSerializer.Serialize(graph);
        }
        var undo = new Stack<MapperGraph>();
        var redo = new Stack<MapperGraph>();
        string? selected = null, pending = null;

        var choose = new ComboBox
        {
            Header = "Estimate", MinWidth = 420, DisplayMemberPath = nameof(MapperChoice.Label),
            ItemsSource = estimates.Select(item => new MapperChoice(item.Id, item.Details.Name)).ToArray()
        };
        choose.SelectedItem = ((MapperChoice[])choose.ItemsSource).First(choice => choice.Id == estimate.Id);
        choose.SelectionChanged += async (_, _) =>
        {
            if (choose.SelectedItem is not MapperChoice choice || choice.Id == estimate.Id) return;
            if (await CanLeave()) ShowMapper(estimates.First(item => item.Id == choice.Id));
            else choose.SelectedItem = ((MapperChoice[])choose.ItemsSource).First(item => item.Id == estimate.Id);
        };
        page.Children.Add(choose);
        page.Children.Add(Label(editable
            ? "Drag from a node's right-hand dot to another node's left-hand dot, or select one and then the other. "
                + "Select a connected left-hand dot to remove its wires. Arrow keys move the selected node; Delete removes it."
            : draft.Approved ? "This revision is approved. Start the next revision to change the mapper." : "This project is open read-only."));

        var canvas = new Canvas { Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
        var scroller = new ScrollViewer
        {
            Content = canvas, Height = 480, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollMode = ScrollMode.Auto,
            ZoomMode = ZoomMode.Enabled, MinZoomFactor = 0.4f, MaxZoomFactor = 1.5f
        };
        AutomationProperties.SetName(scroller, "Mapper canvas");

        var values = new Dictionary<string, TextBlock>();
        var wireLayer = new Canvas();
        var preview = new Line { StrokeThickness = 2, Visibility = Visibility.Collapsed };

        if (editable)
        {
            var add = new DropDownButton { Content = "Add node" };
            var menu = new MenuFlyout();
            foreach (var kind in Enum.GetValues<MapperKind>())
            {
                var entry = new MenuFlyoutItem { Text = MapperTitle(kind) };
                entry.Click += (_, _) => AddNode(kind);
                menu.Items.Add(entry);
            }
            add.Flyout = menu;
            var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = WorkspaceSpacing.Related };
            bar.Children.Add(add);
            bar.Children.Add(Plain("Add missing items", () =>
            {
                var more = OutputsFor(items, graph).ToArray();
                if (more.Length == 0) ReportStatus("Every item already has a node.");
                else Change(graph with { Nodes = graph.Nodes.Concat(more).ToArray() });
            }));
            bar.Children.Add(Plain("Delete node", DeleteSelected));
            bar.Children.Add(Plain("Undo", () => Step(undo, redo)));
            bar.Children.Add(Plain("Redo", () => Step(redo, undo)));
            page.Children.Add(bar);
        }
        page.Children.Add(scroller);
        Draw();

        if (!editable) return;
        hasPendingEdit = () => JsonSerializer.Serialize(graph) != stored;
        SaveEditor = () =>
        {
            var saved = workbook.SaveMapper(path, owner.Id, estimate.Id, graph, state.Version, draft.Version);
            DraftHistory(estimate.Id).Sync(saved.Version);
            hasPendingEdit = null;
            ShowMapper(estimate);
            var broken = QuantityMapper.Evaluate(graph, saved.Items)
                .Count(entry => entry.Value.Value is null && graph.Wires.Any(wire => wire.To == entry.Key));
            ReportStatus(broken == 0 ? "Mapper saved and quantities written to the estimate."
                : $"Mapper saved. {broken} node(s) need attention.");
            return Task.CompletedTask;
        };
        SetFormActions(
            Action("Open measurements", async () => { if (await CanLeave()) ShowDraft(estimate); }),
            Action("Save mapper", SaveEditor, true));

        Button Plain(string text, System.Action run)
        {
            var button = CreateCommandButton(text, false);
            button.Click += (_, _) => run();
            return button;
        }

        static IEnumerable<MapperNode> OutputsFor(IReadOnlyList<DraftItem> items, MapperGraph graph)
        {
            var have = graph.Nodes.Where(node => node.Kind == MapperKind.Output).Select(node => node.ItemId).ToHashSet();
            var top = graph.Nodes.Where(node => node.Kind == MapperKind.Output).Select(node => node.Y + MapperNodeHeight(node.Kind) + 16)
                .DefaultIfEmpty(16).Max();
            return items.Where(item => !have.Contains(item.Id) && item.Link is null).Take(QuantityMapper.MaximumNodes - graph.Nodes.Count)
                .Select((item, index) => new MapperNode(Guid.NewGuid().ToString("N"), MapperKind.Output,
                    16 + 2 * MapperColumn, top + index * (MapperNodeHeight(MapperKind.Output) + 16), ItemId: item.Id));
        }

        void Change(MapperGraph next, bool redraw = true)
        {
            undo.Push(graph);
            redo.Clear();
            graph = next;
            if (redraw) Draw();
            else Refresh();
        }

        void Step(Stack<MapperGraph> from, Stack<MapperGraph> to)
        {
            if (from.Count == 0) { ReportStatus("Nothing more to undo or redo."); return; }
            to.Push(graph);
            graph = from.Pop();
            Draw();
        }

        void AddNode(MapperKind kind)
        {
            if (graph.Nodes.Count >= QuantityMapper.MaximumNodes) { ReportStatus("The mapper is full."); return; }
            var column = kind switch { MapperKind.Number or MapperKind.Measured => 0, MapperKind.Output => 2, _ => 1 };
            var x = scroller.HorizontalOffset / scroller.ZoomFactor + 16 + column * MapperColumn;
            var y = scroller.VerticalOffset / scroller.ZoomFactor + 16;
            while (graph.Nodes.Any(node => Math.Abs(node.X - x) < MapperNodeWidth && Math.Abs(node.Y - y) < MapperNodeHeight(node.Kind))) y += 40;
            var added = new MapperNode(Guid.NewGuid().ToString("N"), kind, x, y, kind == MapperKind.Number ? "m" : "",
                kind == MapperKind.Waste ? 5 : 0);
            selected = added.Id;
            Change(graph with { Nodes = graph.Nodes.Append(added).ToArray() });
        }

        void DeleteSelected()
        {
            if (selected is null) { ReportStatus("Select a node first."); return; }
            var id = selected;
            selected = null;
            Change(graph with
            {
                Nodes = graph.Nodes.Where(node => node.Id != id).ToArray(),
                Wires = graph.Wires.Where(wire => wire.From != id && wire.To != id).ToArray()
            });
        }

        void Replace(MapperNode node, bool redraw = false) =>
            Change(graph with { Nodes = graph.Nodes.Select(old => old.Id == node.Id ? node : old).ToArray() }, redraw);

        void Wire(string from, string to, int port)
        {
            try { Change(QuantityMapper.Connect(graph, from, to, port)); ReportStatus("Connected."); }
            catch (ArgumentException problem) { ReportStatus(problem.Message); }
        }

        static Brush Theme(string key) => (Brush)Microsoft.UI.Xaml.Application.Current.Resources[key];

        void Draw()
        {
            pending = null;
            canvas.Children.Clear();
            values.Clear();
            preview.Stroke = Theme("AccentFillColorDefaultBrush");
            preview.Visibility = Visibility.Collapsed;
            canvas.Children.Add(wireLayer);
            canvas.Children.Add(preview);
            foreach (var node in graph.Nodes) canvas.Children.Add(NodeView(node));
            foreach (var node in graph.Nodes) AddPorts(node);
            Resize();
            Refresh();
        }

        void Resize()
        {
            canvas.Width = graph.Nodes.Select(node => node.X + MapperNodeWidth).DefaultIfEmpty(0).Max() + 320;
            canvas.Height = graph.Nodes.Select(node => node.Y + MapperNodeHeight(node.Kind)).DefaultIfEmpty(0).Max() + 240;
        }

        void Refresh()
        {
            var results = QuantityMapper.Evaluate(graph, items);
            foreach (var (id, block) in values)
            {
                var result = results[id];
                block.Text = result.Value is { } value
                    ? "= " + value.ToString("0.###", CultureInfo.CurrentCulture) + (result.Unit.Length > 0 ? " " + result.Unit : "")
                    : result.Error;
                ToolTipService.SetToolTip(block, block.Text);
            }
            DrawWires();
        }

        void DrawWires()
        {
            wireLayer.Children.Clear();
            var nodes = graph.Nodes.ToDictionary(node => node.Id);
            foreach (var wire in graph.Wires)
            {
                if (!nodes.TryGetValue(wire.From, out var from) || !nodes.TryGetValue(wire.To, out var to)) continue;
                var start = MapperOutput(from);
                var end = MapperInput(to, wire.Port);
                var bend = Math.Max(48, Math.Abs(end.X - start.X) / 2);
                var figure = new PathFigure { StartPoint = start };
                figure.Segments.Add(new BezierSegment
                {
                    Point1 = new(start.X + bend, start.Y), Point2 = new(end.X - bend, end.Y), Point3 = end
                });
                var geometry = new PathGeometry();
                geometry.Figures.Add(figure);
                wireLayer.Children.Add(new Microsoft.UI.Xaml.Shapes.Path
                {
                    Data = geometry, StrokeThickness = 2, Stroke = Theme("AccentFillColorDefaultBrush")
                });
            }
        }

        FrameworkElement NodeView(MapperNode node)
        {
            var heading = new TextBlock
            {
                Text = MapperTitle(node.Kind), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 12, 0),
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
            };
            var header = new ContentControl
            {
                Content = heading, Height = MapperHeaderHeight, IsTabStop = true, UseSystemFocusVisuals = true,
                HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Center,
                ManipulationMode = editable ? ManipulationModes.TranslateX | ManipulationModes.TranslateY : ManipulationModes.System
            };
            AutomationProperties.SetName(header, $"{MapperTitle(node.Kind)} node");
            var body = new StackPanel { Margin = new Thickness(24, 4, 24, 8), Spacing = 4 };
            var content = new StackPanel();
            // A transparent background makes the whole header strip draggable.
            var grip = new Grid { Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
            grip.Children.Add(header);
            content.Children.Add(grip);
            content.Children.Add(body);
            var frame = new Border
            {
                Width = MapperNodeWidth, Height = MapperNodeHeight(node.Kind), Child = content, BorderThickness = new Thickness(node.Id == selected ? 2 : 1),
                Background = Theme("CardBackgroundFillColorDefaultBrush"),
                BorderBrush = Theme(node.Id == selected ? "AccentFillColorDefaultBrush" : "CardStrokeColorDefaultBrush")
            };
            Canvas.SetLeft(frame, node.X);
            Canvas.SetTop(frame, node.Y);
            Editors(node, body);
            var value = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis };
            values[node.Id] = value;
            body.Children.Add(value);

            header.Tapped += (_, _) => { header.Focus(FocusState.Pointer); Select(node.Id, frame); };
            header.GotFocus += (_, _) => Select(node.Id, frame);
            if (!editable) return frame;
            MapperGraph? before = null;
            header.ManipulationStarted += (_, _) => { before = graph; Select(node.Id, frame); };
            header.ManipulationDelta += (_, args) =>
            {
                var moved = graph.Nodes.First(item => item.Id == node.Id);
                Move(moved.X + args.Delta.Translation.X / scroller.ZoomFactor, moved.Y + args.Delta.Translation.Y / scroller.ZoomFactor);
                args.Handled = true;
            };
            header.ManipulationCompleted += (_, _) =>
            {
                if (before is not null) { undo.Push(before); redo.Clear(); }
                Draw();
            };
            header.KeyDown += (_, args) =>
            {
                var (dx, dy) = args.Key switch
                {
                    VirtualKey.Left => (-16, 0), VirtualKey.Right => (16, 0), VirtualKey.Up => (0, -16), VirtualKey.Down => (0, 16),
                    _ => (0, 0)
                };
                if (args.Key == VirtualKey.Delete) { selected = node.Id; DeleteSelected(); args.Handled = true; return; }
                if (dx == 0 && dy == 0) return;
                var moved = graph.Nodes.First(item => item.Id == node.Id);
                undo.Push(graph);
                redo.Clear();
                Move(moved.X + dx, moved.Y + dy);
                args.Handled = true;
            };
            return frame;

            void Move(double x, double y)
            {
                var moved = graph.Nodes.First(item => item.Id == node.Id) with { X = Math.Max(0, x), Y = Math.Max(0, y) };
                graph = graph with { Nodes = graph.Nodes.Select(item => item.Id == node.Id ? moved : item).ToArray() };
                Canvas.SetLeft(frame, moved.X);
                Canvas.SetTop(frame, moved.Y);
                foreach (var port in canvas.Children.OfType<Button>().Where(port => port.Tag is (string id, int) && id == node.Id))
                    PlacePort(port, moved, ((ValueTuple<string, int>)port.Tag).Item2);
                Resize();
                DrawWires();
            }
        }

        void Select(string id, Border frame)
        {
            selected = id;
            foreach (var other in canvas.Children.OfType<Border>())
            {
                other.BorderThickness = new Thickness(1);
                other.BorderBrush = Theme("CardStrokeColorDefaultBrush");
            }
            frame.BorderThickness = new Thickness(2);
            frame.BorderBrush = Theme("AccentFillColorDefaultBrush");
        }

        void Editors(MapperNode node, Panel body)
        {
            MapperNode Now() => graph.Nodes.First(item => item.Id == node.Id);
            if (node.Kind is MapperKind.Number or MapperKind.Waste)
            {
                var box = new TextBox
                {
                    Text = node.Value.ToString(CultureInfo.CurrentCulture), IsReadOnly = !editable,
                    PlaceholderText = node.Kind == MapperKind.Waste ? "Per cent" : "Value"
                };
                AutomationProperties.SetName(box, node.Kind == MapperKind.Waste ? "Waste per cent" : "Number value");
                box.LostFocus += (_, _) => Commit();
                box.KeyDown += (_, args) => { if (args.Key == VirtualKey.Enter) { Commit(); args.Handled = true; } };
                body.Children.Add(box);

                void Commit()
                {
                    if (!graph.Nodes.Any(item => item.Id == node.Id)) return;
                    if (!decimal.TryParse(box.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out var typed) || typed < 0)
                    {
                        ReportStatus("Enter a number that is not negative.");
                        box.Text = Now().Value.ToString(CultureInfo.CurrentCulture);
                    }
                    else if (typed != Now().Value) Replace(Now() with { Value = typed });
                }
            }
            if (node.Kind == MapperKind.Number)
            {
                var units = new ComboBox
                {
                    ItemsSource = QuantityMapper.Units.Select(unit => unit.Length == 0 ? "No unit" : unit).ToArray(),
                    SelectedIndex = QuantityMapper.Units.ToList().IndexOf(node.Unit), IsEnabled = editable,
                    HorizontalAlignment = HorizontalAlignment.Stretch
                };
                AutomationProperties.SetName(units, "Unit");
                units.SelectionChanged += (_, _) => Replace(Now() with { Unit = QuantityMapper.Units[units.SelectedIndex] });
                body.Children.Add(units);
            }
            if (node.Kind is MapperKind.Measured or MapperKind.Output)
            {
                var choices = items.Where(item => node.Kind == MapperKind.Measured || item.Link is null)
                    .Select(item => new MapperChoice(item.Id,
                        $"{item.Description.ReplaceLineEndings(" ")} · {MeasurementTemplate.Find(item.Template).Unit}")).ToArray();
                var pick = new ComboBox
                {
                    ItemsSource = choices, DisplayMemberPath = nameof(MapperChoice.Label), PlaceholderText = "Choose an item",
                    SelectedItem = choices.FirstOrDefault(choice => choice.Id == node.ItemId), IsEnabled = editable,
                    HorizontalAlignment = HorizontalAlignment.Stretch
                };
                AutomationProperties.SetName(pick, MapperTitle(node.Kind));
                pick.SelectionChanged += (_, _) =>
                {
                    if (pick.SelectedItem is MapperChoice choice) Replace(Now() with { ItemId = choice.Id });
                };
                body.Children.Add(pick);
                if (node.Kind == MapperKind.Output)
                {
                    var unit = items.FirstOrDefault(item => item.Id == node.ItemId) is { } item
                        ? MeasurementTemplate.Find(item.Template).Unit : null;
                    body.Children.Add(new TextBlock { Text = unit is null ? "" : $"Needs {unit}" });
                }
            }
            if (node.Kind == MapperKind.Subtract) body.Children.Add(new TextBlock { Text = "Top minus bottom" });
            if (node.Kind == MapperKind.Divide) body.Children.Add(new TextBlock { Text = "Top ÷ bottom" });
            if (QuantityMapper.TakesMany(node.Kind)) body.Children.Add(new TextBlock { Text = "Wire in any number" });
        }

        static void PlacePort(Button button, MapperNode node, int port)
        {
            var at = port < 0 ? MapperOutput(node) : MapperInput(node, port);
            Canvas.SetLeft(button, at.X - MapperPortSize / 2);
            Canvas.SetTop(button, at.Y - MapperPortSize / 2);
        }

        // Port -1 is the output; the others are inputs.
        void AddPorts(MapperNode node)
        {
            for (var port = node.Kind == MapperKind.Output ? 0 : -1; port < QuantityMapper.Ports(node.Kind); port++)
                canvas.Children.Add(Port(node, port));
        }

        Button Port(MapperNode node, int port)
        {
            var dot = new Ellipse
            {
                Width = 12, Height = 12, StrokeThickness = 2, Stroke = Theme("AccentFillColorDefaultBrush"),
                Fill = Theme("CardBackgroundFillColorDefaultBrush")
            };
            var button = new Button
            {
                Content = dot, Width = MapperPortSize, Height = MapperPortSize, MinWidth = 0, MinHeight = 0, Padding = new Thickness(0),
                Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent), BorderThickness = new Thickness(0),
                Tag = (node.Id, port), IsEnabled = editable
            };
            var name = $"{MapperTitle(node.Kind)} {(port < 0 ? "output" : QuantityMapper.Ports(node.Kind) == 2 ? $"input {port + 1}" : "input")}";
            AutomationProperties.SetName(button, name);
            ToolTipService.SetToolTip(button, name);
            PlacePort(button, node, port);
            button.Click += (_, _) =>
            {
                if (port < 0) { pending = node.Id; ReportStatus("Now select the input to connect to."); return; }
                if (pending is { } from) { Wire(from, node.Id, port); return; }
                var wires = graph.Wires.Where(wire => wire.To != node.Id || wire.Port != port).ToArray();
                if (wires.Length != graph.Wires.Count) Change(graph with { Wires = wires });
                else ReportStatus("Select an output first.");
            };
            if (port >= 0) return button;

            var dragging = false;
            button.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, _) => dragging = true), true);
            button.AddHandler(UIElement.PointerMovedEvent, new PointerEventHandler((_, args) =>
            {
                if (!dragging || !args.GetCurrentPoint(button).Properties.IsLeftButtonPressed) return;
                var start = MapperOutput(graph.Nodes.First(item => item.Id == node.Id));
                var at = args.GetCurrentPoint(canvas).Position;
                (preview.X1, preview.Y1, preview.X2, preview.Y2) = (start.X, start.Y, at.X, at.Y);
                preview.Visibility = Visibility.Visible;
            }), true);
            button.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler((_, args) =>
            {
                if (!dragging) return;
                dragging = false;
                preview.Visibility = Visibility.Collapsed;
                var at = args.GetCurrentPoint(canvas).Position;
                foreach (var target in graph.Nodes.Where(item => item.Id != node.Id))
                    for (var input = 0; input < QuantityMapper.Ports(target.Kind); input++)
                    {
                        var to = MapperInput(target, input);
                        if (Math.Abs(to.X - at.X) > 20 || Math.Abs(to.Y - at.Y) > 16) continue;
                        Wire(node.Id, target.Id, input);
                        return;
                    }
            }), true);
            return button;
        }
    }
}
