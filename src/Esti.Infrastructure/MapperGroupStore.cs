using System.Text.Json;
using Esti.Domain;

namespace Esti.Infrastructure;

/// <summary>The company's saved mapper groups, one JSON file in its folder.</summary>
public sealed class MapperGroupStore(string path)
{
    public const int Maximum = 200;

    public IReadOnlyList<MapperGroup> Read()
    {
        if (!File.Exists(path)) return [];
        try
        {
            return JsonSerializer.Deserialize<MapperGroup[]>(File.ReadAllBytes(path)) is { } groups
                && groups.All(group => group is { Name: not null, Nodes: not null, Wires: not null })
                ? groups : throw new InvalidDataException("The saved mapper groups cannot be read.");
        }
        catch (JsonException error) { throw new InvalidDataException("The saved mapper groups cannot be read.", error); }
    }

    /// <summary>Saves a group, replacing one of the same name.</summary>
    public void Save(MapperGroup group)
    {
        var groups = Read().Where(item => !item.Name.Equals(group.Name, StringComparison.OrdinalIgnoreCase))
            .Append(group).OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        if (groups.Length > Maximum) throw new InvalidOperationException($"Up to {Maximum} groups can be saved.");
        Write(groups);
    }

    public void Delete(string name) => Write(Read().Where(item => item.Name != name).ToArray());

    /// <summary>Renames a group. A name another group has is refused.</summary>
    public void Rename(string name, string to)
    {
        to = to.Trim();
        if (to.Length == 0) throw new ArgumentException("Enter a group name.");
        var groups = Read();
        if (groups.Any(item => item.Name != name && item.Name.Equals(to, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException($"Another group is named {to}.");
        Write(groups.Select(item => item.Name == name ? item with { Name = to } : item)
            .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase).ToArray());
    }

    private void Write(MapperGroup[] groups)
    {
        // Written beside and moved over, so a failed write leaves the earlier groups.
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllBytes(temporary, JsonSerializer.SerializeToUtf8Bytes(groups));
            File.Move(temporary, path, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }
}
