using System.Globalization;
using System.Text.Json;
using Esti.Application;
using Esti.Domain;
using Esti.Infrastructure;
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

    private const double MapperNodeWidth = 250, MapperHeaderHeight = 32, MapperPortSize = 24, MapperColumn = 290, MapperRow = 28;

    private sealed record MapperPort(string Id, int Port, bool Output);

    private MapperGroupStore MapperGroups => new(System.IO.Path.Combine(company.Folder, OfficeRecords.MapperGroupsFile));

    private static string MapperTitle(MapperKind kind) => kind switch
    {
        MapperKind.Number => "Number", MapperKind.Measured => "Measured item", MapperKind.Add => "Add",
        MapperKind.Subtract => "Subtract", MapperKind.Multiply => "Multiply", MapperKind.Divide => "Divide",
        MapperKind.Waste => "Waste %", MapperKind.Wall => "Wall", MapperKind.Slab => "Slab", MapperKind.Column => "Column",
        MapperKind.Opening => "Opening", MapperKind.Deduct => "Deduct openings", MapperKind.Drawing => "Drawing value",
        MapperKind.Linked => "Linked item", MapperKind.Input => "Dimension input", _ => "Item quantity"
    };

    private static int MapperPortRows(MapperKind kind) => Math.Max(QuantityMapper.Ports(kind), QuantityMapper.Results(kind).Count);

    private static double MapperNodeHeight(MapperKind kind) => MapperHeaderHeight + MapperPortRows(kind) * MapperRow + 4
        + (QuantityMapper.Results(kind).Count > 1 ? 44 : 24)
        + kind switch
        {
            MapperKind.Number => 72, MapperKind.Waste or MapperKind.Measured or MapperKind.Linked => 36,
            MapperKind.Output => 92, MapperKind.Input => 72, MapperKind.Opening => 108, MapperKind.Deduct => 72, MapperKind.Drawing => 72, _ => 0
        };

    // Ports sit in fixed rows under the title, so that wires can be drawn without waiting for layout.
    private static Point MapperInput(MapperNode node, int port) =>
        new(node.X, node.Y + MapperHeaderHeight + MapperRow / 2 + port * MapperRow);

    private static Point MapperOutput(MapperNode node, int port) =>
        new(node.X + MapperNodeWidth, node.Y + MapperHeaderHeight + MapperRow / 2 + port * MapperRow);
    /// <summary>
    /// The quantity mapper: numbers and measured items wired through maths nodes into the estimate's items. It follows the
    /// specifications, whose items wait on the canvas as outputs.
    /// </summary>
    private void ShowMapper(Estimate? estimate = null, MappedItem? definition = null)
    {
        var library = definition is not null;
        if (!library && (projectPath is null || project is null)) return;
        var path = projectPath ?? "";
        var owner = project;
        var estimates = library ? [] : workbook.OpenReadOnly(path).Estimates.ToArray();
        estimate ??= estimates.LastOrDefault();
        var page = library
            ? Show("mapped-item-edit", definition!.Name.Length > 0 ? definition.Name : "New mapped item",
                [new("Mapped items", () => ShowMappedItems(definition.Id))])
            : Show("mapper", "Quantity mapper", ProjectBreadcrumbs());
        if (!library && estimate is null)
        {
            page.Children.Add(EmptyState("documentation", "No estimate to fill yet."));
            var frozen = owner!.Details.Profile.SpecificationsFrozenAt is not null;
            page.Children.Add(Label(frozen ? "Create an estimate from the frozen specifications. Its items are then ready to wire."
                : "Select and freeze the specifications first."));
            page.Children.Add(Actions(frozen
                ? Action("Create estimate", () => { EditEstimate(null, EstimateStart.FrozenSpecifications); return Task.CompletedTask; }, true)
                : Action("Specifications", () => { ShowSpecifications(); return Task.CompletedTask; }, true)));
            return;
        }

        var draft = library ? null : workbook.ReadDraft(path, owner!.Id, estimate!.Id);
        var state = library ? new MapperState(0, definition!.Graph) : workbook.ReadMapper(path, owner!.Id, estimate!.Id);
        var editable = library || !readOnly && !draft!.Approved;
        IReadOnlyList<DraftItem> items = draft?.Items ?? [];
        var graph = state.Graph;
        // Items that mapped items fill are wired in their own definitions.
        var used = graph.Uses.SelectMany(use => use.Item.Outputs.Select(use.ItemId)).ToHashSet();
        // A new canvas starts with one output for each item, so only the calculation is left to wire.
        if (!library && graph.Nodes.Count == 0 && editable) graph = graph with { Nodes = OutputsFor(items, graph, used).ToArray() };
        var stored = JsonSerializer.Serialize(graph);
        var undo = new Stack<MapperGraph>();
        var redo = new Stack<MapperGraph>();
        string? selected = null;
        (string Id, int Port)? pending = null;

        TextBox? nameBox = null;
        if (library)
        {
            nameBox = new TextBox { Header = "Name of the mapped item", Text = definition!.Name, PlaceholderText = "230 mm brick wall, finished", MinWidth = 420,
                HorizontalAlignment = HorizontalAlignment.Left };
            page.Children.Add(nameBox);
        }
        else
        {
            var choose = new ComboBox
            {
                Header = "Estimate", MinWidth = 420, DisplayMemberPath = nameof(MapperChoice.Label),
                ItemsSource = estimates.Select(item => new MapperChoice(item.Id, item.Details.Name)).ToArray()
            };
            choose.SelectedItem = ((MapperChoice[])choose.ItemsSource).First(choice => choice.Id == estimate!.Id);
            choose.SelectionChanged += async (_, _) =>
            {
                if (choose.SelectedItem is not MapperChoice choice || choice.Id == estimate!.Id) return;
                if (await CanLeave()) ShowMapper(estimates.First(item => item.Id == choice.Id));
                else choose.SelectedItem = ((MapperChoice[])choose.ItemsSource).First(item => item.Id == estimate.Id);
            };
            page.Children.Add(choose);
        }
        if (library) page.Children.Add(Label("Only connect the elements here. Every size is typed later, in the estimate."));
        page.Children.Add(Label(editable
            ? "Drag from a node's right-hand dot to another node's left-hand dot, or select one and then the other. "
                + "Select a connected left-hand dot to remove its wires. To move a node, drag it, use the arrow keys, "
                + "or choose Move node and click the new place. Delete removes it."
            : draft!.Approved ? "This revision is approved. Start the next revision to change the mapper." : "This project is open read-only."));
        if (!editable && graph.Nodes.Count == 0)
        {
            page.Children.Add(EmptyState("documentation", "Nothing is wired for this estimate."));
            return;
        }
        var canvas = new Canvas { Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
        var scroller = new ScrollViewer
        {
            Content = canvas, Height = 480, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollMode = ScrollMode.Auto,
            ZoomMode = ZoomMode.Enabled, MinZoomFactor = 0.4f, MaxZoomFactor = 1.5f
        };
        AutomationProperties.SetName(scroller, "Mapper canvas");
        // The canvas fills the view, so a node can be placed on any empty spot that is visible.
        scroller.SizeChanged += (_, args) => (canvas.MinWidth, canvas.MinHeight) = (args.NewSize.Width, args.NewSize.Height);

        var values = new Dictionary<string, TextBlock>();
        MenuFlyout? groupsMenu = null;
        var wireLayer = new Canvas();
        var preview = new Line { StrokeThickness = 2, Visibility = Visibility.Collapsed };
        // Set by Move node: the next click on empty canvas places the selected node there, without dragging.
        var placing = false;
        canvas.Tapped += (_, args) =>
        {
            if (!placing || args.OriginalSource is not (Canvas or Microsoft.UI.Xaml.Shapes.Path)) return;
            if (graph.Nodes.FirstOrDefault(node => node.Id == selected) is not { } moving) return;
            var at = args.GetPosition(canvas);
            Change(graph with { Nodes = graph.Nodes.Select(node => node.Id == moving.Id
                ? moving with { X = Math.Max(0, at.X), Y = Math.Max(0, at.Y) } : node).ToArray() });
            ReportStatus("Node moved.");
        };

        if (editable)
        {
            var add = new DropDownButton { Content = "Add node" };
            var menu = new MenuFlyout();
            foreach (var (title, kinds) in new[]
            {
                ("Inputs", library ? new[] { MapperKind.Input }
                    : [MapperKind.Number, MapperKind.Opening, MapperKind.Measured]),
                ("Building", [MapperKind.Wall, MapperKind.Slab, MapperKind.Column, MapperKind.Deduct]),
                ("Maths", [MapperKind.Add, MapperKind.Subtract, MapperKind.Multiply, MapperKind.Divide, MapperKind.Waste]),
                ("Output", [MapperKind.Output])
            })
            {
                var group = new MenuFlyoutSubItem { Text = title };
                foreach (var kind in kinds)
                {
                    var entry = new MenuFlyoutItem { Text = MapperTitle(kind) };
                    entry.Click += (_, _) => AddNode(kind);
                    group.Items.Add(entry);
                }
                menu.Items.Add(group);
            }            add.Flyout = menu;
            var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = WorkspaceSpacing.Related };
            bar.Children.Add(add);
            if (!library) bar.Children.Add(Plain("Add missing items", () =>
            {
                var more = OutputsFor(items, graph, used).ToArray();
                if (more.Length == 0) ReportStatus("Every item already has a node.");
                else Change(graph with { Nodes = graph.Nodes.Concat(more).ToArray() });
            }));
            var groups = new DropDownButton { Content = "Groups" };
            var groupMenu = groupsMenu = new MenuFlyout();
            groups.Flyout = groupMenu;
            ListGroups(groupMenu);
            bar.Children.Add(groups);
            if (items.Any(item => item.Link is not null))
                bar.Children.Add(Plain("Show links", () =>
                {
                    var next = QuantityMapper.ShowLinks(graph, items, 16,
                        graph.Nodes.Select(node => node.Y + MapperNodeHeight(node.Kind) + 24).DefaultIfEmpty(16).Max());
                    if (next.Nodes.Count == graph.Nodes.Count) ReportStatus("The links are already on the canvas.");
                    else { Change(next); ReportStatus("The linked items were added below."); }
                }));
            if (items.Where(item => item.Assembly is not null).ToArray() is { Length: > 0 } assembled)
            {
                var assemblies = new DropDownButton { Content = "Open assembly" };
                var assemblyMenu = new MenuFlyout();
                foreach (var item in assembled)
                {
                    var entry = new MenuFlyoutItem { Text = item.Description.ReplaceLineEndings(" ") is { Length: > 60 } text ? text[..60] + "…" : item.Description };
                    entry.Click += (_, _) =>
                    {
                        try
                        {
                            Change(QuantityMapper.OpenAssembly(graph, item.Assembly!, 16,
                                graph.Nodes.Select(node => node.Y + MapperNodeHeight(node.Kind) + 24).DefaultIfEmpty(16).Max()));
                            ReportStatus("The assembly was copied below. It still fills its own item. To fill that item from here, remove its assembly first.");
                        }
                        catch (ArgumentException problem) { ReportStatus(problem.Message); }
                    };
                    assemblyMenu.Items.Add(entry);
                }
                assemblies.Flyout = assemblyMenu;
                bar.Children.Add(assemblies);
            }
            bar.Children.Add(Plain("Move node", () =>
            {
                if (selected is null) { ReportStatus("Select a node first."); return; }
                placing = !placing;
                ReportStatus(placing ? "Now click the canvas where the node should go." : "Move cancelled.");
            }));
            bar.Children.Add(Plain("Delete node", DeleteSelected));
            bar.Children.Add(Plain("Undo", () => Step(undo, redo)));
            bar.Children.Add(Plain("Redo", () => Step(redo, undo)));
            page.Children.Add(bar);
        }
        page.Children.Add(scroller);
        Draw();

        if (!editable) return;
        if (library)
        {
            hasPendingEdit = () => JsonSerializer.Serialize(graph) != stored || nameBox!.Text != definition!.Name;
            SaveEditor = () =>
            {
                RequireOwnLibraries();
                MappedItems.Save(definition! with { Name = nameBox!.Text, Graph = graph });
                hasPendingEdit = null;
                ShowMappedItems(definition.Id);
                ReportStatus("Mapped item saved. Add it from an estimate's Measurements page.");
                return Task.CompletedTask;
            };
            SetFormActions(
                Action("Cancel", async () => { if (await CanLeave()) ShowMappedItems(definition!.Id); }),
                Action("Save mapped item", SaveEditor, true));
        }
        else
        {
            hasPendingEdit = () => JsonSerializer.Serialize(graph) != stored;
            SaveEditor = () =>
            {
                var saved = workbook.SaveMapper(path, owner!.Id, estimate!.Id, graph, state.Version, draft!.Version);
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
                Action("Open measurements", async () => { if (await CanLeave()) ShowDraft(estimate!); }),
                Action("Save mapper", SaveEditor, true));
        }
        Button Plain(string text, System.Action run)
        {
            var button = CreateCommandButton(text, false);
            button.Click += (_, _) => run();
            return button;
        }

        static IEnumerable<MapperNode> OutputsFor(IReadOnlyList<DraftItem> items, MapperGraph graph, IReadOnlySet<string> used)
        {
            var have = graph.Nodes.Where(node => node.Kind == MapperKind.Output).Select(node => node.ItemId).ToHashSet();
            var top = graph.Nodes.Where(node => node.Kind == MapperKind.Output).Select(node => node.Y + MapperNodeHeight(node.Kind) + 16)
                .DefaultIfEmpty(16).Max();
            return items.Where(item => !have.Contains(item.Id) && item.Link is null && !used.Contains(item.Id)).Take(QuantityMapper.MaximumNodes - graph.Nodes.Count)
                .Select((item, index) => new MapperNode(Guid.NewGuid().ToString("N"), MapperKind.Output,
                    16 + 2 * MapperColumn, top + index * (MapperNodeHeight(MapperKind.Output) + 16), ItemId: item.Id));
        }

        void ListGroups(MenuFlyout menu)
        {
            menu.Items.Clear();
            var save = new MenuFlyoutItem { Text = "Save the selected wired set…" };
            save.Click += async (_, _) => await Run(SaveGroup);
            menu.Items.Add(save);
            IReadOnlyList<MapperGroup> saved;
            try { saved = MapperGroups.Read(); }
            catch (InvalidDataException problem) { ReportStatus(problem.Message); return; }
            if (saved.Count > 0) menu.Items.Add(new MenuFlyoutSeparator());
            foreach (var group in saved)
            {
                var entry = new MenuFlyoutItem { Text = group.Name };
                entry.Click += (_, _) =>
                {
                    var x = scroller.HorizontalOffset / scroller.ZoomFactor + 16;
                    var y = graph.Nodes.Where(node => graph.Wires.Any(wire => wire.From == node.Id || wire.To == node.Id))
                        .Select(node => node.Y + MapperNodeHeight(node.Kind) + 24).DefaultIfEmpty(16).Max();
                    try { Change(QuantityMapper.Insert(graph, group, items, x, y)); ReportStatus($"Added {group.Name}. Check the items it chose."); }
                    catch (ArgumentException problem) { ReportStatus(problem.Message); }
                };
                menu.Items.Add(entry);
            }
            if (saved.Count == 0) return;
            menu.Items.Add(new MenuFlyoutSeparator());
            foreach (var (text, act) in new (string, Func<string, Task>)[] { ("Rename a group", RenameGroup), ("Delete a group", DeleteGroup) })
            {
                var sub = new MenuFlyoutSubItem { Text = text };
                foreach (var group in saved)
                {
                    var choice = new MenuFlyoutItem { Text = group.Name };
                    choice.Click += async (_, _) => await Run(() => act(group.Name));
                    sub.Items.Add(choice);
                }
                menu.Items.Add(sub);
            }
        }

        async Task RenameGroup(string group)
        {
            var name = new TextBox { Header = "Group name", Text = group };
            var dialog = new ContentDialog
            {
                XamlRoot = ShellRoot.XamlRoot, Title = "Rename group", Content = name, PrimaryButtonText = "Rename",
                CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Primary
            };
            if (await ShowDialogAsync(dialog) != ContentDialogResult.Primary) return;
            RequireOwnLibraries();
            MapperGroups.Rename(group, name.Text);
            ReportStatus($"Renamed the group to {name.Text.Trim()}.");
            if (groupsMenu is not null) ListGroups(groupsMenu);
        }

        async Task DeleteGroup(string group)
        {
            var dialog = new ContentDialog
            {
                XamlRoot = ShellRoot.XamlRoot, Title = $"Delete {group}?",
                Content = "The saved group is removed for the whole company. Mappers it was added to keep their nodes.",
                PrimaryButtonText = "Delete", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close
            };
            if (await ShowDialogAsync(dialog) != ContentDialogResult.Primary) return;
            RequireOwnLibraries();
            MapperGroups.Delete(group);
            ReportStatus($"Deleted the group {group}.");
            if (groupsMenu is not null) ListGroups(groupsMenu);
        }

        async Task SaveGroup()
        {
            if (selected is null) throw new ArgumentException("Select a node of the set to save.");
            var name = new TextBox { Header = "Group name", PlaceholderText = "230 mm wall, plastered" };
            var dialog = new ContentDialog
            {
                XamlRoot = ShellRoot.XamlRoot, Title = "Save as a group", Content = name, PrimaryButtonText = "Save",
                CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Primary
            };
            if (await ShowDialogAsync(dialog) != ContentDialogResult.Primary) return;
            RequireOwnLibraries();
            MapperGroups.Save(QuantityMapper.Group(graph, selected, name.Text, items));
            ReportStatus($"Saved the group {name.Text.Trim()}. A group of the same name is replaced.");
            if (groupsMenu is not null) ListGroups(groupsMenu);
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
            var column = kind switch
            {
                MapperKind.Number or MapperKind.Measured or MapperKind.Drawing or MapperKind.Opening or MapperKind.Input => 0,
                MapperKind.Output => 2, _ => 1
            };
            var x = scroller.HorizontalOffset / scroller.ZoomFactor + 16 + column * MapperColumn;
            var y = scroller.VerticalOffset / scroller.ZoomFactor + 16;
            while (graph.Nodes.Any(node => Math.Abs(node.X - x) < MapperNodeWidth && Math.Abs(node.Y - y) < MapperNodeHeight(node.Kind))) y += 40;
            var added = new MapperNode(Guid.NewGuid().ToString("N"), kind, x, y, kind is MapperKind.Number or MapperKind.Input ? "m" : "",
                kind == MapperKind.Waste ? 5 : kind == MapperKind.Input ? 1 : 0, Label: kind == MapperKind.Input ? "Breadth" : "");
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

        void Wire((string Id, int Port) from, string to, int port)
        {
            try { Change(QuantityMapper.Connect(graph, from.Id, to, port, from.Port)); ReportStatus("Connected."); }
            catch (ArgumentException problem) { ReportStatus(problem.Message); }
        }

        // Nodes of one kind are numbered, so a screen reader can tell their ports and fields apart.
        string NodeName(MapperNode node)
        {
            var same = graph.Nodes.Where(other => other.Kind == node.Kind).Select(other => other.Id).ToList();
            if (node.Label.Length > 0 && node.Kind is not (MapperKind.Input or MapperKind.Output)) return $"{MapperTitle(node.Kind)} {node.Label}";
            return same.Count > 1 ? $"{MapperTitle(node.Kind)} {same.IndexOf(node.Id) + 1}" : MapperTitle(node.Kind);
        }

        static Brush Theme(string key) => (Brush)Microsoft.UI.Xaml.Application.Current.Resources[key];

        void Draw()
        {
            pending = null;
            placing = false;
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
                var names = QuantityMapper.Results(graph.Nodes.First(node => node.Id == id).Kind);
                block.Text = library ? result.Error ?? ""
                    : result.Second is { } second ? $"{names[0]} {Say(result)}\n{names[1]} {Say(second)}" : Say(result);
                ToolTipService.SetToolTip(block, block.Text);
            }
            DrawWires();
        }

        static string Say(MapperValue result) => result.Value is not { } value ? result.Error ?? ""
            : "= " + value.ToString("0.###", CultureInfo.CurrentCulture) + (result.Unit.Length > 0 ? " " + result.Unit : "");

        void DrawWires()
        {
            wireLayer.Children.Clear();
            var nodes = graph.Nodes.ToDictionary(node => node.Id);
            foreach (var wire in graph.Wires)
            {
                if (!nodes.TryGetValue(wire.From, out var from) || !nodes.TryGetValue(wire.To, out var to)) continue;
                var start = MapperOutput(from, wire.FromPort);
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
                Text = node.Label.Length > 0 && node.Kind is not (MapperKind.Input or MapperKind.Output) ? $"{MapperTitle(node.Kind)}: {node.Label}" : MapperTitle(node.Kind),
                TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 12, 0),
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
            };
            var header = new ContentControl
            {
                Content = heading, Height = MapperHeaderHeight, IsTabStop = true, UseSystemFocusVisuals = true,
                HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Center,
                ManipulationMode = editable ? ManipulationModes.TranslateX | ManipulationModes.TranslateY : ManipulationModes.System
            };
            AutomationProperties.SetName(header, $"{NodeName(node)} node");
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
            var ports = new Grid { Height = MapperPortRows(node.Kind) * MapperRow, Margin = new Thickness(16, 0, 16, 0) };
            foreach (var (names, side) in new[]
                     { (QuantityMapper.Inputs(node.Kind), HorizontalAlignment.Left), (QuantityMapper.Results(node.Kind), HorizontalAlignment.Right) })
                for (var row = 0; row < names.Count; row++)
                    ports.Children.Add(new TextBlock
                    {
                        Text = names[row], HorizontalAlignment = side, VerticalAlignment = VerticalAlignment.Top,
                        Margin = new Thickness(0, row * MapperRow + 5, 0, 0)
                    });
            content.Children.Insert(1, ports);
            Editors(node, body);
            var value = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, MaxLines = 2 };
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
                foreach (var button in canvas.Children.OfType<Button>())
                    if (button.Tag is MapperPort tag && tag.Id == node.Id) PlacePort(button, moved, tag);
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
                AutomationProperties.SetName(box, $"{NodeName(node)}, {(node.Kind == MapperKind.Waste ? "per cent" : "value")}");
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
                AutomationProperties.SetName(units, $"{NodeName(node)}, unit");
                units.SelectionChanged += (_, _) => Replace(Now() with { Unit = QuantityMapper.Units[units.SelectedIndex] });
                body.Children.Add(units);
            }
            if (node.Kind == MapperKind.Input)
            {
                var name = new TextBox { Text = node.Label, PlaceholderText = "Name, such as Length", Height = CarbonDesktop.CommandHeight };
                AutomationProperties.SetName(name, $"{NodeName(node)}, name");
                name.LostFocus += (_, _) => { if (graph.Nodes.Any(item => item.Id == node.Id) && name.Text.Trim() != Now().Label) Replace(Now() with { Label = name.Text.Trim() }); };
                body.Children.Add(name);
                string[] units = ["m", "", QuantityMapper.Opening];
                var kind = Pick("Kind of input", ["Size in m", "Plain number", "Openings"], Array.IndexOf(units, node.Unit));
                kind.SelectionChanged += (_, _) => Replace(Now() with { Unit = units[kind.SelectedIndex] }, redraw: true);
            }
            if (node.Kind == MapperKind.Output && library)
            {
                var chosen = node.Source;
                var text = new TextBlock
                {
                    Text = chosen is null ? "No item yet" : chosen.Description.ReplaceLineEndings(" "), TextTrimming = TextTrimming.CharacterEllipsis,
                    MaxLines = 1
                };
                ToolTipService.SetToolTip(text, text.Text);
                body.Children.Add(text);
                var pickItem = CreateCommandButton("Choose item", false);
                pickItem.Click += async (_, _) => await Run(async () =>
                {
                    if (await PickMappedSource(Now().Source) is { } source) Replace(Now() with { Source = source }, redraw: true);
                });
                body.Children.Add(pickItem);
                body.Children.Add(new TextBlock { Text = chosen is null ? "" : $"Needs {chosen.Unit}" });
            }
            if (node.Kind == MapperKind.Opening)
            {
                foreach (var (label, get, set) in new (string, Func<MapperNode, decimal>, Func<MapperNode, decimal, MapperNode>)[]
                {
                    ("Width in m", item => item.Width, (item, typed) => item with { Width = typed }),
                    ("Height in m", item => item.Height, (item, typed) => item with { Height = typed }),
                    ("Number", item => item.Value, (item, typed) => item with { Value = typed })
                })
                {
                    var box = new TextBox
                    {
                        Text = get(node) == 0 ? "" : get(node).ToString(CultureInfo.CurrentCulture), PlaceholderText = label,
                        IsReadOnly = !editable, Height = CarbonDesktop.CommandHeight
                    };
                    AutomationProperties.SetName(box, $"{NodeName(node)}, {label.ToLowerInvariant()}");
                    ToolTipService.SetToolTip(box, label);
                    box.LostFocus += (_, _) => Commit();
                    box.KeyDown += (_, args) => { if (args.Key == VirtualKey.Enter) { Commit(); args.Handled = true; } };
                    body.Children.Add(box);

                    void Commit()
                    {
                        if (!graph.Nodes.Any(item => item.Id == node.Id) || box.Text.Length == 0) return;
                        if (!decimal.TryParse(box.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out var typed) || typed < 0)
                        {
                            ReportStatus("Enter a number that is not negative.");
                            box.Text = get(Now()).ToString(CultureInfo.CurrentCulture);
                        }
                        else if (typed != get(Now())) Replace(set(Now(), typed));
                    }
                }
            }
            if (node.Kind == MapperKind.Deduct)
            {
                var faces = Pick("Faces", ["One face", "Both faces, same finish"], node.Faces - 1);
                faces.SelectionChanged += (_, _) => Replace(Now() with { Faces = faces.SelectedIndex + 1 });
                var rule = Pick("Openings from 0.5 to 3 m²", ["IS 1200: deduct on this face", "IS 1200: deducted on the other face",
                    "IS 1200: half on each face", "Deduct every opening in full"], (int)node.Rule);
                rule.SelectionChanged += (_, _) => Replace(Now() with { Rule = (LinkOpenings)rule.SelectedIndex });
            }
            if (node.Kind == MapperKind.Drawing)
                body.Children.Add(new TextBlock
                {
                    Text = $"Measured from a drawing by an earlier version{(node.Layer.Length > 0 ? $", layer {node.Layer}" : "")}. The value is kept; measure new quantities under Quantities, Drawing takeoff.",
                    TextWrapping = TextWrapping.Wrap
                });

            ComboBox Pick(string label, string[] options, int chosen)
            {
                var box = new ComboBox
                {
                    ItemsSource = options, SelectedIndex = chosen, PlaceholderText = label, IsEnabled = editable,
                    HorizontalAlignment = HorizontalAlignment.Stretch, Height = CarbonDesktop.CommandHeight
                };
                AutomationProperties.SetName(box, $"{NodeName(node)}, {label}");
                ToolTipService.SetToolTip(box, label);
                body.Children.Add(box);
                return box;
            }
            if (node.Kind is MapperKind.Measured or MapperKind.Linked || node.Kind == MapperKind.Output && !library)
            {
                var choices = items.Where(item => node.Kind != MapperKind.Output || item.Link is null && !used.Contains(item.Id))
                    .Select(item => new MapperChoice(item.Id,
                        $"{item.Description.ReplaceLineEndings(" ")} · {MeasurementTemplate.Find(item.Template).Unit}")).ToArray();
                var pick = new ComboBox
                {
                    ItemsSource = choices, DisplayMemberPath = nameof(MapperChoice.Label), PlaceholderText = "Choose an item",
                    SelectedItem = choices.FirstOrDefault(choice => choice.Id == node.ItemId), IsEnabled = editable,
                    HorizontalAlignment = HorizontalAlignment.Stretch
                };
                AutomationProperties.SetName(pick, NodeName(node));
                // Long specifications are cut off in the box.
                ToolTipService.SetToolTip(pick, choices.FirstOrDefault(choice => choice.Id == node.ItemId)?.Label);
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
        }

        static void PlacePort(Button button, MapperNode node, MapperPort port)
        {
            var at = port.Output ? MapperOutput(node, port.Port) : MapperInput(node, port.Port);
            Canvas.SetLeft(button, at.X - MapperPortSize / 2);
            Canvas.SetTop(button, at.Y - MapperPortSize / 2);
        }

        void AddPorts(MapperNode node)
        {
            for (var port = 0; port < QuantityMapper.Ports(node.Kind); port++)
                canvas.Children.Add(Port(node, new(node.Id, port, false)));
            for (var port = 0; port < QuantityMapper.Results(node.Kind).Count; port++)
                canvas.Children.Add(Port(node, new(node.Id, port, true)));
        }

        Button Port(MapperNode node, MapperPort port)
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
                Tag = port, IsEnabled = editable
            };
            var names = port.Output ? QuantityMapper.Results(node.Kind) : QuantityMapper.Inputs(node.Kind);
            var name = $"{NodeName(node)} {(port.Output ? "output" : "input")} {names[port.Port]}";
            AutomationProperties.SetName(button, name);
            ToolTipService.SetToolTip(button, name);
            PlacePort(button, node, port);
            button.Click += (_, _) =>
            {
                if (port.Output) { pending = (node.Id, port.Port); ReportStatus("Now select the input to connect to."); return; }
                if (pending is { } from) { Wire(from, node.Id, port.Port); return; }
                var wires = graph.Wires.Where(wire => wire.To != node.Id || wire.Port != port.Port).ToArray();
                if (wires.Length != graph.Wires.Count) Change(graph with { Wires = wires });
                else ReportStatus("Select an output first.");
            };
            if (!port.Output) return button;

            var dragging = false;
            button.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, _) => dragging = true), true);
            button.AddHandler(UIElement.PointerMovedEvent, new PointerEventHandler((_, args) =>
            {
                if (!dragging || !args.GetCurrentPoint(button).Properties.IsLeftButtonPressed) return;
                var start = MapperOutput(graph.Nodes.First(item => item.Id == node.Id), port.Port);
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
                        if (Math.Abs(to.X - at.X) > 20 || Math.Abs(to.Y - at.Y) > MapperRow / 2) continue;
                        Wire((node.Id, port.Port), target.Id, input);
                        return;
                    }
            }), true);
            return button;
        }
    }
}