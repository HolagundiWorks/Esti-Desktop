using System.Text.Json;
using System.Text.Json.Serialization;
using Esti.Domain;

namespace Esti.Infrastructure;

/// <summary>
/// An item priced from the market rather than the PWD schedule, with a rate for labour only, with material and complete. Each is held in the unit the trade quotes
/// (sq ft, running ft, each or per point) and converted to the metric unit the item is measured in.
/// </summary>
public sealed record MarketItem(string Code, string Trade, string Name, string QuotedUnit, decimal? Rate, string Range,
    string Template, string Specification, string Scope, string Excluded, string Source)
{
    public const string SquareFoot = "sq ft";
    public const string RunningFoot = "running ft";
    public const string Each = "each";
    /// <summary>One wired or plumbed outlet; counted like any other item.</summary>
    public const string Point = "point";

    public decimal? MaterialRate { get; init; }
    public decimal? CompleteRate { get; init; }
    /// <summary>Only read from a file saved before there were three rates: <see cref="Rate"/> was then a with-material rate.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool WithMaterial { get; init; }

    /// <summary>The rate as the trade quotes it.</summary>
    public decimal? Quoted(RateType type) => type switch
    {
        Domain.RateType.Complete => CompleteRate,
        Domain.RateType.WithMaterial => MaterialRate,
        _ => Rate
    };

    /// <summary>The unit estimates, agreements and bills measure this item in.</summary>
    [JsonIgnore] public string Unit => QuotedUnit switch { SquareFoot => "m²", RunningFoot => "m", _ => "each" };

    public decimal? BillingRate(RateType type) => Quoted(type) is not { } rate ? null
        : MoneyRounding.Round(QuotedUnit switch { SquareFoot => rate / 0.09290304m, RunningFoot => rate / 0.3048m, _ => rate });

    public string Description(RateType type) => RateTypes.Describe($"{Name}. {Specification}", type);
}

/// <summary>The company's market rates: the researched starting list, with its own changes and additions on top.</summary>
public sealed class MarketRateStore(string path)
{
    public const int MaximumItems = 2_000;

    public IReadOnlyList<MarketItem> Items()
    {
        var own = Load();
        return Defaults.Select(item => own.GetValueOrDefault(item.Code, item))
            .Concat(own.Values.Where(item => Defaults.All(standard => !Same(standard.Code, item.Code)))
                .OrderBy(item => item.Code, StringComparer.OrdinalIgnoreCase))
            .ToArray();
    }

    /// <summary>Adds an item, or replaces the one with the same code.</summary>
    public void Save(MarketItem item)
    {
        if (string.IsNullOrWhiteSpace(item.Code) || string.IsNullOrWhiteSpace(item.Trade) || string.IsNullOrWhiteSpace(item.Name))
            throw new ArgumentException("Enter the code, trade and item name.");
        if (item.QuotedUnit is not (MarketItem.SquareFoot or MarketItem.RunningFoot or MarketItem.Each or MarketItem.Point))
            throw new ArgumentException("Quote the rate per sq ft, running ft, each or point.");
        if (item.Rate < 0 || item.MaterialRate < 0 || item.CompleteRate < 0) throw new ArgumentException("Enter a nonnegative rate.");
        var own = Load();
        own[item.Code.Trim()] = item;
        if (own.Count > MaximumItems) throw new ArgumentException($"Keep up to {MaximumItems:N0} market items.");
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(own.Values));
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    private Dictionary<string, MarketItem> Load() => (File.Exists(path) ? JsonData.Read<MarketItem[]>(path, "market rate") : [])
        .Select(item => item.WithMaterial ? item with { MaterialRate = item.MaterialRate ?? item.Rate, Rate = null, WithMaterial = false } : item)
        .Select(item => item with { Trade = WorkBreakdown.Current(item.Trade) })
        .ToDictionary(item => item.Code, StringComparer.OrdinalIgnoreCase);

    private static bool Same(string left, string right) => left.Equals(right, StringComparison.OrdinalIgnoreCase);

    // Bengaluru, December 2026. Opening figures chosen from published ranges; see docs/research/interior-finishing-rates.md.
    // The same names as the estimate's trades.
    private const string Carpentry = "Carpentry and woodwork", Painting = "Painting and polishing", Polishing = Painting,
        Stone = "Flooring and cladding", Ceiling = "False ceiling";

