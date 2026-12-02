using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.Win32;

namespace Esti.Desktop;

public sealed class AssemblyWindow : WorkspaceView
{
    private readonly ObservableCollection<NodeInput> nodes;
    private readonly DataGrid form;
    private readonly Canvas graph = new() { Width = 740, Height = 360 };
    private readonly TextBox output;
    private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap };
    private readonly string unit;
    private readonly TabControl tabs;
    private readonly bool editable;
    private string? sourceNode;
    private readonly AssemblyCalculator.AssemblyEvaluation evaluation = new();
    public AssemblyGraph? Result { get; private set; }

    public AssemblyWindow(AssemblyGraph initial, string unit, bool editable)
    {
        this.unit = unit;
        this.editable = editable;
        graph.SetResourceReference(Panel.BackgroundProperty, "layer-01");
        Title = "Measurement assembly";
        nodes = new(initial.Nodes.Select(node => new NodeInput(node)));
        var layout = new DockPanel { Margin = new Thickness(14) };
        Content = layout;
        var footer = new StackPanel();
        DockPanel.SetDock(footer,Dock.Bottom);
        layout.Children.Add(footer);
        footer.Children.Add(status);
        var commands = new WrapPanel();
        footer.Children.Add(commands);
        output = new TextBox { Text = initial.Output, MinWidth = 130, IsReadOnly = !editable, Margin = new Thickness(4) };
        System.Windows.Automation.AutomationProperties.SetName(output,"Output node ID");
        commands.Children.Add(new Label { Content = "Output node ID", Target = output });
        commands.Children.Add(output);
        AddButton("Preview", () => Run(false), true);
        AddButton("Add node", () => nodes.Add(new NodeInput(new($"n{Guid.NewGuid():N}","Input","Input","m",0))),editable);
        AddButton("Remove selected node", () =>
        {
            if (form?.SelectedItem is NodeInput node) nodes.Remove(node);
        },editable);
        AddButton("Apply assembly", () => Run(true),editable);
        AddButton("Export template…", () =>
        {
            var save = new SaveFileDialog { Filter = "ESTI assembly (*.estiasm)|*.estiasm", OverwritePrompt = false };
            if (save.ShowDialog(Shell) == true) TryExchange(() => DefinitionExchange.ExportAssembly(save.FileName, Candidate()));
        },true);
        AddButton("Import template…", () =>
        {
            var open = new OpenFileDialog { Filter = "ESTI assembly (*.estiasm)|*.estiasm" };
            if (open.ShowDialog(Shell) != true) return;
            TryExchange(() =>
            {
                var loaded = DefinitionExchange.ImportAssembly(open.FileName);
                if (AssemblyCalculator.Evaluate(loaded).Single(value => value.Id == loaded.Output).Unit != this.unit)
                    throw new ArgumentException("The template output unit differs from the work item.");
                nodes.Clear();
                foreach (var node in loaded.Nodes) nodes.Add(new NodeInput(node));
                output.Text = loaded.Output;
                Run(false);
            });
        },editable);
        AddButton("Remove assembly", () =>
        {
            if (MessageBox.Show(Shell,"Remove the assembly and its generated measurement row?",Title,
                    MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No) == MessageBoxResult.Yes)
                Finish(true);
        },editable);

        tabs = new TabControl();
        layout.Children.Add(tabs);
        form = new DataGrid { ItemsSource = nodes, IsReadOnly = !editable, AutoGenerateColumns = false,
            CanUserAddRows = false, CanUserDeleteRows = false };
        foreach (var field in new[] { "Id", "Name", "Operation", "Unit", "Value", "Left", "Right" })
            form.Columns.Add(new DataGridTextColumn { Header = field, Binding = new Binding(field) });
        tabs.Items.Add(new TabItem { Header = "Node inputs", Content = form });
        tabs.Items.Add(new TabItem { Header = "Dependency view", Content = new ScrollViewer
        {
            Content = graph, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        } });
        Run(false);

        void AddButton(string label, Action action, bool enabled)
        {
            var button = new Button { Content = label, IsEnabled = enabled, Margin = new Thickness(4), Padding = new Thickness(9,4,9,4) };
            button.Click += (_,_) => action();
            commands.Children.Add(button);
        }
    }

    private AssemblyGraph Candidate()
    {
        if (!form.CommitEdit(DataGridEditingUnit.Cell,true) || !form.CommitEdit(DataGridEditingUnit.Row,true))
            throw new ArgumentException("Correct the active cell first.");
        return new(1,nodes.Select(node => node.ToNode()).ToArray(),output.Text.Trim());
    }

    private void TryExchange(Action action)
    {
        try { action(); }
        catch (Exception error) when (error is System.IO.IOException or System.IO.InvalidDataException
            or UnauthorizedAccessException or ArgumentException or OverflowException)
        { status.Text = error.Message; }
    }

    private void Run(bool apply)
    {
        if (!form.CommitEdit(DataGridEditingUnit.Cell,true) || !form.CommitEdit(DataGridEditingUnit.Row,true))
        {
            status.Text = "Correct the active cell before applying.";
            return;
        }
        try
        {
            var candidate = Candidate();
            var values = evaluation.Evaluate(candidate);
            var result = values.Single(value => value.Id == candidate.Output);
            if (result.Unit != unit) throw new ArgumentException($"The assembly output must use {unit}.");
            Draw(candidate,values);
            status.Text = $"Output {result.Value} {result.Unit}";
            if (apply) { Result = candidate; Finish(true); }
        }
        catch (Exception error) when (error is ArgumentException or OverflowException)
        {
            status.Text = error.Message;
        }
    }

    private void Draw(AssemblyGraph candidate, IReadOnlyList<AssemblyValue> values)
    {
        graph.Children.Clear();
        var levels = new Dictionary<string,int>();
        var positions = new Dictionary<string,Point>();
        var counts = new Dictionary<int,int>();
        var byId = candidate.Nodes.ToDictionary(node => node.Id);
        foreach (var value in values)
        {
            var node = byId[value.Id];
            var level = node.Left is null ? 0 : 1 + Math.Max(levels[node.Left],levels[node.Right!]);
            levels[node.Id] = level;
            var row = counts.GetValueOrDefault(level);
            counts[level] = row + 1;
            positions[node.Id] = new(20 + level * 180,20 + row * 76);
        }
        graph.Width = Math.Max(740,positions.Values.Max(p => p.X)+160);
        graph.Height = Math.Max(360,positions.Values.Max(p => p.Y)+70);
        foreach (var node in candidate.Nodes)
        {
            var target = positions[node.Id];
            foreach (var input in new[] { node.Left,node.Right }.OfType<string>())
            {
                var source = positions[input];
                var edge = new Line { X1=source.X+145,Y1=source.Y+25,X2=target.X,Y2=target.Y+25,StrokeThickness=2 };
                edge.SetResourceReference(Shape.StrokeProperty,"border-strong-01");
                graph.Children.Add(edge);
            }
        }
        foreach (var value in values)
        {
            var position = positions[value.Id];
            var card = new Button { Width=145, Height=53, Padding=new Thickness(5),
                ToolTip=editable ? "Select to edit. Shift+click to choose a source, then Ctrl+click to connect its left port or Ctrl+Shift+click for the right port." : "Inspect node",
                Content=new TextBlock { Text=$"{value.Name}\n{value.Value} {value.Unit}", TextTrimming=TextTrimming.CharacterEllipsis } };
            card.Click += (_,_) => UseNode(value.Id);
            Canvas.SetLeft(card,position.X);
            Canvas.SetTop(card,position.Y);
            graph.Children.Add(card);
        }
    }

    private void UseNode(string id)
    {
        var node = nodes.Single(input => input.Id.Trim() == id);
        var modifiers = System.Windows.Input.Keyboard.Modifiers;
        var shift = modifiers.HasFlag(System.Windows.Input.ModifierKeys.Shift);
        var control = modifiers.HasFlag(System.Windows.Input.ModifierKeys.Control);
        if (editable && shift && !control)
        {
            sourceNode = id;
            status.Text = $"Connection source {node.Name}. Select the target with Ctrl for left or Ctrl+Shift for right.";
            return;
        }
        if (editable && control && sourceNode is not null)
        {
            if (node.Operation == "Input") { status.Text = "Choose a calculation node as the target."; return; }
            if (shift) node.Right = sourceNode;
            else node.Left = sourceNode;
            sourceNode = null;
            form.Items.Refresh();
            Run(false);
            return;
        }
        tabs.SelectedIndex = 0;
        form.SelectedItem = node;
        form.ScrollIntoView(node);
        form.Focus();
    }

    public sealed class NodeInput(AssemblyNode node)
    {
        public string Id { get; set; } = node.Id;
        public string Name { get; set; } = node.Name;
        public string Operation { get; set; } = node.Operation;
        public string Unit { get; set; } = node.Unit;
        public decimal Value { get; set; } = node.Value;
        public string? Left { get; set; } = node.Left;
        public string? Right { get; set; } = node.Right;
        public AssemblyNode ToNode() => new(Id.Trim(),Name.Trim(),Operation.Trim(),Unit.Trim(),Value,
            string.IsNullOrWhiteSpace(Left) ? null : Left.Trim(), string.IsNullOrWhiteSpace(Right) ? null : Right.Trim());
    }
}
