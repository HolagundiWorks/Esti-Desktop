using System.Globalization;

namespace Esti.Domain;

public sealed record ZoningDefinition(string Term, string Meaning);

public sealed record ZoningReferenceTable(string Category, string Title, string Citation,
    IReadOnlyList<string> Columns, IReadOnlyList<IReadOnlyList<string>> Rows, string? Note = null);

public sealed record ZoningReferenceSet(string Id, string Name, string Source,
    IReadOnlyList<ZoningDefinition> Definitions, IReadOnlyList<ZoningReferenceTable> Tables);

/// <summary>
/// Read-only reference tables for each planning authority. Values come from the same constants and
/// functions the calculators use, so the reference cannot drift from the calculated results.
/// </summary>
public static class ZoningReference
{
    public const string FarAndCoverage = "FAR and ground coverage";
    public const string Setbacks = "Setbacks";
    public const string TallBuildings = "Height and setback above 15 m";
    public const string BuildingLine = "Restricted building line";
    public const string Parking = "Parking";
    public const string Corridor = "Corridor";
    public const string Other = "Other applicable tables";

    public static IReadOnlyList<string> Categories { get; } =
        [FarAndCoverage, Setbacks, TallBuildings, BuildingLine, Parking, Corridor, Other];

    private static IReadOnlyList<ZoningReferenceSet>? all;

    public static IReadOnlyList<ZoningReferenceSet> All =>
        all ??= [Hospet(), Hampi(), Bengaluru(), Belagavi(), HubballiDharwad(), Kalaburagi(), KarnatakaGeneral()];

    private static readonly string[] DimensionBands =
        ["Up to 6 m", "Over 6 up to 9 m", "Over 9 up to 12 m", "Over 12 up to 18 m", "Over 18 up to 24 m", "Over 24 m"];
    private static readonly string[] PlotBands =
        ["Up to 240 m²", "Over 240 up to 500 m²", "Over 500 up to 750 m²", "Over 750 up to 1,000 m²", "Over 1,000 m²"];
    private static readonly decimal[] TallHeights = [18, 21, 24, 27, 30, 35, 40, 45, 50, 51];
    private static readonly string[] TallLabels =
    [
        "Over 15 up to 18 m", "Over 18 up to 21 m", "Over 21 up to 24 m", "Over 24 up to 27 m", "Over 27 up to 30 m",
        "Over 30 up to 35 m", "Over 35 up to 40 m", "Over 40 up to 45 m", "Over 45 up to 50 m", "Over 50 m"
    ];

    private const string Reminder = "Plain-language summary for orientation. The authority's published regulations govern.";