    private const string CarpentrySpec = "BWP plywood (IS 710) in wet areas and BWR (IS 303) elsewhere, thickness as drawn; laminate (IS 2046) with balancing laminate inside; exposed edges banded; named hardware; termite treatment on concealed timber.";
    private const string CarpentryScope = "Measuring, cutting, fabrication, laminate pressing, edge banding, fixing, hanging shutters, fitting hardware, alignment and cleaning.";
    private const string CarpentryOut = "Plywood, laminate, hardware, adhesive, glass, stone top, electrical work and polishing.";
    private const string PaintSpec = "To IS 2395: surface dry, cracks filled, loose material removed and new plaster cured; named product, thinned only as its maker states; each coat dry before the next.";
    private const string PaintScope = "Surface preparation, masking and floor covering, application, touch-up and removal of spills.";
    private const string PaintOut = "Paint and putty, damp treatment, plaster repair and scaffolding above 3 m.";
    private const string PolishSpec = "To IS 2338: sanded along the grain, filled and stained to an approved sample, sealer and finish coats with sanding between, stated sheen.";
    private const string PolishScope = "Preparation, masking, sample panel, coats and rubbing down.";
    private const string PolishOut = "Polish materials and thinners.";
    private const string StoneSpec = "Base clean, level and cured; adhesive to IS 15477 or a cement mortar bed where stated; vitrified tiles to IS 15622; uniform joints, falls to drains and no hollows; stone dry-laid for colour before fixing.";
    private const string StoneScope = "Setting out, shifting on the floor, cutting at edges and fittings, laying, curing and cleaning.";
    private const string StoneOut = "Tiles and stone, adhesive or mortar, screed, waterproofing, skirting, grouting, polishing, protection and debris removal.";
    private const string CeilingScope = "Level marking, frame, hangers, board or tiles, joint finishing, openings for lights and vents, ready for paint.";
    private const string CeilingOut = "Lights and wiring, painting, cove and second levels, fan hook strengthening and scaffolding above 3 m.";

    private static MarketItem Wood(string code, string name, decimal? rate, string range, string unit = MarketItem.SquareFoot,
        string template = "breadth-height") =>
        new(code, Carpentry, name, unit, rate, range, template, CarpentrySpec, CarpentryScope, CarpentryOut, "HomeTriangle and myNivasa 2026 guides");
    private static MarketItem Paint(string code, string name, decimal? rate, string range, string source = "Aapka Painter and Solve24 2026 guides") =>
        new(code, Painting, name, MarketItem.SquareFoot, rate, range, "wall", PaintSpec, PaintScope, PaintOut, source);
    private static MarketItem Polish(string code, string name, decimal? rate, string range) =>
        new(code, Polishing, name, MarketItem.SquareFoot, rate, range, "area", PolishSpec, PolishScope, PolishOut, "Solve24 2026 guide");
    private static MarketItem Lay(string code, string name, decimal? rate, string range, string unit = MarketItem.SquareFoot,
        string template = "floor") =>
        new(code, Stone, name, unit, rate, range, template, StoneSpec, StoneScope, StoneOut, "Studio Matrx, HomeRun and myNivasa 2026 guides");
    private static MarketItem Roof(string code, string name, decimal? rate, string range, string specification,
        string unit = MarketItem.SquareFoot, string template = "floor") =>
        new(code, Ceiling, name, unit, null, range, template, specification, CeilingScope, CeilingOut, "myNivasa 2026 guide and price summaries")
        { MaterialRate = rate };

