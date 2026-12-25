namespace Esti.Domain;

/// <param name="Follows">The position in the chain of the item this one follows, or -1 for the item the chain is added to.</param>
public sealed record LinkChainItem(string Description, string Template, int Follows, int Faces, LinkOpenings Openings);

/// <summary>Linked items saved to be added to another wall or slab, such as plaster and paint on both faces. It holds no quantities or rates.</summary>
public sealed record LinkChain(string Name, bool OnPlan, IReadOnlyList<LinkChainItem> Items)
{
    public const int MaximumItems = 50;

    /// <summary>Everything that follows an item, nearest first.</summary>
    public static LinkChain From(string name, IReadOnlyList<DraftItem> items, string rootId)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Enter a chain name.");
        var root = items.First(item => item.Id == rootId);
        if (root.Link is not null) throw new ArgumentException("Select the measured item the chain starts from.");
        var positions = new Dictionary<string, int> { [rootId] = -1 };
        var chain = new List<LinkChainItem>();
        var waiting = new Queue<string>([rootId]);
        while (waiting.TryDequeue(out var id))
            foreach (var item in items.Where(other => other.Link?.SourceItemId == id))
            {
                if (!positions.TryAdd(item.Id, chain.Count)) continue;
                chain.Add(new(item.Description, item.Template, positions[id], item.Link!.Faces, item.Link.Openings));
                waiting.Enqueue(item.Id);
            }
        if (chain.Count == 0) throw new ArgumentException("Link at least one item before saving the chain.");
        return Checked(new(name.Trim(), LinkedQuantities.OnPlan(root), chain));
    }

    /// <summary>The draft items with a new item for each one of the chain, linked in the same way below an existing item.</summary>
    public IReadOnlyList<DraftItem> AddTo(IReadOnlyList<DraftItem> items, string rootId)
    {
        var root = items.First(item => item.Id == rootId);
        if (root.Link is not null || !LinkedQuantities.CanSupply(root)) throw new ArgumentException("Select a measured wall, floor or slab to add the chain to.");
        if (LinkedQuantities.OnPlan(root) != OnPlan)
            throw new ArgumentException(OnPlan ? $"{Name} is for a floor or slab." : $"{Name} is for a wall.");
        var added = new List<DraftItem>();
        foreach (var item in Checked(this).Items)
            added.Add(new DraftItem(Guid.NewGuid().ToString("N"), root.Package, root.Chapter, item.Description, item.Template, null, null, [])
                { Link = new(item.Follows < 0 ? root.Id : added[item.Follows].Id, item.Faces, item.Openings) });
        return [.. items, .. added];
    }

    /// <summary>Refuses a chain that is damaged, such as one read from a file changed by hand.</summary>
    public static LinkChain Checked(LinkChain chain)
    {
        if (chain is not { Name.Length: > 0, Items.Count: > 0 and <= MaximumItems } || chain.Items.Where((item, index) =>
                item is null || string.IsNullOrWhiteSpace(item.Description) || item.Follows < -1 || item.Follows >= index || item.Faces is not (1 or 2)
                || !Enum.IsDefined(item.Openings) || MeasurementTemplate.All.FirstOrDefault(template => template.Key == item.Template)?.Unit != "m²").Any())
            throw new ArgumentException($"A saved chain needs a name and from 1 to {MaximumItems} linked items measured in m².");
        return chain;
    }
}