namespace Esti.Domain;

public sealed record AssemblyNode(string Id, string Name, string Operation, string Unit, decimal Value,
    string? Left = null, string? Right = null);
public sealed record AssemblyGraph(int Version, IReadOnlyList<AssemblyNode> Nodes, string Output)
{
    public static AssemblyGraph Wall(string template) => new(1,
        template == "masonry" ?
        [
            new("length","Length","Input","m",12),
            new("height","Height","Input","m",3),
            new("thickness","Thickness","Input","m",.23m),
            new("area","Face area","Multiply","m²",0,"length","height"),
            new("gross","Gross volume","Multiply","m³",0,"area","thickness"),
            new("opening","Opening volume","Input","m³",.8694m),
            new("net","Net volume","Subtract","m³",0,"gross","opening")
        ] :
        [
            new("length","Length","Input","m",12),
            new("height","Height","Input","m",3),
            new("gross","Face area","Multiply","m²",0,"length","height"),
            new("opening","Opening area","Input","m²",3.78m),
            new("net","Net area","Subtract","m²",0,"gross","opening")
        ],"net");
}

public sealed record AssemblyValue(string Id, string Name, string Unit, decimal Value);

public static class AssemblyCalculator
{
    private static readonly Dictionary<string,int> LengthPowers = new()
    {
        ["scalar"]=0, ["m"]=1, ["m²"]=2, ["m³"]=3
    };

    public static IReadOnlyList<AssemblyValue> Evaluate(AssemblyGraph graph)
        => new AssemblyEvaluation().Evaluate(graph);

    public sealed class AssemblyEvaluation
    {
        private sealed record Cached(AssemblyNode Node, AssemblyValue? Left, AssemblyValue? Right, AssemblyValue Result);
        private Dictionary<string,Cached> cache = new(StringComparer.Ordinal);

        public IReadOnlyList<AssemblyValue> Evaluate(AssemblyGraph graph)
        {
            var updated = new Dictionary<string,Cached>(StringComparer.Ordinal);
            var values = EvaluateCore(graph,Resolve);
            cache = updated;
            return values;

            AssemblyValue Resolve(AssemblyNode node, AssemblyValue? left, AssemblyValue? right, Func<decimal> compute)
            {
                if (cache.TryGetValue(node.Id,out var entry) && entry.Node == node && entry.Left == left && entry.Right == right)
                {
                    updated[node.Id] = entry;
                    return entry.Result;
                }
                var value = new AssemblyValue(node.Id,node.Name,node.Unit,compute());
                updated[node.Id] = new(node,left,right,value);
                return value;
            }
        }
    }

    private static IReadOnlyList<AssemblyValue> EvaluateCore(AssemblyGraph graph,
        Func<AssemblyNode,AssemblyValue?,AssemblyValue?,Func<decimal>,AssemblyValue> resolve)
    {
        if (graph.Version != 1 || graph.Nodes is not { Count: >= 1 and <= 256 } || string.IsNullOrWhiteSpace(graph.Output))
            throw new ArgumentException("Select a supported graph version with 1 to 256 nodes.");
        var nodes = new Dictionary<string,AssemblyNode>(StringComparer.Ordinal);
        foreach (var node in graph.Nodes)
            if (node is null || string.IsNullOrWhiteSpace(node.Id) || string.IsNullOrWhiteSpace(node.Name) ||
                node.Unit is null || !LengthPowers.ContainsKey(node.Unit) || !nodes.TryAdd(node.Id,node))
                throw new ArgumentException("Every node needs a unique ID, a name and a supported port unit.");
        var active = new HashSet<string>(StringComparer.Ordinal);
        var values = new Dictionary<string,AssemblyValue>(StringComparer.Ordinal);
        var ordered = new List<AssemblyValue>();
        foreach (var node in graph.Nodes) Visit(node.Id);
        if (!values.TryGetValue(graph.Output,out var output) || output.Value < 0)
            throw new ArgumentException("Choose an existing output node with a nonnegative quantity.");
        return ordered;

        AssemblyValue Visit(string? id)
        {
            if (id is null || !nodes.TryGetValue(id,out var node))
                throw new ArgumentException($"Missing graph node {id}.");
            if (values.TryGetValue(id,out var existing)) return existing;
            if (!active.Add(id)) throw new ArgumentException($"Circular graph dependency at {id}.");
            AssemblyValue value;
            if (node.Operation == "Input")
            {
                if (node.Left is not null || node.Right is not null)
                    throw new ArgumentException($"Input {node.Name} cannot have incoming connections.");
                value = resolve(node,null,null,() => node.Value);
            }
            else
            {
                var left = Visit(node.Left);
                var right = Visit(node.Right);
                var a = LengthPowers[left.Unit];
                var b = LengthPowers[right.Unit];
                var outputPower = LengthPowers[node.Unit];
                value = resolve(node,left,right,() => node.Operation switch
                {
                    "Add" when a == b && a == outputPower => left.Value + right.Value,
                    "Subtract" when a == b && a == outputPower => left.Value - right.Value,
                    "Multiply" when a + b == outputPower => left.Value * right.Value,
                    "Divide" when a - b == outputPower && right.Value != 0 => left.Value / right.Value,
                    "Divide" when right.Value == 0 => throw new ArgumentException($"Division by zero at {node.Name}."),
                    _ => throw new ArgumentException($"Incompatible input and output ports at {node.Name}.")
                });
            }
            active.Remove(id);
            values.Add(id,value);
            ordered.Add(value);
            return value;
        }
    }
}