    private const string Electrical = "Electrical", Plumbing = "Plumbing and sanitary";
    private const string WiringSpec = "Concealed PVC conduit to IS 9537 and copper conductors to IS 694 of the drawn size, with earth wire, to IS 732; boxes set flush and level; circuits labelled and tested for continuity, polarity and insulation.";
    private const string WiringScope = "Marking, chasing, conduit and box fixing, wire pulling, termination, fixing the switch or socket and testing. One point is one outlet with its control.";
    private const string WiringOut = "Conduit, wire, boxes, switches, sockets, plates, distribution board, light fittings, fans and making good plaster or paint.";
    private const string DeviceSpec = "Fixed firm and level to the maker's instructions, earthed where required, connected to the existing point and tested.";
    private const string DeviceScope = "Unpacking, assembling, fixing, connecting, testing and clearing packing.";
    private const string DeviceOut = "The fitting or device, new wiring or points, false ceiling cut-outs and scaffolding above 3 m.";
    private const string PipeSpec = "Water lines in the named pipe (CPVC to IS 15778 or equal) and drains in PVC to IS 13592, laid to falls, supported, and pressure or flow tested before closing; to IS 2065 and IS 1742.";
    private const string PipeScope = "Marking, chasing, cutting and jointing pipe, fixing clamps and ending at the outlet or trap, with testing. One point is one water outlet or one drain connection.";
    private const string PipeOut = "Pipes, fittings, valves, traps, sanitary ware, taps, waterproofing and making good.";
    private const string SanitarySpec = "Set level and firm, connected without leaks, sealed at the wall or floor and flush or flow tested.";
    private const string SanitaryScope = "Fixing brackets or screws, connecting supply and waste, sealing and testing.";
    private const string SanitaryOut = "Sanitary ware, taps, connectors, waste pipes, new points and civil or tiling work.";

    private static MarketItem Wire(string code, string name, decimal? rate, string range) =>
        new(code, Electrical, name, MarketItem.Point, rate, range, "count", WiringSpec, WiringScope, WiringOut, "Web forum and price guides, undated to 2026");
    private static MarketItem Device(string code, string name, decimal? rate, string range) =>
        new(code, Electrical, name, MarketItem.Each, rate, range, "count", DeviceSpec, DeviceScope, DeviceOut, "Booking-platform starting prices and a 2026 Mumbai guide");
    private static MarketItem Pipe(string code, string name, decimal? rate, string range) =>
        new(code, Plumbing, name, MarketItem.Point, rate, range, "count", PipeSpec, PipeScope, PipeOut, "National plumbing cost guides, 2026");
    private static MarketItem Fit(string code, string name, decimal? rate, string range) =>
        new(code, Plumbing, name, MarketItem.Each, rate, range, "count", SanitarySpec, SanitaryScope, SanitaryOut, "Bengaluru booking-platform starting prices");

