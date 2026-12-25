namespace Esti.Domain;

// Saved as numbers: add new kinds at the end.
public enum MapperKind { Number, Measured, Add, Subtract, Multiply, Divide, Waste, Output, Wall, Slab, Column, Opening, Deduct, Drawing, Linked, Input }

/// <param name="Unit">For a number node; an empty unit is a plain number.</param>
/// <param name="Value">The number, or the waste percentage.</param>
/// <param name="ItemId">The item a measured node reads, or an output node fills.</param>
public sealed record MapperNode(string Id, MapperKind Kind, double X, double Y, string Unit = "", decimal Value = 0,
    string? ItemId = null, string Label = "")
{
    /// <summary>An opening's width and height in metres.</summary>
    public decimal Width { get; init; }
    public decimal Height { get; init; }
    /// <summary>A plaster deduction's faces and opening rule.</summary>
    public int Faces { get; init; } = 1;
    public LinkOpenings Rule { get; init; }
    /// <summary>A drawing node's source. Its value and unit hold what was last measured there.</summary>
    public string? DrawingId { get; init; }
    public string DrawingHash { get; init; } = "";
    public string Layer { get; init; } = "";
    public string Measure { get; init; } = "Length";
    public string DrawingUnit { get; init; } = "";
    /// <summary>The item description a node in a saved group looks for.</summary>
    public string ItemHint { get; init; } = "";
    /// <summary>In a mapped item's definition, the rate list work an output adds to an estimate.</summary>
    public MappedSource? Source { get; init; }
}

/// <summary>A wire from one of a node's results into an input port of another.</summary>
public sealed record MapperWire(string From, string To, int Port, int FromPort = 0);

/// <summary>A set of wired nodes kept by name, to be dropped into any estimate.</summary>
public sealed record MapperGroup(string Name, IReadOnlyList<MapperNode> Nodes, IReadOnlyList<MapperWire> Wires);

public sealed record MapperGraph(int Version, IReadOnlyList<MapperNode> Nodes, IReadOnlyList<MapperWire> Wires)
{
    public static MapperGraph Empty { get; } = new(1, [], []);
    /// <summary>The mapped items an estimate uses, each with its own copy of the definition and its dimension rows.</summary>
    public IReadOnlyList<MappedUse> Uses { get; init; } = [];
}

public enum MappedSourceKind { Sor, Market, Own }

/// <summary>Where an output's item and rate come from: a PWD work (by row), a market item (by code) or a description of your own.</summary>
public sealed record MappedSource(MappedSourceKind Kind, string Key, string Description, string Unit, RateType RateType = RateType.Complete);

/// <summary>
/// An item made of related items: a flow from dimension inputs to rate list works, defined once and used in any estimate.
/// </summary>
public sealed record MappedItem(string Id, string Name, MapperGraph Graph)
{
    public IReadOnlyList<MapperNode> Inputs => Graph.Nodes.Where(node => node.Kind == MapperKind.Input).OrderBy(node => node.Y).ThenBy(node => node.X).ToArray();
    public IReadOnlyList<MapperNode> Outputs => Graph.Nodes.Where(node => node.Kind == MapperKind.Output && node.Source is not null
        && Graph.Wires.Any(wire => wire.To == node.Id)).OrderBy(node => node.Y).ThenBy(node => node.X).ToArray();
}

/// <param name="Nos">How many of this row, as typed.</param>
/// <param name="Values">What was typed for each input, keyed by the input node.</param>
public sealed record MappedRow(string Id, string Location, string Nos, IReadOnlyDictionary<string, string> Values);

public sealed record MappedUse(string Id, MappedItem Item, IReadOnlyList<MappedRow> Rows)
{
    /// <summary>The estimate item an output of this use fills.</summary>
    public string ItemId(MapperNode output) => $"{Id}:{output.Id}";
}

/// <summary>A node's result, or why it has none.</summary>
public sealed record MapperValue(decimal? Value, string Unit, string? Error = null)
{
    /// <summary>The second result of a wall, slab or column.</summary>
    public MapperValue? Second { get; init; }
    public IReadOnlyList<(decimal Area, decimal Count)> Openings { get; init; } = [];
}

/// <summary>
/// The quantity mapper: a node graph that turns numbers and measured items into the quantities of an estimate's items.
/// Units travel with the values, so an input of the wrong kind is refused. Output nodes fill measurement rows.
/// </summary>
public static class QuantityMapper
{
    public const int MaximumNodes = 500;
    public static IReadOnlyList<string> Units { get; } = ["", "m", "m²", "m³", "kg", "kg/m", "each"];
    public const string Opening = "openings";
    public static IReadOnlyList<string> OutputUnits { get; } = ["m", "m²", "m³", "kg", "each"];

