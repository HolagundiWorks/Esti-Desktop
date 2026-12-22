namespace Esti.Domain;

/// <summary>One line of work under a main item. <paramref name="Market"/> is the market rate item that prices it, if any.</summary>
public sealed record SubItem(string Name, string Template, string? Market = null);

public sealed record MainItem(string Name, IReadOnlyList<SubItem> SubItems);

/// <summary>A kind of work estimated on its own, with its usual main items and sub items.</summary>
public sealed record WorkTrade(string Name, string Group, EstimateType Type, IReadOnlyList<MainItem> MainItems, params string[] Keywords);

public static class WorkBreakdown
{
    private static MainItem Main(string name, params SubItem[] items) => new(name, items);
    private static SubItem Count(string name, string? market = null) => new(name, "count", market);
    private static SubItem Run(string name, string? market = null) => new(name, "length", market);
    private static SubItem Floor(string name, string? market = null) => new(name, "floor", market);
    private static SubItem Wall(string name, string? market = null) => new(name, "wall", market);
    private static SubItem Face(string name, string? market = null) => new(name, "breadth-height", market);
    private static SubItem Lump(string name) => new(name, "lump");

    private const string Building = "Building", Interiors = "Interiors", Services = "Services", Facade = "Openings and facade";

    public static IReadOnlyList<WorkTrade> Trades { get; } =
    [
        new("Civil works", Building, EstimateType.Civil,
        [
            Main("Earthwork", new("Excavation for foundations", "excavation"), new("Backfilling with excavated earth", "excavation"), new("Anti-termite treatment", "area")),
            Main("Concrete", new("Plain cement concrete bed", "slab"), new("RCC footings", "excavation"), new("RCC columns", "column"), new("RCC beams", "beam"), new("RCC slabs", "slab")),
            Main("Reinforcement and shuttering", new("Reinforcement steel", "steel"), new("Shuttering to concrete", "area")),
            Main("Masonry", new("Block or brick masonry in walls", "masonry"), new("Partition masonry", "wall")),
            Main("Plastering and waterproofing", Wall("Internal plaster"), Wall("External plaster"), Floor("Waterproofing to toilets and terrace"))
        ], "excavat", "concrete", "rcc", "pcc", "masonry", "brick", "block", "reinforcement", "steel", "shutter", "centering", "plaster", "waterproof", "earth", "footing"),
        new("Finishing works", Building, EstimateType.Detailed,
        [
            Main("Painting", Wall("Wall putty", "INT-PT-01"), Wall("Primer", "INT-PT-02"), Wall("Emulsion paint", "INT-PT-03"), Wall("Exterior paint", "INT-PT-04"), Wall("Texture finish", "INT-PT-05"), Face("Enamel on wood or metal", "INT-PT-06")),
            Main("Polishing", new SubItem("Melamine polish", "area", "INT-PL-01"), new SubItem("PU polish", "area", "INT-PL-02"), new SubItem("French polish", "area", "INT-PL-03")),
            Main("Wall cladding", Wall("Dado tiles"), Wall("Stone cladding"))
        ], "paint", "putty", "primer", "polish", "distemper", "dado", "cladding", "texture"),
        new("Carpentry works", Interiors, EstimateType.Interior,
        [
            Main("Wardrobes and storage", Face("Wardrobe, box and shutters", "INT-CP-01"), Face("Loft", "INT-CP-06")),
            Main("Kitchen", Face("Kitchen cabinets", "INT-CP-02"), Face("Tall unit"), Run("Kitchen counter top")),
            Main("Units and partitions", Face("TV or display unit", "INT-CP-06"), Face("Study table"), Face("Wall panelling", "INT-CP-05"), Face("Partition", "INT-CP-07"))
        ], "wardrobe", "cabinet", "carpentry", "panelling", "partition", "loft", "kitchen"),
        new("Loose furniture", Interiors, EstimateType.Interior,
        [
            Main("Seating", Count("Sofa set"), Count("Dining chairs"), Count("Office chairs"), Count("Recliner or lounge chair")),
            Main("Tables", Count("Dining table"), Count("Centre and side tables"), Count("Work desks")),
            Main("Beds and mattresses", Count("Bed with headboard"), Count("Mattress"), Count("Bedside tables"))
        ], "sofa", "chair", "table", "furniture", "mattress", "desk"),
        new("Fabrics and curtains", Interiors, EstimateType.Interior,
        [
            Main("Curtains and blinds", Face("Main curtains"), Face("Sheer curtains"), Face("Roller or venetian blinds"), Run("Curtain tracks and rods")),
            Main("Upholstery and soft furnishing", new("Upholstery fabric", "length"), Count("Cushions"), Floor("Carpets and rugs"), Wall("Wallpaper and fabric wall covering"))
        ], "curtain", "blind", "fabric", "upholster", "carpet", "wallpaper"),
        new("Electrical works", Services, EstimateType.Services,
        [
            Main("Wiring points", Count("Light point", "MEP-EL-01"), Count("Fan point", "MEP-EL-02"), Count("Socket point", "MEP-EL-03"), Count("Power point", "MEP-EL-04"), Count("Air conditioner point", "MEP-EL-05"), Count("Data and television point", "MEP-EL-06")),
            Main("Item fixing", Count("Light fitting", "MEP-EL-07"), Count("Ceiling fan", "MEP-EL-08"), Count("Exhaust fan", "MEP-EL-09"), Count("Switch box", "MEP-EL-10"), Count("MCB or RCCB", "MEP-EL-11"), Count("Distribution board", "MEP-EL-12"), Count("Earthing", "MEP-EL-13")),
            Main("Mains and conduits", Run("Sub-main wiring"), Run("Conduits"))
        ], "wiring", "electric", "light", "fan", "socket", "switch", "conduit", "earthing", "mcb", "cable"),
        new("Plumbing and sanitary works", Services, EstimateType.Services,
        [
            Main("Plumbing points", Count("Water supply point", "MEP-PB-01"), Count("Drainage point", "MEP-PB-02")),
            Main("Sanitary fixing", Count("Water closet", "MEP-PB-03"), Count("Wash basin", "MEP-PB-04"), Count("Shower or mixer", "MEP-PB-05"), Count("Tap", "MEP-PB-06"), Count("Kitchen sink", "MEP-PB-07"), Count("Floor trap", "MEP-PB-08"), Count("Geyser", "MEP-PB-09")),
            Main("Tanks, pumps and valves", Count("Water tank", "MEP-PB-10"), Count("Pump", "MEP-PB-11"), Count("Valve", "MEP-PB-12")),
            Main("Pipe runs", Run("CPVC water supply pipes"), Run("Soil, waste and vent pipes"), Run("External drainage pipes"), Count("Inspection chambers"))
        ], "plumb", "sanitary", "drain", "water closet", "basin", "cpvc", "upvc pipe", "sewer", "tap", "trap", "tank"),
        new("False ceiling works", Interiors, EstimateType.Interior,
        [
            Main("Board ceilings", Floor("Gypsum board ceiling", "INT-FC-01"), Floor("Calcium silicate ceiling", "INT-FC-02"), Floor("POP ceiling", "INT-FC-04")),
            Main("Grid and panel ceilings", Floor("Grid ceiling with mineral fibre tiles", "INT-FC-03"), Floor("PVC panel ceiling", "INT-FC-05"), Floor("Veneer feature ceiling", "INT-FC-06")),
            Main("Ceiling details", Run("Cove", "INT-FC-07"), Count("Access hatches"), Count("Light and vent cut-outs"))
        ], "ceiling", "gypsum", "cove", "pop "),
        new("Wood works", Building, EstimateType.Detailed,
        [
            Main("Doors", Count("Door frames", "INT-CP-08"), Face("Flush door shutters"), Face("Panelled door shutters"), Count("Door hardware")),
            Main("Windows and joinery", Face("Wooden window shutters"), Run("Beading and architraves"), Run("Wooden handrail")),
            Main("Timber features", Floor("Wooden deck or pergola"), Wall("Wooden louvres and screens"))
        ], "wood", "timber", "door", "frame", "teak", "shutters", "joinery"),
        new("ACP works", Facade, EstimateType.Detailed,
        [
            Main("Cladding", Wall("ACP cladding on framework"), Face("ACP column and beam wrapping"), Run("ACP fascia bands")),
            Main("Signage and trims", Count("Signage panel"), Run("Sealant joints and trims"))
        ], "acp", "composite panel"),
        new("uPVC and system aluminium works", Facade, EstimateType.Detailed,
        [
            Main("uPVC", Face("uPVC sliding windows"), Face("uPVC casement windows"), Face("uPVC doors"), Face("Insect screens")),
            Main("System aluminium", Face("Aluminium sliding doors and windows"), Face("Aluminium casement windows"), Face("Aluminium partitions"), Wall("Structural glazing")),
            Main("Glass and hardware", Face("Toughened glass"), Count("Hardware sets"))
        ], "upvc", "alumin", "glazing", "glass", "window"),
        new("Flooring works", Building, EstimateType.Detailed,
        [
            Main("Tiles", Floor("Vitrified or ceramic floor tiles", "INT-ST-01"), Floor("Large format tiles", "INT-ST-02"), Run("Skirting", "INT-ST-07"), Floor("Grouting", "INT-ST-09")),
            Main("Stone", Floor("Granite flooring", "INT-ST-03"), Floor("Indian marble flooring", "INT-ST-04"), Floor("Italian marble flooring", "INT-ST-05"), Floor("Stone polishing", "INT-ST-06"), Run("Step and counter edge moulding", "INT-ST-08")),
            Main("Base and other floors", Floor("Levelling base", "INT-ST-10"), Floor("Wooden or laminate flooring"), Floor("Vinyl flooring"), Lump("Floor protection"))
        ], "floor", "tile", "granite", "marble", "skirting", "kota", "vitrified")
    ];

