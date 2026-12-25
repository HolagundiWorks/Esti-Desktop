using System.Text.Json;
using Esti.Domain;

namespace Esti.Infrastructure;

/// <summary>The company's saved chains of linked items, one JSON file in its folder.</summary>
public sealed class LinkChainStore(string path)
{
    public const int Maximum = 200;

    public IReadOnlyList<LinkChain> Read()
    {
        if (!File.Exists(path)) return [];
        try { return (JsonSerializer.Deserialize<LinkChain[]>(File.ReadAllBytes(path)) ?? []).Select(LinkChain.Checked).ToArray(); }
        catch (Exception error) when (error is JsonException or ArgumentException)
        {
            throw new InvalidDataException("The saved chains cannot be read.", error);
        }
    }

    public void Save(LinkChain chain)
    {
        var chains = Read();
        if (chains.Any(item => item.Name.Equals(chain.Name, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("Another chain has this name.");
        if (chains.Count >= Maximum) throw new InvalidOperationException($"Up to {Maximum} chains can be saved.");
        Write(chains.Append(LinkChain.Checked(chain)));
    }

    public void Delete(string name) => Write(Read().Where(item => item.Name != name));

    // Written beside and moved over, so a failed write leaves the earlier list.
    private void Write(IEnumerable<LinkChain> chains)
    {
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllBytes(temporary, JsonSerializer.SerializeToUtf8Bytes(chains.OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase).ToArray()));
            File.Move(temporary, path, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }
}