using System.Globalization;
using Esti.Application;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private static readonly string[] AssemblyOperations = ["Input", "Add", "Subtract", "Multiply", "Divide"];
    private static readonly string[] AssemblyUnits = ["scalar", "m", "m²", "m³"];

    /// <summary>One editable node of a measurement assembly.</summary>
    private sealed class AssemblyNodeModel(AssemblyNode node)
    {
        public string Id { get; set; } = node.Id;
        public string Name { get; set; } = node.Name;
        public string Operation { get; set; } = node.Operation;
        public string Unit { get; set; } = node.Unit;
        public string Value { get; set; } = node.Value.ToString(CultureInfo.InvariantCulture);
        public string Left { get; set; } = node.Left ?? "";
        public string Right { get; set; } = node.Right ?? "";

        public AssemblyNode ToNode()
        {
            if (!decimal.TryParse(Value.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var value))
                throw new ArgumentException($"Enter a decimal value for {Name.Trim()}.");
            return new(Id.Trim(), Name.Trim(), Operation, Unit, value,
                Left.Trim().Length == 0 ? null : Left.Trim(), Right.Trim().Length == 0 ? null : Right.Trim());
        }
    }

    /// <summary>
    /// Builds an item's quantity from a graph of inputs and calculations (add, subtract, multiply, divide with length units).
    /// Applying the assembly adds a generated measurement row whose quantity is the output node.
    /// </summary>
    private void EditAssembly(Estimate estimate, DraftEstimate draft, DraftItem item)
    {
        var path = projectPath!;
        var owner = project!;
        var unit = MeasurementTemplate.Find(item.Template).Unit;
        var editable = !readOnly && !draft.Approved;
        var initial = item.Assembly ?? AssemblyGraph.Wall(unit == "m³" ? "masonry" : "area");
        var page = Show("assembly", "Measurement assembly",
            [.. EstimateBreadcrumbs(), new("Measurements", () => ShowDraft(estimate, item.Id))], estimateTabContext: estimate);
        page.Children.Add(Label($"{item.Description} · the output must be in {unit}."));
        var nodes = initial.Nodes.Select(node => new AssemblyNodeModel(node)).ToList();
        var output = AddText(page, "Output node ID", initial.Output);
        output.IsReadOnly = !editable;
        var table = new StackPanel();
        var result = new StackPanel { Spacing = WorkspaceSpacing.Micro };
        var message = Label(item.Assembly is null ? "Edit the inputs, then preview or apply the assembly." : "");
        GridLength[] widths = [new(110), new(1, GridUnitType.Star), new(120), new(90), new(100), new(110), new(110), new(56)];

        Grid Row() { var row = new Grid(); foreach (var width in widths) row.ColumnDefinitions.Add(new() { Width = width }); return row; }
        TextBox Input(string value, string name, Action<string> set, bool right = false)
        {
            var box = new TextBox { Text = value, IsReadOnly = !editable, MinHeight = CarbonDesktop.CompactControlHeight, MinWidth = 0,
                BorderThickness = new Thickness(0), FontFamily = CarbonDesktop.Font, FontSize = CarbonDesktop.BodySize,
                Padding = CarbonDesktop.ControlPadding, TextAlignment = right ? TextAlignment.Right : TextAlignment.Left };
            AutomationProperties.SetName(box, name);
            box.TextChanged += (_, _) => set(box.Text);
            return box;
        }
        ComboBox Choice(string[] options, string value, string name, Action<string> set)
        {
            var box = new ComboBox { ItemsSource = options, SelectedItem = value, IsEnabled = editable, HorizontalAlignment = HorizontalAlignment.Stretch,
                MinHeight = CarbonDesktop.CompactControlHeight, BorderThickness = new Thickness(0) };
            AutomationProperties.SetName(box, name);
            box.SelectionChanged += (_, _) => { if (box.SelectedItem is string chosen) set(chosen); };
            return box;
        }
        void Draw()
        {
            table.Children.Clear();
            var header = Row();
            string[] titles = ["ID", "Name", "Operation", "Unit", "Value", "Left input", "Right input", ""];
            for (var column = 0; column < titles.Length; column++)
                header.Children.Add(MeasurementBook.Cell(MeasurementBook.Text(titles[column], true), column, header: true));
            table.Children.Add(header);
            foreach (var node in nodes)
            {
                var row = Row();
                var name = node.Name.Length > 0 ? node.Name : node.Id;
                row.Children.Add(MeasurementBook.Cell(Input(node.Id, $"{name} ID", text => node.Id = text), 0));
                row.Children.Add(MeasurementBook.Cell(Input(node.Name, $"{name} name", text => node.Name = text), 1));
                row.Children.Add(MeasurementBook.Cell(Choice(AssemblyOperations, node.Operation, $"{name} operation", text => node.Operation = text), 2));
                row.Children.Add(MeasurementBook.Cell(Choice(AssemblyUnits, node.Unit, $"{name} unit", text => node.Unit = text), 3));
                row.Children.Add(MeasurementBook.Cell(Input(node.Value, $"{name} value", text => node.Value = text, right: true), 4));
                row.Children.Add(MeasurementBook.Cell(Input(node.Left, $"{name} left input", text => node.Left = text), 5));
                row.Children.Add(MeasurementBook.Cell(Input(node.Right, $"{name} right input", text => node.Right = text), 6));
                if (editable)
                {
                    var remove = new Button { MinWidth = CarbonDesktop.CompactControlHeight, MinHeight = CarbonDesktop.CompactControlHeight,
                        Padding = new Thickness(CarbonDesktop.CommandGap) };
                    CarbonActionIcons.SetMeasurementIcon(remove, true, $"Remove node {name}");
                    remove.Click += (_, _) => { nodes.Remove(node); Draw(); };
                    row.Children.Add(MeasurementBook.Cell(remove, 7));
                }
                table.Children.Add(row);
            }
        }
        Draw();
        page.Children.Add(Wide(table, 900));

        AssemblyGraph Candidate() => new(1, nodes.Select(node => node.ToNode()).ToArray(), output.Text.Trim());
        IReadOnlyList<AssemblyValue> Evaluate(AssemblyGraph graph)
        {
            var values = AssemblyCalculator.Evaluate(graph);
            var final = values.Single(value => value.Id == graph.Output);
            if (final.Unit != unit) throw new ArgumentException($"The assembly output must use {unit}.");
            return values;
        }
        void Preview()
        {
            var graph = Candidate();
            var values = Evaluate(graph);
            result.Children.Clear();
            result.Children.Add(SectionHeading("Calculated values"));
            foreach (var value in values)
                result.Children.Add(Label($"{value.Name}{(value.Id == graph.Output ? " (output)" : "")} · {value.Value.ToString("0.####", CultureInfo.InvariantCulture)} {value.Unit}"));
            var final = values.Single(value => value.Id == graph.Output);
            message.Text = $"Output {final.Value.ToString("0.####", CultureInfo.InvariantCulture)} {final.Unit}";
        }
        try { Preview(); }
        catch (Exception error) when (error is ArgumentException or OverflowException) { message.Text = error.Message; }

        var commands = new List<Button>
        {
            Action("Preview", () => { Preview(); return Task.CompletedTask; })
        };
        if (editable)
        {
            commands.Add(Action("Add node", () =>
            {
                nodes.Add(new AssemblyNodeModel(new($"n{Guid.NewGuid():N}"[..9], "Input", "Input", "m", 0)));
                Draw();
                return Task.CompletedTask;
            }));
            commands.Add(Action("Import template…", async () =>
            {
                var file = await PickOpen(".estiasm");
                if (file is null) return;
                var loaded = DefinitionExchange.ImportAssembly(file);
                if (AssemblyCalculator.Evaluate(loaded).Single(value => value.Id == loaded.Output).Unit != unit)
                    throw new ArgumentException("The template output unit differs from the work item.");
                nodes.Clear();
                nodes.AddRange(loaded.Nodes.Select(node => new AssemblyNodeModel(node)));
                output.Text = loaded.Output;
                Draw();
                Preview();
            }));
        }
        commands.Add(Action("Export template…", async () =>
        {
            var graph = Candidate();
            var file = await PickSave(".estiasm", "ESTI assembly", $"{item.Description} assembly");
            if (file is null) return;
            DefinitionExchange.ExportAssembly(file, graph);
            ReportStatus("Assembly template exported.");
        }));
        page.Children.Add(Actions([.. commands]));
        page.Children.Add(message);
        page.Children.Add(result);

        if (!editable) return;
        var buttons = new List<Button>
        {
            Action("Cancel", () => { ShowDraft(estimate, item.Id); return Task.CompletedTask; })
        };
        if (item.Assembly is not null)
            buttons.Add(Action("Remove assembly", async () =>
            {
                var confirm = new ContentDialog { XamlRoot = ShellRoot.XamlRoot, Title = "Remove the assembly and its generated measurement row?",
                    Content = new TextBlock { Text = AssemblyImpact.OfRemoving(item).Describe(), TextWrapping = TextWrapping.Wrap },
                    PrimaryButtonText = "Remove", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close };
                if (await ShowDialogAsync(confirm) != ContentDialogResult.Primary) return;
                Save(item with { Assembly = null, Rows = item.Rows.Where(row => !row.AssemblyOutput).ToArray() }, "Assembly removed.");
            }));
        buttons.Add(Action("Apply assembly", () =>
        {
            var graph = Candidate();
            Evaluate(graph);
            var rows = item.Rows.ToList();
            if (rows.All(row => !row.AssemblyOutput))
                rows.Add(new MeasurementRow(Guid.NewGuid().ToString("N"), "Assembly output", false, "1", "", "", "", "", "") { AssemblyOutput = true });
            Save(item with { Assembly = graph, Rows = rows }, "Assembly applied.");
            return Task.CompletedTask;
        }, true));
        SetFormActions([.. buttons]);

        void Save(DraftItem updated, string status)
        {
            workbook.SaveDraft(path, owner.Id, estimate.Id,
                draft with { Items = draft.Items.Select(entry => entry.Id == item.Id ? updated : entry).ToArray() });
            ShowDraft(estimate, item.Id, focusWorkItem: true);
            ReportStatus(status);
        }
    }
}
