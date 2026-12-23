namespace Esti.Domain;

public sealed record DraftEstimate(long Version, IReadOnlyList<DraftItem> Items)
{
    public const int Revision = 1;
    public int RevisionNumber { get; init; } = Revision;
    public PricingPolicy PricingPolicy { get; init; } = new();
    public bool Approved { get; init; }
}

public sealed record DraftItem(string Id, string Package, string Chapter, string Description, string Template,
    string? ResourceId, long? ResourceVersion, IReadOnlyList<MeasurementRow> Rows)
{
    public string Group => $"{Package} / {Chapter}";
    public int TemplateVersion { get; init; } = MeasurementTemplate.Version;
    public ItemPricing? Pricing { get; init; }
    /// <summary>Null where the description already says, as for an SOR item, which is a complete item.</summary>
    public RateType? RateType { get; init; }
    public AssemblyGraph? Assembly { get; init; }
    public string? ElementActivityId { get; init; }
    public CompositeRateCoverage? CoveredBy { get; init; }
    public DrawingEvidence? SourceDrawing { get; init; }
    /// <summary>Set when this item's rows follow another item. See <see cref="LinkedQuantities"/>.</summary>
    public ItemLink? Link { get; init; }
}

public sealed record CompositeRateCoverage(string CoveringItemId, string Reference);

public sealed record MeasurementRow(string Id, string Description, bool Deduct, string Count,
    string A, string B, string C, string Formula, string Notes)
{
    public string Reference => "$" + Id;
    public DrawingEvidence? Evidence { get; init; }
    public bool AssemblyOutput { get; init; }
    /// <summary>The source row this row is rebuilt from on every save.</summary>
    public string? LinkedFrom { get; init; }
    /// <summary>The quantity mapper's output node this row comes from.</summary>
    public string? MappedFrom { get; init; }
    public decimal? MappedQuantity { get; init; }
}

public sealed record MeasurementTemplate(string Key, string Label, string Unit, params MeasurementField[] Fields)
{
    public const int Version = 1;
    public static IReadOnlyList<MeasurementTemplate> All { get; } = Array.AsReadOnly(new MeasurementTemplate[]
    {
        new("count","Count","each"),
        new("length","Running length","m", new MeasurementField("Length","m")),
        new("floor","Floor or ceiling","m²", new MeasurementField("Length","m"), new MeasurementField("Width","m")),
        new("wall","Wall area","m²", new MeasurementField("Length","m"), new MeasurementField("Height","m")),
        new("breadth-height","Breadth by height","m²", new MeasurementField("Breadth","m"), new MeasurementField("Height","m")),
        new("excavation","Excavation or footing","m³", new MeasurementField("Length","m"), new MeasurementField("Breadth","m"), new MeasurementField("Depth","m")),
        new("column","Column","m³", new MeasurementField("Length","m"), new MeasurementField("Breadth","m"), new MeasurementField("Height","m")),
        new("beam","Beam","m³", new MeasurementField("Length","m"), new MeasurementField("Width","m"), new MeasurementField("Depth","m")),
        new("slab","Slab","m³", new MeasurementField("Length","m"), new MeasurementField("Width","m"), new MeasurementField("Thickness","m")),
        new("masonry","Masonry volume","m³", new MeasurementField("Length","m"), new MeasurementField("Thickness","m"), new MeasurementField("Height","m")),
        new("steel","Reinforcement or steel","kg", new MeasurementField("Length","m"), new MeasurementField("Mass per length","kg/m")),
        new("weight","Weight","kg", new MeasurementField("Mass","kg")),
        new("area","Direct area","m²", new MeasurementField("Area","m²")),
        new("volume","Direct volume","m³", new MeasurementField("Volume","m³")),
        new("lump","Lump sum","LS")
    });

    public static MeasurementTemplate Find(string key) =>
        All.FirstOrDefault(template => template.Key == key) ?? throw new ArgumentException("Select a measurement template.");

    public static IReadOnlyList<MeasurementTemplate> ForRateUnit(string unit) =>
        All.Where(template => MeasurementCalculator.Compatible(unit, template))
            .OrderBy(template => template.Key is "area" or "volume" or "weight" ? 0 : 1).ToArray();

    /// <summary>
    /// The dimensional template a measurement book would use for a work item: volumes as L × B × H,
    /// floors as L × B, wall finishes as L × H, running work as L. The description decides between
    /// templates that share a unit; an incompatible or unknown unit falls back to the first compatible template.
    /// </summary>
    public static MeasurementTemplate Suggest(string unit, string description)
    {
        var compatible = ForRateUnit(unit);
        if (compatible.Count == 0) return Find("count");
        bool Mentions(params string[] words) => words.Any(word => description.Contains(word, StringComparison.OrdinalIgnoreCase));
        var key = compatible[0].Unit switch
        {
            "m³" when Mentions("excavat", "earth work", "earthwork", "trench") => "excavation",
            "m³" when Mentions("masonry", "brick", "block work", "blockwork", "stone") => "masonry",
            "m³" when Mentions("slab", "levelling course", "bed concrete", "flooring") => "slab",
            "m³" when Mentions("beam", "lintel", "plinth beam") => "beam",
            "m³" => "column",
            "m²" when Mentions("plaster", "paint", "wall", "dado", "skirting", "cladding", "pointing", "distemper") => "wall",
            "m²" => "floor",
            "m" => "length",
            "kg" => "steel",
            _ => compatible[0].Key
        };
        return compatible.FirstOrDefault(template => template.Key == key) ?? compatible[0];
    }
}

public sealed record MeasurementField(string Label, string Unit);