    /// <summary>The names of a node's input ports.</summary>
    public static IReadOnlyList<string> Inputs(MapperKind kind) => kind switch
    {
        MapperKind.Number or MapperKind.Measured or MapperKind.Drawing or MapperKind.Opening or MapperKind.Input => [],
        MapperKind.Subtract => ["From", "Take"],
        MapperKind.Divide => ["Divide", "By"],
        MapperKind.Wall => ["Length", "Height", "Thickness", "Openings"],
        MapperKind.Slab => ["Length", "Breadth", "Thickness"],
        MapperKind.Column => ["Length", "Breadth", "Height"],
        MapperKind.Deduct => ["Face area", "Openings"],
        _ => ["In"]
    };

    /// <summary>The names of a node's results.</summary>
    public static IReadOnlyList<string> Results(MapperKind kind) => kind switch
    {
        MapperKind.Output => [],
        MapperKind.Wall => ["Face area", "Volume"],
        MapperKind.Slab => ["Area", "Volume"],
        MapperKind.Column => ["Shuttering", "Volume"],
        _ => ["Out"]
    };

    public static int Ports(MapperKind kind) => Inputs(kind).Count;

    /// <summary>Ports that any number of wires may join.</summary>
    public static bool TakesMany(MapperKind kind, int port) =>
        kind is MapperKind.Add or MapperKind.Multiply || kind == MapperKind.Wall && port == 3 || kind == MapperKind.Deduct && port == 1;

    public static MapperGraph Connect(MapperGraph graph, string from, string to, int port, int fromPort = 0)
    {
        var source = graph.Nodes.FirstOrDefault(node => node.Id == from);
        var target = graph.Nodes.FirstOrDefault(node => node.Id == to);
        if (source is null || target is null || fromPort < 0 || fromPort >= Results(source.Kind).Count || port < 0 || port >= Ports(target.Kind))
            throw new ArgumentException("Connect a node's output to another node's input.");
        if (from == to || Feeds(graph, to, from, []))
            throw new ArgumentException("That wire would make the calculation go round in a circle.");
        var wires = graph.Wires.Where(wire => wire.To != to || wire.Port != port
                || TakesMany(target.Kind, port) && (wire.From != from || wire.FromPort != fromPort))
            .Append(new MapperWire(from, to, port, fromPort)).ToArray();
        return graph with { Wires = wires };
    }

    private static bool Feeds(MapperGraph graph, string from, string to, HashSet<string> seen) =>
        from == to || seen.Add(from) && graph.Wires.Any(wire => wire.From == from && Feeds(graph, wire.To, to, seen));