    public static IReadOnlyList<MarketItem> Defaults { get; } =
    [
        Wood("INT-CP-01", "Wardrobe, box and shutters", 220, "150–250"),
        Wood("INT-CP-02", "Kitchen cabinets", 260, "180–300"),
        Wood("INT-CP-03", "Carpenter, mid-career, per day", 1200, "900–1,600", MarketItem.Each, "count"),
        Wood("INT-CP-04", "Carpenter, senior, per day", 1800, "1,600–2,200", MarketItem.Each, "count"),
        Wood("INT-CP-05", "Wall panelling", null, "Quote"),
        Wood("INT-CP-06", "TV or display unit, loft or study table", null, "Quote"),
        Wood("INT-CP-07", "Partition", null, "Quote"),
        Wood("INT-CP-08", "Door frame fixing or shutter hanging", null, "Quote", MarketItem.Each, "count"),
        Paint("INT-PT-01", "Wall putty, two coats, sanded", 11, "8–14"),
        Paint("INT-PT-02", "Primer, one coat", 5, "4–7"),
        Paint("INT-PT-03", "Emulsion, per coat", 7, "6–10"),
        Paint("INT-PT-04", "Exterior paint", 18, "13–29"),
        Paint("INT-PT-05", "Texture finish", 60, "40–120"),
        Paint("INT-PT-06", "Enamel on wood or metal", null, "Quote"),
        Polish("INT-PL-01", "Melamine polish", 35, "25–40"),
        Polish("INT-PL-02", "PU polish", 55, "40–60"),
        Polish("INT-PL-03", "French polish", null, "Quote"),
        Lay("INT-ST-01", "Vitrified or ceramic floor tile laying", 45, "35–60"),
        Lay("INT-ST-02", "Large format tile laying, 800 × 1600 mm and above", 60, "45–80"),
        Lay("INT-ST-03", "Granite slab flooring", 55, "35–70"),
        Lay("INT-ST-04", "Indian marble laying", 55, "40–70"),
        Lay("INT-ST-05", "Italian marble laying", 75, "50–90"),
        Lay("INT-ST-06", "Marble or granite polishing after laying", 40, "25–60"),
        Lay("INT-ST-07", "Skirting", 30, "15–45", MarketItem.RunningFoot, "length"),
        Lay("INT-ST-08", "Edge moulding on counter or step", 130, "about 130", MarketItem.RunningFoot, "length"),
        Lay("INT-ST-09", "Grouting, priced apart", 10, "6–15"),
        Lay("INT-ST-10", "Levelling base", 25, "15–40"),
        Lay("INT-ST-11", "Counter top fixing, or stair tread and riser", null, "Quote", MarketItem.RunningFoot, "length"),
        Roof("INT-FC-01", "Gypsum board ceiling, plain", 100, "75–130",
            "12.5 mm board to IS 2095 on a galvanised steel frame: 0.55 mm perimeter channel, 0.9 mm intermediate channels at about 1220 mm, ceiling sections at about 457 mm, joints taped and filled."),
        Roof("INT-FC-02", "Calcium silicate board ceiling, wet areas", 115, "80–150",
            "Calcium silicate board of stated thickness on a galvanised steel frame to the board maker's system, joints taped and filled."),
        Roof("INT-FC-03", "Grid ceiling, mineral fibre tiles", 80, "65–95", "Exposed grid on hangers with mineral fibre tiles of the stated size and make."),
        Roof("INT-FC-04", "POP ceiling", 75, "55–90", "Plaster of Paris on a galvanised frame and mesh, finished true to level."),
        Roof("INT-FC-05", "PVC panel ceiling", 170, "160–185", "PVC panels on a concealed frame with matching trims."),
        Roof("INT-FC-06", "Wood veneer or laminate feature ceiling", null, "700–1,200", "Plywood backing with the approved veneer or laminate on a fixed frame."),
        Roof("INT-FC-07", "Cove", 35, "25–45", "Cove formed in the ceiling material, finished ready for paint.", MarketItem.RunningFoot, "length"),
        Wire("MEP-EL-01", "Light point wiring", 150, "70–300"),
        Wire("MEP-EL-02", "Fan point wiring", 150, "70–300"),
        Wire("MEP-EL-03", "Socket point wiring, 6 A", 150, "70–300"),
        Wire("MEP-EL-04", "Power point wiring, 16 A", null, "Quote"),
        Wire("MEP-EL-05", "Air conditioner point wiring", null, "Quote"),
        Wire("MEP-EL-06", "Data or television point wiring", null, "Quote"),
        Device("MEP-EL-07", "Light fitting fixing", null, "Quote"),
        Device("MEP-EL-08", "Ceiling fan fixing", 300, "150–550"),
        Device("MEP-EL-09", "Exhaust fan fixing", null, "Quote"),
        Device("MEP-EL-10", "Switch box fixing", 130, "from 129"),
        Device("MEP-EL-11", "MCB or RCCB fixing", 150, "120–250"),
        Device("MEP-EL-12", "Distribution board fixing", null, "Quote"),
        Device("MEP-EL-13", "Earthing", null, "Quote"),
        Pipe("MEP-PB-01", "Water supply point", 600, "360–1,200"),
        Pipe("MEP-PB-02", "Drainage point", 600, "450–1,200"),
        Fit("MEP-PB-03", "Water closet fixing", 700, "from 699"),
        Fit("MEP-PB-04", "Wash basin fixing", 460, "455–470"),
        Fit("MEP-PB-05", "Shower or mixer fixing", 230, "100–350"),
        Fit("MEP-PB-06", "Tap fixing", 90, "80–100"),
        Fit("MEP-PB-07", "Kitchen sink fixing", null, "Quote"),
        Fit("MEP-PB-08", "Floor trap fixing", null, "Quote"),
        Fit("MEP-PB-09", "Geyser fixing", null, "Quote"),
        Fit("MEP-PB-10", "Water tank fixing", null, "Quote"),
        Fit("MEP-PB-11", "Pump fixing", null, "Quote"),
        Fit("MEP-PB-12", "Valve fixing", null, "Quote")
    ];
}
