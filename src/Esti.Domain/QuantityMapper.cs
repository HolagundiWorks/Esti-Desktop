namespace Esti.Domain;

public enum MapperKind { Number, Measured, Add, Subtract, Multiply, Divide, Waste, Output }

/// <param name="Unit">For a number node; an empty unit is a plain number.</param>
/// <param name="Value">The number, or the waste percentage.</param>
/// <param name="ItemId">The item a measured node reads, or an output node fills.</param>
public sealed record MapperNode(string Id, MapperKind Kind, double X, double Y, string Unit = "", decimal Value = 0,
    string? ItemId = null, string Label = "");

/// <summary>A wire from one node's result into an input port of another.</summary>
public sealed record MapperWire(string From, string To, int Port);

public sealed record MapperGraph(int Version, IReadOnlyList<MapperNode> Nodes, IReadOnlyList<MapperWire> Wires)
{
    public static MapperGraph Empty { get; } = new(1, [], []);
}

/// <summary>A node's result, or why it has none.</summary>
public sealed record MapperValue(decimal? Value, string Unit, string? Error = null);

/// <summary>
/// The quantity mapper: a node graph that turns numbers and measured items into the quantities of an estimate's items.
/// Units travel with the values, so an input of the wrong kind is refused. Output nodes fill measurement rows.
/// </summary>
public static class QuantityMapper
{
    public const int MaximumNodes = 500;
    public static IReadOnlyList<string> Units { get; } = ["", "m", "m²", "m³", "kg", "kg/m", "each"];

    /// <summary>Fixed input ports of a node. Add and multiply take any number of wires on their single port.</summary>
    public static int Ports(MapperKind kind) => kind switch
    {
        MapperKind.Number or MapperKind.Measured => 0,
        MapperKind.Subtract or MapperKind.Divide => 2,
        _ => 1
    };

    public static bool TakesMany(MapperKind kind) => kind is MapperKind.Add or MapperKind.Multiply;

    public static MapperGraph Connect(MapperGraph graph, string from, string to, int port)
    {
        var source = graph.Nodes.FirstOrDefault(node => node.Id == from);
        var target = graph.Nodes.FirstOrDefault(node => node.Id == to);
        if (source is null || target is null || source.Kind == MapperKind.Output || port < 0 || port >= Ports(target.Kind))
            throw new ArgumentException("Connect a node's output to another node's input.");
        if (from == to || Feeds(graph, to, from, []))
            throw new ArgumentException("That wire would make the calculation go round in a circle.");
        var wires = graph.Wires.Where(wire => wire.To != to || (TakesMany(target.Kind) ? wire.From != from : wire.Port != port))
            .Append(new MapperWire(from, to, port)).ToArray();
        return graph with { Wires = wires };
    }

    private static bool Feeds(MapperGraph graph, string from, string to, HashSet<string> seen) =>
        from == to || seen.Add(from) && graph.Wires.Any(wire => wire.From == from && Feeds(graph, wire.To, to, seen));