    public static IReadOnlyDictionary<string, MapperValue> Evaluate(MapperGraph graph, IReadOnlyList<DraftItem> items,
        IReadOnlyDictionary<string, MapperValue>? typed = null)
    {
        if (graph.Version is < 1 or > 3 || graph.Nodes.Count > MaximumNodes
            || graph.Nodes.Select(node => node.Id).Distinct().Count() != graph.Nodes.Count)
            throw new ArgumentException($"A mapper holds up to {MaximumNodes} nodes with unique identifiers.");
        var nodes = graph.Nodes.ToDictionary(node => node.Id);
        var byItem = items.ToDictionary(item => item.Id);
        var filled = graph.Nodes.Where(node => node.Kind == MapperKind.Output && node.ItemId is not null
            && graph.Wires.Any(wire => wire.To == node.Id)).Select(node => node.ItemId!)
            .Concat(graph.Uses.SelectMany(use => use.Item.Outputs.Select(use.ItemId))).ToHashSet();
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
            static MapperValue Fail(string why) => new(null, "", why);
            if (node.Kind == MapperKind.Number)
                return Units.Contains(node.Unit) && node.Value >= 0 ? new(node.Value, node.Unit) : Fail("Enter a number that is not negative.");
            if (node.Kind == MapperKind.Input)
                return typed is not null && typed.TryGetValue(node.Id, out var given) ? given
                    : node.Unit == Opening ? new(0, Opening) : Units.Contains(node.Unit) ? new(node.Value, node.Unit) : Fail("Choose a unit.");
            if (node.Kind == MapperKind.Drawing)
                return node.DrawingId is not null && node.Value > 0 ? new(node.Value, node.Unit) : Fail("Choose a drawing, its units and a layer.");
            if (node.Kind == MapperKind.Opening)
            {
                if (node.Width <= 0 || node.Height <= 0 || node.Value <= 0) return Fail("Enter width, height and number.");
                var one = node.Width * node.Height;
                return new(one * node.Value, Opening) { Openings = [(one, node.Value)] };
            }
            if (node.Kind == MapperKind.Measured) return Read(node);

            var wires = graph.Wires.Where(wire => wire.To == node.Id && nodes.ContainsKey(wire.From)).OrderBy(wire => wire.Port).ToArray();
            var inputs = wires.Select(wire =>
            {
                var source = Visit(nodes[wire.From]);
                return (wire.Port, Value: wire.FromPort == 0 ? source : source.Second ?? Fail("An input has no value."));
            }).ToArray();
            // A linked node shows what its item follows; the wire into it is only the picture of that.
            if (node.Kind == MapperKind.Linked) return Read(node);
            if (inputs.Any(input => input.Value.Value is null)) return Fail("An input has no value.");

            MapperValue? At(int port) => inputs.Where(input => input.Port == port).Select(input => input.Value).FirstOrDefault();
            IReadOnlyList<(decimal Area, decimal Count)>? OpeningsAt(int port)
            {
                var joined = inputs.Where(input => input.Port == port).Select(input => input.Value).ToArray();
                return joined.All(value => value.Unit == Opening) ? joined.SelectMany(value => value.Openings).ToArray() : null;
            }

            if (node.Kind is MapperKind.Wall or MapperKind.Slab or MapperKind.Column) return Solid(node.Kind, At, OpeningsAt);
            if (node.Kind == MapperKind.Deduct)
            {
                if (At(0) is not { } face) return Fail("Connect the face area.");
                if (face.Unit != "m²") return Fail($"The face area needs m², not {Name(face.Unit)}.");
                if (OpeningsAt(1) is not { } openings) return Fail("Wire opening nodes into Openings.");
                if (node.Faces is not (1 or 2)) return Fail("Choose one face or both faces.");
                var net = face.Value!.Value * node.Faces
                    - openings.Sum(item => item.Area * item.Count * LinkedQuantities.OpeningFactor(item.Area, node.Faces, node.Rule));
                return net >= 0 ? new(net, "m²") : Fail("The openings are larger than the area.");
            }

            var needed = TakesMany(node.Kind, 0) ? 1 : Ports(node.Kind);
            if (inputs.Length < needed) return Fail("Connect its input.");
            var (first, unit) = (inputs[0].Value.Value!.Value, inputs[0].Value.Unit);
            switch (node.Kind)
            {
                case MapperKind.Add:
                    return inputs.All(input => input.Value.Unit == unit) ? new(inputs.Sum(input => input.Value.Value!.Value), unit)
                        : Fail("Add values of one unit only.");
                case MapperKind.Subtract:
                    return inputs[1].Value.Unit == unit ? new(first - inputs[1].Value.Value!.Value, unit) : Fail("Subtract values of one unit only.");
                case MapperKind.Multiply:
                    foreach (var input in inputs.Skip(1))
                    {
                        if (Product(unit, input.Value.Unit) is not { } next) return Fail($"Cannot multiply {Name(unit)} by {Name(input.Value.Unit)}.");
                        (first, unit) = (first * input.Value.Value!.Value, next);
                    }
                    return new(first, unit);
                case MapperKind.Divide:
                    var by = inputs[1].Value;
                    if (by.Value == 0) return Fail("Division by zero.");
                    return Quotient(unit, by.Unit) is { } divided ? new(first / by.Value!.Value, divided)
                        : Fail($"Cannot divide {Name(unit)} by {Name(by.Unit)}.");
                case MapperKind.Waste:
                    return node.Value >= 0 ? new(first * (1 + node.Value / 100), unit) : Fail("Waste cannot be negative.");
                default:
                    string want;
                    if (node.ItemId is not null && byItem.TryGetValue(node.ItemId, out var target)) want = MeasurementTemplate.Find(target.Template).Unit;
                    else if (node.Source is { } source) want = source.Unit;
                    else return Fail("Choose an item.");
                    if (unit != want && !(want == "each" && unit == "")) return Fail($"The item needs {Name(want)}, not {Name(unit)}.");
                    return first >= 0 ? new(first, want) : Fail("A quantity cannot be negative.");
            }
        }

