namespace Esti.Domain;

/// <summary>What a rate pays for. A PWD SOR work item is a complete item.</summary>
public enum RateType
{
    Complete = 1,
    WithMaterial = 2,
    LabourOnly = 3
}

public static class RateTypes
{
    public static IReadOnlyList<RateType> All { get; } = [RateType.Complete, RateType.WithMaterial, RateType.LabourOnly];

    public static string Label(this RateType type) => type switch
    {
        RateType.Complete => "Complete",
        RateType.WithMaterial => "With material",
        _ => "Labour only"
    };

    public static RateType Parse(string label) => All.First(type => type.Label() == label);

    /// <summary>The rate type of an item, read from its wording where it was added before the type was recorded.</summary>
    public static RateType Of(DraftItem item)
    {
        if (item.RateType is { } stated) return stated;
        var text = $"{item.Description} {item.Pricing?.Reason}";
        return All.FirstOrDefault(type => type != RateType.Complete && text.Contains(type.Label(), StringComparison.OrdinalIgnoreCase)) is var found
            && found != default ? found : RateType.Complete;
    }

    /// <summary>The sentence a bill of quantities carries to say what the rate includes.</summary>
    public static string Clause(this RateType type) => type switch
    {
        RateType.Complete => "Complete item: materials, labour, transport, lifting, scaffolding, curing, tools, wastage and cleaning wherever applicable.",
        RateType.WithMaterial => "With material: supply of materials and labour; transport, scaffolding, curing and other incidentals are not included.",
        _ => "Labour only: labour and tools; materials are supplied separately."
    };

    /// <summary>The description with this rate type's sentence at its end, in place of any other.</summary>
    public static string Describe(string description, RateType type)
    {
        var text = description.TrimEnd();
        foreach (var other in All)
            if (text.EndsWith(other.Clause(), StringComparison.Ordinal))
                text = text[..^other.Clause().Length].TrimEnd();
        return $"{text} {type.Clause()}";
    }
}