    public static IReadOnlyDictionary<string, MapperValue> Evaluate(MapperGraph graph, IReadOnlyList<DraftItem> items)
    {
        if (graph.Version != 1 || graph.Nodes.Count > MaximumNodes
            || graph.Nodes.Select(node => node.Id).Distinct().Count() != graph.Nodes.Count)
            throw new ArgumentException($"A mapper holds up to {MaximumNodes} nodes with unique identifiers.");
        var nodes = graph.Nodes.ToDictionary(node => node.Id);
        var byItem = items.ToDictionary(item => item.Id);
        var filled = graph.Nodes.Where(node => node.Kind == MapperKind.Output && node.ItemId is not null
            && graph.Wires.Any(wire => wire.To == node.Id)).Select(node => node.ItemId!).ToHashSet();
        var values = new Dictionary<string, MapperValue>();
        var active = new HashSet<string>();
        foreach (var node in graph.Nodes) Visit(node);
        return values;

        MapperValue Visit(MapperNode node)
        {
            if (values.TryGetValue(node.Id, out var known)) return known;
            if (!active.Add(node.Id)) return new(null, "", "The wires go round in a circle.");
            MapperValue result;
            try { result = Compute(node); }
            catch (OverflowException) { result = new(null, "", "The result is too large."); }
            active.Remove(node.Id);
            return values[node.Id] = result;
        }

        MapperValue Compute(MapperNode node)
        {
            MapperValue Fail(string why) => new(null, "", why);
            if (node.Kind == MapperKind.Number)
                return Units.Contains(node.Unit) && node.Value >= 0 ? new(node.Value, node.Unit) : Fail("Enter a number that is not negative.");
            if (node.Kind == MapperKind.Measured)
            {
                if (node.ItemId is null || !byItem.TryGetValue(node.ItemId, out var item)) return Fail("Choose an item.");
                // An item that follows a mapped one would change after it was read.
                for (var (walk, steps) = (item, 0); walk is not null && steps <= items.Count; steps++,
                     walk = walk.Link is { } link ? byItem.GetValueOrDefault(link.SourceItemId) : null)
                    if (filled.Contains(walk.Id)) return Fail("This item is filled by the mapper. Wire from its calculation instead.");
                var net = MeasurementCalculator.Calculate(item).Net;
                return net is { } measured ? new(measured, MeasurementTemplate.Find(item.Template).Unit)
                    : Fail("The item has no complete measurement.");
            }
            var wires = graph.Wires.Where(wire => wire.To == node.Id && nodes.ContainsKey(wire.From)).OrderBy(wire => wire.Port).ToArray();
            var needed = TakesMany(node.Kind) ? 1 : Ports(node.Kind);
            if (wires.Length < needed) return Fail("Connect its input.");
            var inputs = wires.Select(wire => Visit(nodes[wire.From])).ToArray();
            if (inputs.Any(input => input.Value is null)) return Fail("An input has no value.");
            var (first, unit) = (inputs[0].Value!.Value, inputs[0].Unit);
            switch (node.Kind)
            {
                case MapperKind.Add:
                    return inputs.All(input => input.Unit == unit) ? new(inputs.Sum(input => input.Value!.Value), unit)
                        : Fail("Add values of one unit only.");
                case MapperKind.Subtract:
                    return inputs[1].Unit == unit ? new(first - inputs[1].Value!.Value, unit) : Fail("Subtract values of one unit only.");
                case MapperKind.Multiply:
                    foreach (var input in inputs.Skip(1))
                    {
                        if (Product(unit, input.Unit) is not { } next) return Fail($"Cannot multiply {Name(unit)} by {Name(input.Unit)}.");
                        (first, unit) = (first * input.Value!.Value, next);
                    }
                    return new(first, unit);
                case MapperKind.Divide:
                    if (inputs[1].Value == 0) return Fail("Division by zero.");
                    return Quotient(unit, inputs[1].Unit) is { } divided ? new(first / inputs[1].Value!.Value, divided)
                        : Fail($"Cannot divide {Name(unit)} by {Name(inputs[1].Unit)}.");
                case MapperKind.Waste:
                    return node.Value >= 0 ? new(first * (1 + node.Value / 100), unit) : Fail("Waste cannot be negative.");
                default:
                    if (node.ItemId is null || !byItem.TryGetValue(node.ItemId, out var target)) return Fail("Choose an item.");
                    var want = MeasurementTemplate.Find(target.Template).Unit;
                    if (unit != want && !(want == "each" && unit == "")) return Fail($"The item needs {Name(want)}, not {Name(unit)}.");
                    return first >= 0 ? new(first, want) : Fail("A quantity cannot be negative.");
            }
        }
    }

    /// <summary>
    /// Writes the rows that output nodes give. A wired output without a value leaves a row that reports itself; an
    /// unwired output adds nothing.
    /// </summary>
    public static IReadOnlyList<DraftItem> Apply(MapperGraph graph, IReadOnlyList<DraftItem> items)
    {
        var values = Evaluate(graph, items);
        var outputs = graph.Nodes.Where(node => node.Kind == MapperKind.Output && graph.Wires.Any(wire => wire.To == node.Id))
            .ToLookup(node => node.ItemId);
        return items.Select(item => item with
        {
            Rows = item.Rows.Where(row => row.MappedFrom is null || row.LinkedFrom is not null)
                .Concat(outputs[item.Id].Select(node => new MeasurementRow($"M-{node.Id}",
                    node.Label.Length > 0 ? node.Label : "Quantity mapper", false, "1", "", "", "", "", "")
                    { MappedFrom = node.Id, MappedQuantity = values[node.Id].Value }))
                .ToArray()
        }).ToArray();
    }

    public static string Name(string unit) => unit.Length == 0 ? "a plain number" : unit;

    private static bool Plain(string unit) => unit is "" or "each";

    private static string? Product(string a, string b)
    {
        if (Plain(a)) return b;
        if (Plain(b)) return a;
        return (a, b) switch
        {
            ("m", "m") => "m²",
            ("m", "m²") or ("m²", "m") => "m³",
            ("m", "kg/m") or ("kg/m", "m") => "kg",
            _ => null
        };
    }

    private static string? Quotient(string a, string b)
    {
        if (Plain(b)) return a;
        if (a == b) return "";
        return (a, b) switch
        {
            ("m²", "m") => "m",
            ("m³", "m") => "m²",
            ("m³", "m²") => "m",
            _ => null
        };
    }
}