        MapperValue Read(MapperNode node)
        {
            static MapperValue Fail(string why) => new(null, "", why);
            if (node.ItemId is null || !byItem.TryGetValue(node.ItemId, out var item)) return Fail("Choose an item.");
            // An item that follows a mapped one would change after it was read.
            for (var (walk, steps) = (item, 0); walk is not null && steps <= items.Count; steps++,
                 walk = walk.Link is { } link ? byItem.GetValueOrDefault(link.SourceItemId) : null)
                if (filled.Contains(walk.Id)) return Fail("This item is filled by the mapper. Wire from its calculation instead.");
            return MeasurementCalculator.Calculate(item).Net is { } measured ? new(measured, MeasurementTemplate.Find(item.Template).Unit)
                : Fail("The item has no complete measurement.");
        }
    }

    // Walls, slabs and columns: an area and a volume from three sizes in metres.
    private static MapperValue Solid(MapperKind kind, Func<int, MapperValue?> at,
        Func<int, IReadOnlyList<(decimal Area, decimal Count)>?> openingsAt)
    {
        static MapperValue Fail(string why) => new(null, "", why);
        var names = Inputs(kind);
        var sizes = new decimal?[3];
        for (var port = 0; port < 3; port++)
        {
            if (at(port) is not { } size) continue;
            if (size.Unit != "m" || size.Value <= 0) return Fail($"{names[port]} needs a size in m.");
            sizes[port] = size.Value;
        }
        if (sizes[0] is not { } length || sizes[1] is not { } other)
            return Fail($"Connect {names[0].ToLowerInvariant()} and {names[1].ToLowerInvariant()}.");
        var openings = kind == MapperKind.Wall ? openingsAt(3) : [];
        if (openings is null) return Fail("Wire opening nodes into Openings.");
        var third = sizes[2];
        if (kind == MapperKind.Column)
            return third is { } height ? new(2 * (length + other) * height, "m²") { Second = new(length * other * height, "m³") }
                : Fail("Connect the height.");
        var area = length * other;
        // Masonry loses every opening in full; plaster rules are applied by a deduction node.
        var solid = area - openings.Sum(item => item.Area * item.Count);
        var volume = third is not { } thickness ? Fail("Connect the thickness.")
            : solid < 0 ? Fail("The openings are larger than the wall.") : new MapperValue(solid * thickness, "m³");
        return new(area, "m²") { Second = volume };
    }

    /// <summary>The nodes wired to one node, directly or through others, without what belongs to this estimate or project.</summary>
    public static MapperGroup Group(MapperGraph graph, string nodeId, string name, IReadOnlyList<DraftItem> items)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Name the group.");
        var ids = new HashSet<string> { nodeId };
        for (var grew = true; grew;)
        {
            grew = false;
            foreach (var wire in graph.Wires.Where(wire => ids.Contains(wire.From) != ids.Contains(wire.To)))
                grew |= ids.Add(wire.From) | ids.Add(wire.To);
        }
        var chosen = graph.Nodes.Where(node => ids.Contains(node.Id)).ToArray();
        if (chosen.Length < 2) throw new ArgumentException("Select a node that is wired to others.");
        var (left, top) = (chosen.Min(node => node.X), chosen.Min(node => node.Y));
        var descriptions = items.ToDictionary(item => item.Id, item => item.Description);
        return new(name.Trim(), chosen.Select(node => node with
        {
            X = node.X - left, Y = node.Y - top, ItemId = null,
            ItemHint = node.ItemId is { } id && descriptions.TryGetValue(id, out var text) ? text : node.ItemHint,
            DrawingId = null, DrawingHash = "", Value = node.Kind == MapperKind.Drawing ? 0 : node.Value
        }).ToArray(), graph.Wires.Where(wire => ids.Contains(wire.From) && ids.Contains(wire.To)).ToArray());
    }

    /// <summary>
    /// Adds a copy of a group. Its item nodes pick the item of the same description; an item already filled by wires is
    /// left unchosen, so that nothing is counted twice.
    /// </summary>
    public static MapperGraph Insert(MapperGraph graph, MapperGroup group, IReadOnlyList<DraftItem> items, double x, double y)
    {
        if (graph.Nodes.Count + group.Nodes.Count > MaximumNodes) throw new ArgumentException("The mapper is full.");
        var ids = group.Nodes.ToDictionary(node => node.Id, _ => Guid.NewGuid().ToString("N"));
        var filled = graph.Nodes.Where(node => node.Kind == MapperKind.Output && graph.Wires.Any(wire => wire.To == node.Id))
            .Select(node => node.ItemId).ToHashSet();
        var added = group.Nodes.Select(node =>
        {
            var match = items.FirstOrDefault(item => node.ItemHint.Length > 0 && item.Description == node.ItemHint
                && !(node.Kind == MapperKind.Output && (filled.Contains(item.Id) || item.Link is not null)))?.Id;
            if (node.Kind == MapperKind.Output && match is not null) filled.Add(match);
            return node with { Id = ids[node.Id], X = node.X + x, Y = node.Y + y, ItemId = match };
        }).ToArray();
        // The empty box already waiting for an item gives way to the group's.
        var taken = added.Where(node => node.Kind == MapperKind.Output && node.ItemId is not null).Select(node => node.ItemId).ToHashSet();
        var kept = graph.Nodes.Where(node => !(node.Kind == MapperKind.Output && taken.Contains(node.ItemId)
            && !graph.Wires.Any(wire => wire.To == node.Id)));
        return graph with
        {
            Version = 2, Nodes = kept.Concat(added).ToArray(),
            Wires = graph.Wires.Concat(group.Wires.Select(wire => wire with { From = ids[wire.From], To = ids[wire.To] })).ToArray()
        };
    }

    /// <summary>
    /// Adds an item's assembly as named nodes. It is a copy and fills no item: the assembly still gives the item its quantity,
    /// so an output node for the same item would count it twice.
    /// </summary>
    public static MapperGraph OpenAssembly(MapperGraph graph, AssemblyGraph assembly, double x, double y)
    {
        AssemblyCalculator.Evaluate(assembly);
        if (graph.Nodes.Count + assembly.Nodes.Count > MaximumNodes) throw new ArgumentException("The mapper is full.");
        if (assembly.Nodes.FirstOrDefault(node => node.Operation == "Input" && node.Value < 0) is { } negative)
            throw new ArgumentException($"{negative.Name} is negative. Mapper numbers cannot be.");
        var from = assembly.Nodes.ToDictionary(node => node.Id);
        var ids = assembly.Nodes.ToDictionary(node => node.Id, _ => Guid.NewGuid().ToString("N"));
        var columns = new Dictionary<string, int>();
        int Column(string id) => columns.TryGetValue(id, out var known) ? known : columns[id] =
            from[id].Operation == "Input" ? 0 : 1 + Math.Max(Column(from[id].Left!), Column(from[id].Right!));
        var rows = new Dictionary<int, int>();
        var nodes = assembly.Nodes.Select(node =>
        {
            var column = Column(node.Id);
            var row = rows[column] = rows.GetValueOrDefault(column, -1) + 1;
            var input = node.Operation == "Input";
            return new MapperNode(ids[node.Id], input ? MapperKind.Number : Enum.Parse<MapperKind>(node.Operation), x + column * 290, y + row * 180,
                input && node.Unit != "scalar" ? node.Unit : "", input ? node.Value : 0, Label: node.Name);
        }).ToArray();
        var wires = assembly.Nodes.Where(node => node.Operation != "Input").SelectMany(node => new MapperWire[]
        {
            new(ids[node.Left!], ids[node.Id], 0),
            new(ids[node.Right!], ids[node.Id], node.Operation is "Subtract" or "Divide" ? 1 : 0)
        });
        return graph with { Nodes = [.. graph.Nodes, .. nodes], Wires = [.. graph.Wires, .. wires] };
    }

    /// <summary>Shows the existing links as boxes: each followed item, wired to what follows it.</summary>
    public static MapperGraph ShowLinks(MapperGraph graph, IReadOnlyList<DraftItem> items, double x, double y)
    {
        var byId = items.ToDictionary(item => item.Id);
        var nodes = graph.Nodes.ToList();
        var wires = graph.Wires.ToList();
        var row = 0;
        foreach (var item in items) if (item.Link is not null) Box(item, 0);
        return graph with { Version = 2, Nodes = nodes, Wires = wires };

        MapperNode Box(DraftItem item, int depth)
        {
            var linked = item.Link is { } link && byId.ContainsKey(link.SourceItemId);
            var kind = linked ? MapperKind.Linked : MapperKind.Measured;
            if (nodes.FirstOrDefault(node => node.Kind == kind && node.ItemId == item.Id) is { } have) return have;
            var source = linked && depth <= items.Count ? Box(byId[item.Link!.SourceItemId], depth + 1) : null;
            var made = new MapperNode(Guid.NewGuid().ToString("N"), kind, source is null ? x : source.X + 290,
                source is null ? y + row++ * 140 : source.Y + 140 * wires.Count(wire => wire.From == source.Id), ItemId: item.Id);
            nodes.Add(made);
            if (source is not null) wires.Add(new(source.Id, made.Id, 0));
            return made;
        }
    }
    /// <summary>Cells copied from a spreadsheet: lines of tab separated values.</summary>
    public static IReadOnlyList<IReadOnlyList<string>> ReadCells(string text) =>
        text.Replace("\r\n", "\n").Replace('\r', '\n').TrimEnd('\n') is { Length: > 0 } block
            ? block.Split('\n').Select(line => (IReadOnlyList<string>)line.Split('\t').Select(cell => cell.Trim()).ToArray()).ToArray()
            : [];

    /// <summary>Reads openings typed as width × height or width × height × number, separated by semicolons.</summary>
    public static IReadOnlyList<(decimal Area, decimal Count)> ReadOpenings(string text) =>
        text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(entry =>
        {
            var parts = entry.Split(['x', 'X', '×', '*'], StringSplitOptions.TrimEntries);
            decimal Read(int index) => decimal.TryParse(parts[index], System.Globalization.NumberStyles.AllowDecimalPoint,
                System.Globalization.CultureInfo.InvariantCulture, out var value) && value > 0
                ? value : throw new ArgumentException($"Type openings as width x height x number, such as 0.9x2.1x2. \"{entry}\" is not.");
            if (parts.Length is not (2 or 3)) throw new ArgumentException($"Type openings as width x height x number, such as 0.9x2.1x2. \"{entry}\" is not.");
            return (Read(0) * Read(1), parts.Length == 3 ? Read(2) : 1m);
        }).ToArray();

    /// <summary>One row of dimensions run through a mapped item's flow: the count and each output's quantity for one.</summary>
    public static (decimal Nos, IReadOnlyDictionary<string, MapperValue> Values) EvaluateRow(MappedItem item, MappedRow row)
    {
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        decimal Number(string text, string name) => decimal.TryParse(text.Trim(), System.Globalization.NumberStyles.AllowDecimalPoint, culture,
            out var value) ? value : throw new ArgumentException($"Enter {name} as a number.");
        var nos = string.IsNullOrWhiteSpace(row.Nos) ? 1 : Number(row.Nos, "Nos");
        var typed = item.Inputs.ToDictionary(input => input.Id, input =>
        {
            var text = row.Values.GetValueOrDefault(input.Id, "");
            if (input.Unit != Opening) return new MapperValue(Number(text, input.Label), input.Unit);
            var openings = ReadOpenings(text);
            return new MapperValue(openings.Sum(one => one.Area * one.Count), Opening) { Openings = openings };
        });
        return (nos, Evaluate(item.Graph, [], typed));
    }

    /// <summary>Writes the rows of every mapped item an estimate uses into the items it added. A removed item stays removed.</summary>
    public static IReadOnlyList<DraftItem> ApplyUses(IReadOnlyList<MappedUse> uses, IReadOnlyList<DraftItem> items)
    {
        if (uses.Count == 0) return items;
        var rows = new Dictionary<string, List<MeasurementRow>>();
        foreach (var use in uses)
        {
            var outputs = use.Item.Outputs;
            foreach (var output in outputs) rows[use.ItemId(output)] = [];
            foreach (var (row, number) in use.Rows.Select((row, index) => (row, index + 1)))
            {
                var where = row.Location.Length > 0 ? row.Location : $"row {number}";
                decimal nos;
                IReadOnlyDictionary<string, MapperValue> values;
                try { (nos, values) = EvaluateRow(use.Item, row); }
                catch (ArgumentException problem) { throw new ArgumentException($"{use.Item.Name}, {where}: {problem.Message}"); }
                foreach (var output in outputs)
                {
                    var value = values[output.Id];
                    if (value.Value is null) throw new ArgumentException($"{use.Item.Name}, {where}: {output.Source!.Description}: {value.Error}");
                    var id = use.ItemId(output);
                    rows[id].Add(new MeasurementRow($"M-{row.Id}", where, false, nos.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        "", "", "", "", "") { MappedFrom = id, MappedQuantity = value.Value });
                }
            }
        }
        return items.Select(item => rows.TryGetValue(item.Id, out var made)
            ? item with { Rows = item.Rows.Where(row => row.MappedFrom != item.Id).Concat(made).ToArray() } : item).ToArray();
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
