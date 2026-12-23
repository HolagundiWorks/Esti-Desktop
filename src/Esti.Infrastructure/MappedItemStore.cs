using System.Text.Json;
using Esti.Domain;

namespace Esti.Infrastructure;

/// <summary>The company's mapped items, one JSON file in its folder.</summary>
public sealed class MappedItemStore(string path)
{
    public const int Maximum = 500;

    public IReadOnlyList<MappedItem> Read()
    {
        if (!File.Exists(path)) return [];
        try
        {
            return JsonSerializer.Deserialize<MappedItem[]>(File.ReadAllBytes(path)) is { } items
                && items.All(item => item is { Id: not null, Name: not null, Graph.Nodes: not null, Graph.Wires: not null })
                ? items : throw new InvalidDataException("The mapped items cannot be read.");
        }
        catch (JsonException error) { throw new InvalidDataException("The mapped items cannot be read.", error); }
    }

    public void Save(MappedItem item)
    {
        var name = item.Name.Trim();
        if (name.Length == 0) throw new ArgumentException("Name the mapped item.");
        if (item.Inputs.Count == 0) throw new ArgumentException("Add at least one dimension input.");
        if (item.Inputs.Any(input => string.IsNullOrWhiteSpace(input.Label))) throw new ArgumentException("Name every dimension input.");
        if (item.Outputs.Count == 0) throw new ArgumentException("Wire a calculation into at least one item.");
        var others = Read().Where(other => other.Id != item.Id).ToArray();
        if (others.Any(other => other.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("Another mapped item has this name.");
        if (others.Length >= Maximum) throw new InvalidOperationException($"Up to {Maximum} mapped items can be saved.");
        Write(others.Append(item with { Name = name, Graph = item.Graph with { Version = 3 } }));
    }

    public void Delete(string id) => Write(Read().Where(item => item.Id != id));

    // Written beside and moved over, so a failed write leaves the earlier list.
    private void Write(IEnumerable<MappedItem> items)
    {
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllBytes(temporary, JsonSerializer.SerializeToUtf8Bytes(items.OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase).ToArray()));
            File.Move(temporary, path, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }
}
