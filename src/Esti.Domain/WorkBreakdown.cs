namespace Esti.Domain;

/// <summary>One line of work under a main item. <paramref name="Market"/> is the market rate item that prices it, if any.</summary>
public sealed record SubItem(string Name, string Template, string? Market = null);

public sealed record MainItem(string Name, IReadOnlyList<SubItem> SubItems);

/// <summary>A trade estimated on its own, with its usual main items and sub items.</summary>
public sealed record WorkTrade(string Name, EstimateType Type, IReadOnlyList<MainItem> MainItems, params string[] Keywords);
public static class WorkBreakdown
{
    private static MainItem Main(string name, params SubItem[] items) => new(name, items);
    private static SubItem Count(string name, string? market = null) => new(name, "count", market);
    private static SubItem Run(string name, string? market = null) => new(name, "length", market);
    private static SubItem Floor(string name, string? market = null) => new(name, "floor", market);
    private static SubItem Wall(string name, string? market = null) => new(name, "wall", market);
    private static SubItem Face(string name, string? market = null) => new(name, "breadth-height", market);
    private static SubItem Lump(string name) => new(name, "lump");

    public static IReadOnlyList<WorkTrade> Trades { get; } =
    [
        new("Civil", EstimateType.Civil,
        [
            Main("Earthwork", new("Excavation for foundations", "excavation"), new("Backfilling with excavated earth", "excavation"), new("Anti-termite treatment", "area")),
            Main("Concrete", new("Plain cement concrete bed", "slab"), new("RCC footings", "excavation"), new("RCC columns", "column"), new("RCC beams", "beam"), new("RCC slabs", "slab")),
            Main("Reinforcement and shuttering", new("Reinforcement steel", "steel"), new("Shuttering to concrete", "area")),
            Main("Masonry", new("Block or brick masonry in walls", "masonry"), new("Partition masonry", "wall")),
            Main("Plastering and waterproofing", Wall("Internal plaster"), Wall("External plaster"), Floor("Waterproofing to toilets and terrace"))
        ], "excavat", "concrete", "rcc", "pcc", "masonry", "brick", "block", "reinforcement", "steel", "shutter", "centering", "plaster", "waterproof", "earth", "footing"),
        new("Flooring and cladding", EstimateType.Detailed,
        [
            Main("Tiles", Floor("Vitrified or ceramic floor tiles", "INT-ST-01"), Floor("Large format tiles", "INT-ST-02"), Wall("Dado tiles"), Run("Skirting", "INT-ST-07"), Floor("Grouting", "INT-ST-09")),
            Main("Stone", Floor("Granite flooring", "INT-ST-03"), Floor("Indian marble flooring", "INT-ST-04"), Floor("Italian marble flooring", "INT-ST-05"), Wall("Stone cladding"), Floor("Stone polishing", "INT-ST-06"), Run("Step and counter edge moulding", "INT-ST-08")),
            Main("Base and other floors", Floor("Levelling base", "INT-ST-10"), Floor("Wooden or laminate flooring"), Floor("Vinyl flooring"), Lump("Floor protection"))
        ], "floor", "tile", "granite", "marble", "skirting", "kota", "vitrified", "dado", "cladding"),
        new("Painting and polishing", EstimateType.Detailed,
        [
            Main("Painting", Wall("Wall putty", "INT-PT-01"), Wall("Primer", "INT-PT-02"), Wall("Emulsion paint", "INT-PT-03"), Wall("Exterior paint", "INT-PT-04"), Wall("Texture finish", "INT-PT-05"), Face("Enamel on wood or metal", "INT-PT-06")),
            Main("Polishing", new SubItem("Melamine polish", "area", "INT-PL-01"), new SubItem("PU polish", "area", "INT-PL-02"), new SubItem("French polish", "area", "INT-PL-03"))
        ], "paint", "putty", "primer", "polish", "distemper", "texture"),
        new("Carpentry and woodwork", EstimateType.Interior,
        [
            Main("Wardrobes and storage", Face("Wardrobe, box and shutters", "INT-CP-01"), Face("Loft", "INT-CP-06")),
            Main("Kitchen", Face("Kitchen cabinets", "INT-CP-02"), Face("Tall unit"), Run("Kitchen counter top")),
            Main("Units and partitions", Face("TV or display unit", "INT-CP-06"), Face("Study table"), Face("Wall panelling", "INT-CP-05"), Face("Partition", "INT-CP-07")),
            Main("Doors and windows", Count("Door frames", "INT-CP-08"), Face("Flush door shutters"), Face("Panelled door shutters"), Count("Door hardware"), Face("Wooden window shutters")),
            Main("Timber features", Run("Beading and architraves"), Run("Wooden handrail"), Floor("Wooden deck or pergola"), Wall("Wooden louvres and screens"))
        ], "wardrobe", "cabinet", "carpentry", "panelling", "partition", "loft", "kitchen", "wood", "timber", "door", "frame", "teak", "joinery"),
        new("False ceiling", EstimateType.Interior,
        [
            Main("Board ceilings", Floor("Gypsum board ceiling", "INT-FC-01"), Floor("Calcium silicate ceiling", "INT-FC-02"), Floor("POP ceiling", "INT-FC-04")),
            Main("Grid and panel ceilings", Floor("Grid ceiling with mineral fibre tiles", "INT-FC-03"), Floor("PVC panel ceiling", "INT-FC-05"), Floor("Veneer feature ceiling", "INT-FC-06")),
            Main("Ceiling details", Run("Cove", "INT-FC-07"), Count("Access hatches"), Count("Light and vent cut-outs"))
        ], "ceiling", "gypsum", "cove", "pop "),
        new("Aluminium, uPVC, glass and ACP", EstimateType.Detailed,
        [
            Main("uPVC", Face("uPVC sliding windows"), Face("uPVC casement windows"), Face("uPVC doors"), Face("Insect screens")),
            Main("System aluminium", Face("Aluminium sliding doors and windows"), Face("Aluminium casement windows"), Face("Aluminium partitions"), Wall("Structural glazing")),
            Main("Glass and hardware", Face("Toughened glass"), Count("Hardware sets")),
            Main("ACP", Wall("ACP cladding on framework"), Face("ACP column and beam wrapping"), Run("ACP fascia bands"), Count("Signage panel"), Run("Sealant joints and trims"))
        ], "acp", "composite panel", "upvc", "alumin", "glazing", "glass", "window"),
        new("Electrical", EstimateType.Services,
        [
            Main("Wiring points", Count("Light point", "MEP-EL-01"), Count("Fan point", "MEP-EL-02"), Count("Socket point", "MEP-EL-03"), Count("Power point", "MEP-EL-04"), Count("Air conditioner point", "MEP-EL-05"), Count("Data and television point", "MEP-EL-06")),
            Main("Item fixing", Count("Light fitting", "MEP-EL-07"), Count("Ceiling fan", "MEP-EL-08"), Count("Exhaust fan", "MEP-EL-09"), Count("Switch box", "MEP-EL-10"), Count("MCB or RCCB", "MEP-EL-11"), Count("Distribution board", "MEP-EL-12"), Count("Earthing", "MEP-EL-13")),
            Main("Mains and conduits", Run("Sub-main wiring"), Run("Conduits"))
        ], "wiring", "electric", "light", "fan", "socket", "switch", "conduit", "earthing", "mcb", "cable"),
        new("Plumbing and sanitary", EstimateType.Services,
        [
            Main("Plumbing points", Count("Water supply point", "MEP-PB-01"), Count("Drainage point", "MEP-PB-02")),
            Main("Sanitary fixing", Count("Water closet", "MEP-PB-03"), Count("Wash basin", "MEP-PB-04"), Count("Shower or mixer", "MEP-PB-05"), Count("Tap", "MEP-PB-06"), Count("Kitchen sink", "MEP-PB-07"), Count("Floor trap", "MEP-PB-08"), Count("Geyser", "MEP-PB-09")),
            Main("Tanks, pumps and valves", Count("Water tank", "MEP-PB-10"), Count("Pump", "MEP-PB-11"), Count("Valve", "MEP-PB-12")),
            Main("Pipe runs", Run("CPVC water supply pipes"), Run("Soil, waste and vent pipes"), Run("External drainage pipes"), Count("Inspection chambers"))
        ], "plumb", "sanitary", "drain", "water closet", "basin", "cpvc", "upvc pipe", "sewer", "tap", "trap", "tank"),
        new("Furniture and furnishings", EstimateType.Interior,
        [
            Main("Seating", Count("Sofa set"), Count("Dining chairs"), Count("Office chairs"), Count("Recliner or lounge chair")),
            Main("Tables", Count("Dining table"), Count("Centre and side tables"), Count("Work desks")),
            Main("Beds and mattresses", Count("Bed with headboard"), Count("Mattress"), Count("Bedside tables")),
            Main("Curtains and blinds", Face("Main curtains"), Face("Sheer curtains"), Face("Roller or venetian blinds"), Run("Curtain tracks and rods")),
            Main("Upholstery and soft furnishing", new("Upholstery fabric", "length"), Count("Cushions"), Floor("Carpets and rugs"), Wall("Wallpaper and fabric wall covering"))
        ], "sofa", "chair", "table", "furniture", "mattress", "desk", "curtain", "blind", "fabric", "upholster", "carpet", "wallpaper")
    ];