    private static string N(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    private static string M(decimal value) => $"{N(value)} m";
    private static string[] Row(params string[] cells) => cells;
    private static string[] Cells(string first, IEnumerable<string> rest) => [first, .. rest];
    private static string[] Cells(string first, string second, IEnumerable<string> rest) => [first, second, .. rest];

    private static ZoningDefinition[] CommonDefinitions(params ZoningDefinition[] specific) =>
    [
        new("Floor area ratio (FAR)", "Total floor area permitted on a plot divided by the plot area. A FAR of 1.75 on a 300 m² plot allows 525 m² of floor area."),
        new("Ground coverage", "The share of the plot that the building footprint may occupy, as a percentage of the plot area."),
        new("Setback", "The open distance kept clear between the building and a plot boundary: front, rear, left or right."),
        new("Restricted building line", "A line measured from the road centre (or a stated reference) beyond which building is not permitted. It can require a larger front setback than the plot setback table."),
        new("Corridor", "The minimum clear width of a common passage or exit corridor, set by the type of occupancy."),
        new("Plot depth and width", "Depth is the plot dimension running away from the primary road front. Width is the frontage dimension along that road."),
        .. specific,
        new("Reading these tables", Reminder)
    ];

    // ---------------------------------------------------------------- Hospet

    private static readonly string[] HospetUseNames = ["Residential", "Commercial", "Public and utility"];

    private static ZoningReferenceSet Hospet()
    {
        var tables = new List<ZoningReferenceTable>();
        tables.Add(new(FarAndCoverage, "Ground coverage by plot area", "Table 3", ["Plot area", .. HospetUseNames],
            Enumerable.Range(0, 5).Select(row => Cells(PlotBands[row],
                Enumerable.Range(0, 3).Select(col => $"{N(HospetZoning.Coverage[row, col])}%"))).ToArray()));
        string[] roadBands = ["Up to 6 m", "Over 6 up to 9 m", "Over 9 and under 12 m", "12 m and over, under 18 m", "18 m and over"];
        tables.Add(new(FarAndCoverage, "Floor area ratio", "Table 3", ["Row", "Plot area", "Road width", .. HospetUseNames],
            Enumerable.Range(0, 5).Select(row => Cells($"{row + 1}", PlotBands[row],
                [roadBands[row], .. Enumerable.Range(0, 3).Select(col => N(HospetZoning.Far[row, col]))])).ToArray(),
            "The FAR row is the lesser of the plot-area row and the road-width row."));
        tables.Add(SetbackPair("Front and rear setback by plot depth", "Table 1", "Plot depth", HospetUseNames, HospetZoning.DepthPairs,
            "Applies to buildings up to 15 m high. Depth runs away from the primary road front."));
        tables.Add(SetbackPair("Side setback by plot width", "Table 1", "Plot width", HospetUseNames, HospetZoning.WidthPairs,
            "Left and right are measured facing the plot from the primary road. A car garage on the right side needs at least 3 m on that side."));
        tables.Add(TallBuildingTable("Table 2",
            TallHeights.Select(height => HospetZoning.Setbacks(HospetUse.Residential, 20, 20, height).Front).ToArray(),
            "Applies equally to all four sides and to every use."));
        tables.Add(new(BuildingLine, "Restricted building line from road centre", "Table 18", ["Road", "Building line from road centre"],
        [
            .. new[] { 18m, 20, 24, 30 }.Select(width => Row($"{N(width)} m wide road",
                M(HospetZoning.BuildingLine(new HospetRoad(HospetSide.North, width))!.Value))),
            .. new (string Name, HospetRoadLine Line)[]
            {
                ("National highway · 21 m right of way", HospetRoadLine.National21), ("National highway · 40 m right of way", HospetRoadLine.National40),
                ("State highway · 21 m right of way", HospetRoadLine.State21), ("State highway · 40 m right of way", HospetRoadLine.State40),
                ("District road · 13 m", HospetRoadLine.District13), ("District road · 25 m", HospetRoadLine.District25)
            }.Select(road => Row(road.Name, M(HospetZoning.BuildingLine(new HospetRoad(HospetSide.North, 12, road.Line))!.Value)))
        ], "Other road widths have no width-based building line. The controlling front setback is the larger of the Table 1 setback and the building line less the distance from the road centre to the plot boundary (half the road width unless surveyed)."));
        tables.Add(new(Parking, "Car parking requirement", "Table 11", ["Occupancy", "Basis", "Spaces required"],
            HospetParkingRows.Select(row => Row(row.Name, row.Basis, row.Rate)).ToArray(),
            "A car space is 12.5 m² (2.50 × 5.00 m) before access aisles. Scooter and cycle parking adds 25% of the car area. Hospitals and nursing homes need at least 195 m² of parking area."));
        tables.Add(new(Corridor, "Minimum corridor width", "Table 12", ["Occupancy", "Minimum width"],
            new (string Name, HospetCorridorUse Use)[]
            {
                ("Residential", HospetCorridorUse.Residential), ("Assembly, auditorium or cinema", HospetCorridorUse.Assembly),
                ("Government office", HospetCorridorUse.GovernmentOffice), ("Educational", HospetCorridorUse.Educational),
                ("Commercial", HospetCorridorUse.Commercial), ("Government hospital", HospetCorridorUse.GovernmentHospital),
                ("Other occupancies", HospetCorridorUse.Other)
            }.Select(entry => Row(entry.Name, M(HospetZoning.Corridor(entry.Use)))).ToArray()));
        tables.Add(new(Other, "Deviation comparison factors", "Scenario", ["Quantity", "Relative change"],
        [
            Row("Floor area ratio", "+5%"), Row("Ground coverage", "+20%")
        ], "A comparison scenario only. It is not a permitted relaxation."));
        return new("hospet", "Hospet", "Hospet Master Plan (Revision 1) · Tables 1–3, 11, 12, 14 and 18",
            CommonDefinitions(
                new ZoningDefinition("Primary front", "The front of the plot on its widest abutting road. When two roads are equally wide the applicant chooses the primary front.")),
            tables);
    }

    public static IReadOnlyList<(HospetParkingUse Use, string Name, string Basis, decimal Divisor)> HospetParkingBases { get; } =
    [
        (HospetParkingUse.Lodging, "Lodge or tourist home", "guest rooms", 8),
        (HospetParkingUse.Hospital, "Hospital", "beds", 15),
        (HospetParkingUse.NursingHome, "Nursing home", "beds", 7),
        (HospetParkingUse.Assembly, "Cinema, auditorium or assembly", "seats", 50),
        (HospetParkingUse.Government, "Government office", "m² carpet area", 150),
        (HospetParkingUse.Retail, "Retail", "m² carpet area", 100),
        (HospetParkingUse.Office, "Office", "m² floor area", 100),
        (HospetParkingUse.Educational, "Educational", "m² administrative area", 200),
        (HospetParkingUse.Industrial, "Industrial", "m² carpet area", 200),
        (HospetParkingUse.KalyanaMantapa, "Kalyana Mantapa", "m² auditorium floor area", 30),
        (HospetParkingUse.Restaurant, "Restaurant", "m² floor area", 75),
        (HospetParkingUse.Hostel, "Hostel", "rooms", 15)
    ];

    private static IEnumerable<(string Name, string Basis, string Rate)> HospetParkingRows =>
    [
        ("Multi-family dwellings", "Dwellings", "1 per 2 dwellings of 75–150 m² carpet area (rounded up), plus 1 per dwelling over 150 m²"),
        .. HospetParkingBases.Select(row => (row.Name, Capital(row.Basis), $"1 per {N(row.Divisor)} {row.Basis} or part")),
        ("Shop", "m² carpet area", "None up to 100 m²; above that 1 per 100 m² or part"),
        ("Storage", "m² area", "1 per 100 m² or part up to 500 m², then 1 per 200 m² or part")
    ];

    private static string Capital(string text) => char.ToUpperInvariant(text[0]) + text[1..];

    private static ZoningReferenceTable SetbackPair(string title, string citation, string heading,
        string[] groups, decimal[,] pairs, string note)
    {
        var (first, second) = heading == "Plot depth" ? ("front", "rear") : ("left", "right");
        return new(Setbacks, title, citation,
            [heading, .. groups.SelectMany(group => new[] { $"{group} {first}", $"{group} {second}" })],
            [.. Enumerable.Range(0, 6).Select(band => Cells(DimensionBands[band],
                Enumerable.Range(0, 6).Select(col => N(pairs[band, col]))))], note);
    }

    private static ZoningReferenceTable TallBuildingTable(string citation, decimal[] setbacks, string note) =>
        new(TallBuildings, "Setback for buildings above 15 m", citation, ["Building height", "Setback on every side"],
            [.. TallLabels.Select((label, row) => Row(label, M(setbacks[row])))], note);

    // ----------------------------------------------------------------- Hampi

    private static ZoningReferenceSet Hampi()
    {
        string[] groups = ["Residential", "Commercial", "Public"];
        var tables = new List<ZoningReferenceTable>
        {
            new(FarAndCoverage, "Ground coverage and FAR in the Core area", "Part A, Table 5",
                ["Plot area", .. groups.SelectMany(group => new[] { $"{group} coverage", $"{group} FAR" })],
                [.. Enumerable.Range(0, 5).Select(row => Cells(PlotBands[row],
                    Enumerable.Range(0, 3).SelectMany(col => new[]
                    {
                        $"{N(HampiZoning.Table5[row, col].Coverage)}%", N(HampiZoning.Table5[row, col].Far)
                    })))],
                "Commercial and public uses also need the public road to exceed a minimum width for the stated FAR; below it a lower FAR row applies:" +
                string.Concat(Enumerable.Range(0, 5).Select(row =>
                    $" {PlotBands[row]} · commercial over {N(HampiZoning.Table5[row, 1].RoadThreshold)} m, public over {N(HampiZoning.Table5[row, 2].RoadThreshold)} m;"))),
            new(FarAndCoverage, "FAR, height and floors by mapped area", "Part A", ["Mapped area", "FAR", "Maximum height", "Maximum floors"],
            [
                Row("Core", "Table 5 above", "8 m", "Not limited by table"),
                Row("Settlement and other clusters", "1.5", "8 m", "2"),
                Row("Kondanayakanahalli cluster", "2", "15 m", "4")
            ], "Regulated monuments limit height to the lower of 8 m and the monument height, in two floors."),
            SetbackPair("Front and rear setback by plot depth", "Part A", "Plot depth", groups, HampiZoning.FrontRear, "Table by building group."),
            SetbackPair("Side setback by plot width", "Part A", "Plot width", groups, HampiZoning.LeftRight,
                "A car garage on the right side needs at least 3 m on that side."),
            new(BuildingLine, "Restricted building line from road centre", "Part A", ["Road class", "Building line"],
                [.. new (string Name, HampiRoadClass Road)[]
                {
                    ("Rural highway", HampiRoadClass.RuralHighway), ("Rural major district road", HampiRoadClass.RuralMajorDistrict),
                    ("Rural other district road", HampiRoadClass.RuralOtherDistrict), ("Village road", HampiRoadClass.Village),
                    ("Urban highway", HampiRoadClass.UrbanHighway), ("Urban major district road", HampiRoadClass.UrbanMajorDistrict)
                }.Select(road => Row(road.Name, M(HampiZoning.BuildingLine(road.Road)!.Value)))]),
            new(Parking, "Car parking requirement", "Part A", ["Building", "Basis", "Spaces required"],
                [.. HampiBuildings.Where(use => use.ParkingInput is not null).Select(use => Row(use.Name, use.ParkingInput!,
                    use.DwellingParking ? "1 per 2 dwellings of 75–150 m² (rounded up), plus 1 per dwelling over 150 m²"
                    : use.Name == "Shop" ? $"None up to 100 m²; above that 1 per {N(use.ParkingDivisor)} m² or part"
                    : $"1 per {N(use.ParkingDivisor)} or part"))],
                "A car space is 13.75 m². Two-wheeler parking adds 25% of the car area. Government hospitals need at least 195 m² of parking."),
            new(Corridor, "Minimum corridor width", "Part A", ["Building", "Minimum width"],
                [.. HampiBuildings.GroupBy(use => use.Corridor).OrderBy(group => group.Key)
                    .Select(group => Row(string.Join(", ", group.Select(use => use.Name).Distinct()), M(group.Key)))])
        };
        return new("hampi", "Hampi", "Hampi Local Planning Area zoning regulations · Part A",
            CommonDefinitions(
                new ZoningDefinition("Mapped area", "The planning zone the parcel sits in: Core, Settlement, a named cluster, Agriculture or Tourism Hub. It decides the permitted uses, FAR and height."),
                new ZoningDefinition("Regulated and prohibited monument", "Protected monuments carry their own prohibited and regulated areas. Building there is limited by the monument rules before any table here applies.")),
            tables);
    }

    private static IEnumerable<HampiBuilding> HampiBuildings =>
        HampiZoning.Residential.Concat(HampiZoning.Commercial).Concat(HampiZoning.Institutional)
            .GroupBy(use => use.Name).Select(group => group.First());

    // ------------------------------------------------------------- Bengaluru

    private static ZoningReferenceSet Bengaluru()
    {
        string[] roads = ["Up to 12 m", "Over 12 up to 18 m", "Over 18 up to 24 m", "Over 24 up to 30 m", "Over 30 m"];
        decimal[] roadWidths = [12, 18, 24, 30, 31];
        string Far(BengaluruZone zone, decimal area, decimal road) =>
            BengaluruZoning.BaseFar(zone, area, road) is decimal far ? N(far) : "Separate review";
        string[] plots = ["Up to 360 m²", "Over 360 up to 1,000 m²", "Over 1,000 up to 2,000 m²", "Over 2,000 up to 4,000 m²"];
        decimal[] plotAreas = [360, 1000, 2000, 4000];
        var tables = new List<ZoningReferenceTable>
        {
            new(FarAndCoverage, "FAR in Residential (Main)", "RMP 2015 Table 10", ["Plot area", .. roads],
                [.. plotAreas.Select((area, row) => Cells(plots[row],
                    roadWidths.Select(road => Far(BengaluruZone.ResidentialMain, area, road))))],
                "The lower of the plot-size and road-width values applies."),
            new(FarAndCoverage, "FAR in the other mapped zones", "RMP 2015 Table 10",
                ["Zone", .. roads],
                [
                    Cells("Residential (Mixed)", roadWidths.Select(road => Far(BengaluruZone.ResidentialMixed, 1000, road))),
                    Cells("Commercial (Central)", roadWidths.Select(road => Far(BengaluruZone.CommercialCentral, 1000, road))),
                    Cells("Commercial (Business)", roadWidths.Select((road, index) => index == 0
                        ? $"{Far(BengaluruZone.CommercialBusiness, 1000, 10)} (under 9 m: {Far(BengaluruZone.CommercialBusiness, 1000, 8)}; exactly 9 m: {Far(BengaluruZone.CommercialBusiness, 1000, 9).ToLowerInvariant()})"
                        : Far(BengaluruZone.CommercialBusiness, 1000, road)))
                ], "Ground coverage is not yet encoded for Bengaluru. Confirm it in RMP 2015."),
            new(Setbacks, "Setbacks for buildings up to 12 m", "RMP 2015 as amended",
                ["Plot area", "Front", "Rear", "One side", "Other side"],
                [.. new (string Label, decimal Area)[] { ("Up to 60 m²", 60), ("Over 60 up to 150 m²", 150), ("Over 150 up to 250 m²", 250) }
                    .Select(band =>
                    {
                        var s = BengaluruZoning.Setbacks(band.Area, 10, 10, 9, 0, true, 0);
                        return Row(band.Label, M(s.Front), M(s.Rear), M(s.Left), M(s.Right));
                    }),
                    Row("Over 250 m²", "12% of depth", "8% of depth", "8% of width", "8% of width")],
                "Plots up to 250 m² may not exceed 12 m in height. For a plot over 250 m² the building height above 12 m and up to 15 m needs 5 m on every side, or with a parking stilt at least 1.5 m at the front and 1 m on the other sides."),
            TallBuildingTable("RMP 2015 as amended",
                TallHeights.Select(height => BengaluruZoning.Setbacks(500, 30, 30, height, 0, true, 0).Front).ToArray(),
                "Height includes any parking stilt. The setback applies to all sides."),
            new(Setbacks, "2003 byelaw comparison: setbacks up to 9.5 m high", "Building Byelaws 2003 Table 4",
                ["Plot dimension", "Residential front / rear", "Residential left / right", "Other uses front / rear", "Other uses left / right"],
                [.. new decimal[] { 6, 9, 12, 18, 24, 30 }.Select((size, band) =>
                {
                    var res = BengaluruZoning.LegacyTable4(BengaluruUse.House, size, size, 9)!;
                    var com = BengaluruZoning.LegacyTable4(BengaluruUse.Retail, size, size, 9)!;
                    return Row(DimensionBands[band], $"{N(res.Front)} / {N(res.Rear)}", $"{N(res.Left)} / {N(res.Right)}",
                        $"{N(com.Front)} / {N(com.Rear)}", $"{N(com.Left)} / {N(com.Right)}");
                })], "Front and rear follow plot depth. Left and right follow plot width."),
            new(BuildingLine, "Restricted building line", "RMP 2015", ["Item", "Value"],
                [Row("Table value", "Not tabulated in ARTO. The calculator takes a confirmed building line from the boundary and raises the front setback to it.")]),
            new(Parking, "Car parking requirement", "RMP 2015 and 2026 Gazettes", ["Use", "Basis", "Spaces required"],
            [
                Row("Retail or office", "Floor area", "1 per 50 m² or part"),
                Row("Restaurant", "Floor area", "1 per 75 m² or part"),
                Row("Hotel", "Floor area", "1 per 80 m² or part"),
                Row("Apartments", "Dwellings", "1 per 2 dwellings under 50 m² (rounded up) plus 1 per dwelling of 50–150 m², plus 10% visitor spaces (rounded up)")
            ], "A car bay is 13.75 m². Small buildings may be exempt, subject to the equivalent parking fee."),
            new(Corridor, "Minimum corridor width", "RMP 2015 Table 24", ["Occupancy", "Minimum width"],
                [Row("House or apartment", "1.2 m"), Row("Restaurant", "2 m"), Row("Other commercial uses", "1.5 m")],
                "Also check exit count, accessibility and the applicable fire rules."),
            new(Other, "Apartment dwelling limit in Residential (Main)", "January 2026 Gazette", ["Condition", "Result"],
            [
                Row("Road under 9 m, or plot of 200 m² or less", "Apartments not permitted"),
                Row("Ring III plot of exactly 360 m²", "Apartments not permitted"),
                Row("Plot over 200 m² and under 360 m²", "Up to 6 dwellings"),
                Row("Ring III plot over 360 m² and up to 750 m²", "Up to 8 dwellings"),
                Row("Any other plot", "Separate review")
            ], "Applies to Residential (Main) only.")
        };
        return new("bbmp", "BBMP (Bengaluru)", "Regional Master Plan 2015 with the January and October 2026 Gazettes",
            CommonDefinitions(
                new ZoningDefinition("Mapped RMP land use", "The Residential (Main), Residential (Mixed), Commercial (Central) or Commercial (Business) designation of the plot in the Master Plan."),
                new ZoningDefinition("Planning ring", "Ring I, II or III around the city centre. The ring decides apartment eligibility.")),
            tables);
    }

    // ---------------------------------------------------------------- Regional

    private static ZoningReferenceSet Belagavi()
    {
        string[] roads = ["Up to 6 m", "Over 6 up to 9 m", "Over 9 up to 12 m", "Over 12 up to 15 m", "Over 15 m"];
        string[] areas = ["Up to 150 m²", "Over 150 up to 300 m²", "Over 300 up to 450 m²", "Over 450 up to 750 m²", "Over 750 m²"];
        string[] belgaumBands = ["Up to 7 m", "Over 7 up to 10 m", "Over 10 up to 13 m", "Over 13 up to 19 m", "Over 19 up to 25 m", "Over 25 m"];
        var tables = new List<ZoningReferenceTable>
        {
            new(FarAndCoverage, "Floor area ratio on roads up to 9 m", "Revision II Table 4",
                ["Road width", "Up to 150 m²", "Over 150 up to 300 m²", "Over 300 m²"],
                [.. Enumerable.Range(0, 2).Select(road => Cells(roads[road],
                    Enumerable.Range(0, 3).Select(area => N(RegionalZoning.BelgaumFar[road, area]))))]),
            new(FarAndCoverage, "Floor area ratio on roads over 9 m", "Revision II Table 4", ["Road width", .. areas],
                [.. Enumerable.Range(2, 3).Select(road => Cells(roads[road],
                    Enumerable.Range(0, 5).Select(area => N(RegionalZoning.BelgaumFar[road, area]))))],
                "Outside the primary area add 0.25 to the FAR. Ground coverage is 75%."),
            new(Setbacks, "Setbacks up to 15 m high", "Revision II Table 2", ["Plot dimension",
                "Residential front / rear", "Residential left / right", "Commercial front / rear", "Commercial left / right"],
                [.. Enumerable.Range(0, 6).Select(band =>
                {
                    var res = RegionalZoning.BelgaumResidential[band];
                    var com = RegionalZoning.BelgaumCommercial[band];
                    return Row(belgaumBands[band], $"{N(res.Front)} / {N(res.Rear)}", $"{N(res.Left)} / {N(res.Right)}",
                        $"{N(com.Front)} / {N(com.Rear)}", $"{N(com.Left)} / {N(com.Right)}");
                })], "Front and rear follow plot depth. Left and right follow plot width. A confirmed building line raises the front setback."),
            new(TallBuildings, "Setback for buildings above 15 m", "Revision II Table 3", ["Building height", "Setback on every side"],
                [.. RegionalHeightRows(RegionalZoning.BelagaviHeightBands)], "The setback applies to all sides, raised at the front to any building line."),
            new(Parking, "Car parking requirement", "Revision II Table 11", ["Use", "Basis", "Spaces required"],
            [
                Row("Retail or office", "Floor area", "None up to 100 m²; above that 1 per 75 m² (rounded to nearest)"),
                Row("Restaurant", "Floor area", "None up to 100 m²; above that 1 per 50 m² (rounded to nearest)"),
                Row("Apartments", "Dwellings", "1 per 2 small dwellings (rounded up), 1 per regular dwelling, plus confirmed spaces for larger units")
            ], "The calculator allows 18 m² per space.")
        };
        return new("belagavi", "Belagavi", "Belgaum Master Plan 2021 · Revision II",
            CommonDefinitions(new ZoningDefinition("Primary area", "The part of the planning area where the standard FAR applies. Outside it the FAR is increased by 0.25 in this calculator.")),
            tables);
    }

    private static ZoningReferenceSet HubballiDharwad()
    {
        string[] plots = ["Up to 250 m²", "Over 250 up to 500 m²", "Over 500 m²"];
        var tables = new List<ZoningReferenceTable>
        {
            new(FarAndCoverage, "Ground coverage", "Revision II Table 10-1", ["Plot area", "Residential", "Commercial"],
                [Row(plots[0], "75%", "80%"), Row(plots[1], "65%", "75%"), Row(plots[2], "55%", "65%")]),
            new(FarAndCoverage, "Floor area ratio", "Revision II Table 10-1", ["Plot area", "Use", "Area", "Road 9 m up to under 12 m", "Road 12 m and over"],
            [
                Row(plots[0], "Residential", "Primary", "1.75", "1.75"), Row(plots[0], "Residential", "Other", "2", "2"),
                Row(plots[1], "Residential", "Primary", "2", "2"), Row(plots[1], "Residential", "Other", "2.5", "2.5"),
                Row(plots[2], "Residential", "Primary", "2", "2.5"), Row(plots[2], "Residential", "Other", "2.5", "2.75"),
                Row(plots[0], "Commercial", "Primary", "1.75", "1.75"), Row(plots[0], "Commercial", "Other", "2", "2"),
                Row(plots[1], "Commercial", "Primary", "2.25", "2.25"), Row(plots[1], "Commercial", "Other", "2.5", "2.5"),
                Row(plots[2], "Commercial", "Primary", "2.25", "2.5"), Row(plots[2], "Commercial", "Other", "2.5", "2.75")
            ], "The lower of the plot-area and road-width band applies. The standard workflow covers public roads of at least 9 m and plots up to 4,000 m²; narrower access needs separate review."),
            new(Setbacks, "Setbacks up to 12 m high", "Revision II Table 10-1", ["Side", "Rule"],
            [
                Row("Front", "1 m when the plot depth is 10 m or less; otherwise 12% of depth"),
                Row("Rear", "None up to 7 m depth; 0.5 m up to 10 m depth; otherwise the larger of 1 m and 8% of depth"),
                Row("Left", "None up to 7 m width; 0.75 m up to 10 m width; otherwise the larger of 1 m and 8% of width"),
                Row("Right", "0.75 m up to 10 m width; otherwise the larger of 1 m and 8% of width")
            ], "Buildings above 12 m (as amended) need at least 4 m on every side. A confirmed building line raises the front setback."),
            new(TallBuildings, "Setback for buildings of 15 m and above", "Revision II Table 10-3 as amended", ["Building height", "Setback on every side"],
                [.. HubballiHeightRows()], "Apartments up to 15 m follow Table 11-1(A) instead."),
            new(Parking, "Car parking requirement", "Revision II Tables 11-1, 11-3 and 11-10", ["Use", "Basis", "Spaces required"],
            [
                Row("Retail", "Floor area", "1 per 75 m² or part"),
                Row("Office and restaurant", "Floor area", "1 per 50 m² or part"),
                Row("Apartments", "Dwellings", "1 per 2 small dwellings (rounded up), 1 per regular dwelling, plus confirmed spaces for larger units")
            ], "A car space is 13.75 m².")
        };
        return new("hubballi-dharwad", "Hubballi–Dharwad", "Hubballi–Dharwad Master Plan 2031 · Revision II",
            CommonDefinitions(new ZoningDefinition("Primary area", "The part of the planning area where the standard FAR applies. Outside it the FAR is increased in this calculator.")),
            tables);
    }

    // ---------------------------------------------------------------- Kalaburagi and Karnataka General

    private static ZoningReferenceSet Kalaburagi()
    {
        string[] plots = ["Up to 250 m²", "Over 250 up to 1,000 m²", "Over 1,000 up to 5,000 m²"];
        string[] residentialRoads = ["Road up to 9 m", "Over 9 up to 12 m", "Over 12 m"];
        string[] areas = ["Up to 250 m²", "Over 250 up to 500 m²", "Over 500 up to 750 m²", "Over 750 up to 1,000 m²",
            "Over 1,000 up to 4,000 m²", "Over 4,000 up to 6,000 m²"];
        (string Label, int Band)[] roads =
            [("Road up to 9 m", 0), ("Over 9 up to 12 m", 1), ("Over 12 up to 15 m", 2), ("Over 15 up to 18 m", 4), ("Over 18 m", 5)];
        var tables = new List<ZoningReferenceTable>
        {
            new(FarAndCoverage, "Floor area ratio for houses and apartments", "Draft Table 4(a)", ["Plot area", .. residentialRoads],
                [.. Enumerable.Range(0, 3).Select(site => Cells(plots[site],
                    Enumerable.Range(0, 3).Select(road => N(2 + Math.Min(site, road) * .5m))))],
                "The lower of the plot-area and road-width values applies. Plots over 5,000 m² need separate review."),
            new(FarAndCoverage, "Floor area ratio for commercial and public use by plot area", "Draft Tables 4(b) and 4(c)",
                ["Plot area", "Commercial", "Public and institutional"],
                [.. Enumerable.Range(0, 6).Select(band => Row(areas[band], N(KalaburagiZoning.CommercialFar[band]), N(KalaburagiZoning.PublicFar[band])))]),
            new(FarAndCoverage, "Floor area ratio for commercial and public use by road width", "Draft Tables 4(b) and 4(c)",
                ["Existing road width", "Commercial", "Public and institutional"],
                [.. roads.Select(road => Row(road.Label, N(KalaburagiZoning.CommercialFar[road.Band]), N(KalaburagiZoning.PublicFar[road.Band])))],
                "The lower of the plot-area and road-width values applies. Public use on a road under 9 m needs confirmation."),
            new(Setbacks, "Setbacks up to 15 m high", "Draft Tables 2(a) and 2(b)", ["Side", "Houses, shops and offices", "Public and institutional"],
            [
                Row("Front", "1 m when the depth is 9 m or less; otherwise 12% of depth, at most 6 m", "1.25 m when the depth is 9 m or less; otherwise 15% of depth"),
                Row("Rear", "0.75 m when the depth is 9 m or less; otherwise 8% of depth, at most 4 m", "1 m when the depth is 9 m or less; otherwise 12% of depth"),
                Row("Left", "The larger of 1 m and 8% of width", "None when the width is 9 m or less; otherwise 12% of width"),
                Row("Right", "As the left side", "1 m when the width is 9 m or less; otherwise 12% of width")
            ], "Exactly 15.00 m is omitted from the draft tables, so the calculator asks for confirmation. A confirmed building line raises the front setback."),
            new(TallBuildings, "Setback for buildings above 15 m", "Draft Table 3", ["Building height", "Setback on every side"],
            [
                .. Enumerable.Range(0, KalaburagiZoning.Heights.Length).Select(band => Row(
                    $"Over {N(band == 0 ? 15 : KalaburagiZoning.Heights[band - 1])} up to {N(KalaburagiZoning.Heights[band])} m", M(KalaburagiZoning.HighRiseSetbacks[band]))),
                Row($"Over {N(KalaburagiZoning.Heights[^1])} m", M(KalaburagiZoning.HighRiseSetbacks[^1]))
            ]),
            new(Other, "Industrial and storage", "Draft Table 6", ["Plot area", "Floor area ratio", "Front", "Other sides", "Minimum road"],
            [
                Row("Up to 230 m²", "1.5", "1 m", "1 m", "9 m"), Row("Over 231 up to 500 m²", "1.5", "4.5 m", "4.5 m", "9 m"),
                Row("Over 501 up to 1,000 m²", "1.25", "4.5 m", "4.5 m", "12 m"), Row("Over 1,001 up to 2,000 m²", "1.25", "6 m", "6 m", "12 m"),
                Row("Over 2,001 up to 3,000 m²", "1", "6 m", "6 m", "12 m"), Row("Over 3,000 up to 6,000 m²", "1", "10 m", "8 m", "12 m")
            ], "Areas between the stated bands have no unambiguous row, so the calculator asks for separate review. A road narrower than the minimum gives no FAR."),
            new(Parking, "Car parking requirement", "As encoded in the calculator",
                ["Use", "Basis", "Spaces required"],
            [
                Row("Houses", "", "Not assessed"),
                Row("Apartments", "Dwellings", "1 per 2 dwellings below 75 m² (rounded up), plus 1 for each larger dwelling"),
                Row("Retail", "Floor area", "None up to 10 m²; above that 1 per 75 m² or part"),
                Row("Office, nursing home, mixed development", "Floor area", "1 per 75 m² or part"),
                Row("Education", "Floor area", "1 per 175 m² or part"),
                Row("Hospitals", "Floor area", "1 per 125 m² or part"),
                Row("Assembly", "Floor area", "1 per 50 m² or part"),
                Row("All other uses", "Floor area", "1 per 100 m² or part"),
                Row("Industrial and storage", "Floor area", "1 per 100 m² or part, plus a service bay per 1,000 m² or part")
            ], $"A car space is {N(KalaburagiZoning.CarBayArea)} m² and a service bay {N(KalaburagiZoning.ServiceBayArea)} m²."),
            new(Corridor, "Minimum corridor width", "As encoded in the calculator", ["Use", "Corridor"],
            [
                Row("Houses and apartments", "1 m"), Row("Government hospitals", "2.4 m"),
                Row("Industrial, storage and public buildings", "1.5 m"), Row("Other uses", "2 m")
            ]),
            new(BuildingLine, "Restricted building line from road centre", "Draft Table 17", ["Road stretch", "Building line from road centre"],
                [.. KalaburagiRoadLines.DraftTable17.Select(line => Row(line.Stretch, M(line.FromCentre)))],
                "Select the stretch and enter the surveyed distance from the boundary to the road centre in the calculator.")
        };
        return new("kalaburagi", "Kalaburagi", KalaburagiZoning.Plan,
            CommonDefinitions(new ZoningDefinition("Primary frontage", "The widest road the plot faces. Where two roads tie, you select the frontage.")),
            tables);
    }

    private static ZoningReferenceSet KarnatakaGeneral()
    {
        string[] residential =
        [
            "Up to 100 m²: front 1.25 m, rear 0 m, left 0 m, right 0.75 m",
            "Over 100 up to 150 m²: front 1.25 m, rear 1 m, left 0 m, right 0.75 m",
            "Over 150 up to 300 m²: front 1.5 m, rear 1 m, sides 1 m (road under 9 m) or 1.2 m",
            "Over 300 up to 500 m²: front 2 to 6 m by road width, other sides 1 m (road under 9 m) or 1.5 m",
            "Over 500 up to 4,000 m²: front 2 to 6 m by road width, other sides 1 m (road under 9 m) or 2.5 m",
            "Over 4,000 m²: 6 m front and 5 m on the other sides"
        ];
        var tables = new List<ZoningReferenceTable>
        {
            new(Setbacks, "Dwelling setbacks up to 15 m high", "Table 4", ["Plot area", "Setbacks"],
                [.. new[] { "Up to 100 m²", "Over 100 up to 150 m²", "Over 150 up to 300 m²", "Over 300 up to 500 m²", "Over 500 up to 4,000 m²", "Over 4,000 m²" }
                    .Select((band, index) => Row(band, residential[index][(residential[index].IndexOf(':') + 2)..]))],
                "Front setback by road width: up to 150 m² is 1.25 m; up to 300 m² is 1.5 m; above that 2 m under a 9 m road, 2.5 m up to 18 m, 3 m up to 30 m, 6 m wider. Left and right may be swapped on plots up to 150 m² with approval."),
            new(Setbacks, "Non-dwelling setbacks up to 15 m high", "Table 4A", ["Plot area", "Setbacks"],
            [
                Row("Up to 150 m²", "Front 1.5 m, no rear or side setback"),
                Row("Over 150 up to 300 m²", "Front 2 m, rear 0 m, sides 1 m"),
                Row("Over 300 up to 500 m²", "Front 2.5 to 6 m by road width, other sides 1.5 m"),
                Row("Over 500 up to 4,000 m²", "Front 2.5 to 6 m by road width, other sides 2 m (road under 9 m) or 2.5 m"),
                Row("Over 4,000 m²", "6 m front and 5 m on the other sides")
            ], "Schools, colleges, hospitals, nursing homes and warehouses over 500 m² need at least 4.5 m on every side. Mixed development takes the larger of the dwelling and non-dwelling distance on each side."),
            new(TallBuildings, "Setback for buildings of 15 m and above", "Table 5", ["Building height", "Setback on every side", "Minimum road width"],
            [
                .. Enumerable.Range(0, KarnatakaZoning.HighRise.Length).Select(index => Row(
                    $"Over {N(index == 0 ? 15 : KarnatakaZoning.HighRise[index - 1].Height)} up to {N(KarnatakaZoning.HighRise[index].Height)} m",
                    M(KarnatakaZoning.HighRise[index].Setback), M(KarnatakaZoning.HighRise[index].Road))),
                Row($"Over {N(KarnatakaZoning.HighRise[^1].Height)} m", "16 m plus 2 m for each 5 m or part above 55 m", "Confirm with the authority")
            ]),
            new(FarAndCoverage, "Industrial plots below 15 m", "Table 6",
                ["Plot area up to", "Front", "Other sides", "Floor area ratio", "Coverage", "Minimum road"],
                [.. KarnatakaZoning.Industrial.Select(row => Row(
                    row.Area == decimal.MaxValue ? "Over 12,200 m²" : $"{N(row.Area)} m²", M(row.Front), M(row.Other), N(row.Far), "65%", M(row.Road)))],
                "Industrial buildings of 15 m and above take the Table 5 setbacks; confirm FAR and coverage with the authority."),
            new(Other, "Open courtyard", "Table 7", ["Check", "Rule"],
            [
                Row("Where it applies", "Non-industrial sites over 300 m² with a courtyard"),
                Row("Minimum sides", "2 m each way"),
                Row("Minimum area", "The larger of 9 m² and the highest wall height squared divided by 25"),
                Row("Setbacks with a courtyard", "1 m up to 500 m², 1.5 m up to 4,000 m², 2.5 m above, or 4.5 m where the large-institution note applies")
            ]),
            new(Other, "Height, floors and minimum use requirements", "Tables 4, 4A and 9", ["Item", "Rule"],
            [
                Row("Height limit below 15 m", "11.5 m (stilt plus 3) on a road under 9 m or a dwelling plot of 150 m² or less; otherwise 15 m"),
                Row("Floors on larger plots", "Stilt plus 4, or basement plus ground plus 3 where the plot is over 300 m² on a road of 9 m or more"),
                Row("Hotel", "Road 12 m, plot 500 m²"), Row("Star hotel", "Road 15 m, plot 2,000 m²"), Row("Higher star hotel", "Road 15 m, plot 4,000 m²"),
                Row("School and college", "Road 12 m and 18 m; confirm the plot area"), Row("Nursing home", "Road 12 m, plot 1,000 m²"),
                Row("Community hall", "Road 12 m, plot 750 m²"), Row("Marriage hall", "Road 18 m, plot 2,000 m²"), Row("Group housing", "Plot 500 m²")
            ], "Floor area ratio and coverage for non-industrial uses are not in these tables. Confirm them with the authority."),
            new(Parking, "Car parking requirement", "Regulations 16–17, 21–22", ["Use", "Basis", "Spaces required"],
            [
                Row("Single dwelling", "Built-up area", "1 space above 100 m²"),
                Row("Multiple dwellings and group housing", "Dwellings", "1 per 2 dwellings of 101–200 m² (rounded up), plus 1 per dwelling above 200 m²"),
                Row("Hotels", "Guest rooms", "1 per 6 rooms"), Row("Private hospitals and nursing homes", "Beds", "1 per 20 beds"),
                Row("Public hospitals", "Beds", "1 per 30 beds"), Row("Assembly halls", "Seats", "1 per 120 seats"),
                Row("Restaurants", "Seats", "1 per 60 seats"), Row("Stadiums", "Seats", "1 per 240 seats"),
                Row("Marriage and community halls", "Floor area", "1 per 50 m²"), Row("Schools and colleges", "Area and seats", "1 per 70 m² of administrative area plus 1 per 120 auditorium seats"),
                Row("Public offices", "Floor area", "1 per 500 m²"), Row("Industrial", "Floor area", "1 per 400 m²"),
                Row("Other uses", "Floor area", "1 per 300 m²")
            ], "A car space is 13.75 m². Warehouses have no parking row.")
        };
        return new("karnataka-general", "Karnataka General", "UDD 16 TTP 2023 (E) · Karnataka Gazette, 19 May 2025",
            CommonDefinitions(new ZoningDefinition("Outside a Local Planning Area", "This set applies only to sites outside a declared Local Planning Area. Inside one, use that authority's own regulations.")),
            tables);
    }

    private static IEnumerable<IReadOnlyList<string>> RegionalHeightRows((decimal Height, decimal Setback)[] bands)
    {
        var lower = 15m;
        foreach (var band in bands)
        {
            yield return Row($"Over {N(lower)} up to {N(band.Height)} m", M(band.Setback));
            lower = band.Height;
        }
        yield return Row($"Over {N(lower)} m", "16 m");
    }

    private static IEnumerable<IReadOnlyList<string>> HubballiHeightRows()
    {
        var bands = RegionalZoning.HubballiHeightBands;
        yield return Row($"15 m up to {N(bands[0].Height)} m", M(bands[0].Setback));
        for (var index = 1; index < bands.Length; index++)
            yield return Row($"Over {N(bands[index - 1].Height)} up to {N(bands[index].Height)} m", M(bands[index].Setback));
        yield return Row($"Over {N(bands[^1].Height)} m", "16 m");
    }
}