    public static WorkTrade Find(string name) => Trades.FirstOrDefault(trade => trade.Name == name)
        ?? throw new ArgumentException("Choose a kind of work.");

    /// <summary>
    /// The trade an item most likely belongs to, from the words of its chapter and description. It is a suggestion for the
    /// user to check; an item that matches nothing is taken to be civil work.
    /// </summary>
    public static WorkTrade Suggest(DraftItem item)
    {
        // An item added from a trade's own main item is where the user put it.
        var own = Trades.FirstOrDefault(trade => trade.Name == item.Package);
        if (own is not null && own.MainItems.Any(main => main.Name == item.Chapter)) return own;
        // The description says what the work is; the chapter is only a heading, used when the description says nothing.
        return Match(item.Description) ?? Match(item.Chapter) ?? own ?? Trades[0];
    }

    // The earliest word wins: "painting to doors" is painting, and "door frames in teak wood" is wood work.
    private static WorkTrade? Match(string value)
    {
        var text = $"{value} ".ToLowerInvariant();
        return Trades.Select(trade => (Trade: trade, At: trade.Keywords.Select(word => text.IndexOf(word, StringComparison.Ordinal))
                .Where(at => at >= 0).DefaultIfEmpty(int.MaxValue).Min()))
            .Where(match => match.At < int.MaxValue).OrderBy(match => match.At).Select(match => match.Trade).FirstOrDefault();
    }

    /// <summary>
    /// The items of one estimate shared out by trade. An item whose rate is covered by another stays with that item, so
    /// that it is not priced twice.
    /// </summary>
    public static IReadOnlyList<(WorkTrade Trade, IReadOnlyList<DraftItem> Items)> Split(IReadOnlyList<DraftItem> items,
        IReadOnlyDictionary<string, string> trades)
    {
        var all = items.ToDictionary(item => item.Id);
        WorkTrade Of(DraftItem item) => item.CoveredBy is { } covered && all.TryGetValue(covered.CoveringItemId, out var covering)
            ? Of(covering) : Find(trades[item.Id]);
        var placed = items.Select(item => (Trade: Of(item), Item: item)).ToArray();
        return Trades.Select(trade => (trade, (IReadOnlyList<DraftItem>)placed.Where(entry => entry.Trade == trade)
                .Select(entry => entry.Item with { Package = trade.Name }).ToArray()))
            .Where(group => group.Item2.Count > 0).ToArray();
    }
}