    // Names used before there were nine trades, so that estimates made then still open on the right one.
    private static readonly Dictionary<string, string> FormerNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Civil works"] = "Civil", ["Flooring works"] = "Flooring and cladding", ["Finishing works"] = "Painting and polishing",
        ["Carpentry works"] = "Carpentry and woodwork", ["Wood works"] = "Carpentry and woodwork", ["False ceiling works"] = "False ceiling",
        ["ACP works"] = "Aluminium, uPVC, glass and ACP", ["uPVC and system aluminium works"] = "Aluminium, uPVC, glass and ACP",
        ["Electrical works"] = "Electrical", ["Plumbing and sanitary works"] = "Plumbing and sanitary",
        ["Loose furniture"] = "Furniture and furnishings", ["Fabrics and curtains"] = "Furniture and furnishings",
        // Market rate trades.
        ["Carpentry"] = "Carpentry and woodwork", ["Painting"] = "Painting and polishing", ["Polishing"] = "Painting and polishing",
        ["Tile and stone laying"] = "Flooring and cladding", ["Plumbing"] = "Plumbing and sanitary"
    };

    /// <summary>The present name of a trade, given it or a former one. Any other name is returned as it is.</summary>
    public static string Current(string name) => FormerNames.GetValueOrDefault(name, name);

    /// <summary>The trade an estimate was made for, from a name that is or ends with the trade's.</summary>
    public static WorkTrade? ForEstimate(string name) =>
        Trades.FirstOrDefault(trade => name.EndsWith(trade.Name, StringComparison.OrdinalIgnoreCase))
        ?? FormerNames.Where(former => name.EndsWith(former.Key, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(former => former.Key.Length).Select(former => Find(former.Value)).FirstOrDefault();
    public static WorkTrade Find(string name) => Trades.FirstOrDefault(trade => trade.Name == name)
        ?? throw new ArgumentException("Choose a trade.");

    /// <summary>
    /// The trade an item most likely belongs to, from the words of its chapter and description. It is a suggestion for the
    /// user to check; an item that matches nothing is taken to be civil work.
    /// </summary>
    public static WorkTrade Suggest(DraftItem item)
    {
        // An item added from a trade's own main item is where the user put it.
        var own = Trades.FirstOrDefault(trade => trade.Name == Current(item.Package));
        if (own is not null && own.MainItems.Any(main => main.Name == item.Chapter)) return own;
        // The description says what the work is; the chapter is only a heading, used when the description says nothing.
        return Match(item.Description) ?? Match(item.Chapter) ?? own ?? Trades[0];
    }

    // The earliest word wins: "painting to doors" is painting, and "door frames in teak wood" is wood work.
    private static WorkTrade? Match(string value)
    {
        var text = $"{value} ".ToLowerInvariant();
        // Of two words starting at the same place the longer says more: "uPVC pipe" is plumbing, not a window.
        return Trades.SelectMany(trade => trade.Keywords.Select(word => (Trade: trade, Word: word, At: text.IndexOf(word, StringComparison.Ordinal))))
            .Where(match => match.At >= 0).OrderBy(match => match.At).ThenByDescending(match => match.Word.Length)
            .Select(match => match.Trade).FirstOrDefault();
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
