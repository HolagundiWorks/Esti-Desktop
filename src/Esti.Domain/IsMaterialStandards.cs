namespace Esti.Domain;

/// <summary>A Bureau of Indian Standards publication that specifies a material or governs its use in the works.</summary>
public sealed record IsStandard(string Category, string Number, string Title, string Classes);

/// <summary>
/// A reference list of the BIS standards that material specifications usually cite. It holds the standard number, title and the
/// grades or classes it defines, never the standard's text. Editions change, so confirm each entry against the current BIS
/// publication before it is written into a contract specification (decision D-13).
/// </summary>
public static class IsMaterialStandards
{
    public const string Disclaimer = "Reference list of standard numbers, titles and classes. Confirm the current edition with BIS before citing it in a contract.";

    public static readonly IReadOnlyList<IsStandard> All =
    [
        new("Cement", "IS 269:2015", "Ordinary Portland cement", "33, 43 and 53 grade"),
        new("Cement", "IS 1489 (Part 1):2015", "Portland pozzolana cement: fly ash based", "Single grade"),
        new("Cement", "IS 455:2015", "Portland slag cement", "Single grade"),
        new("Cement", "IS 12330:1988", "Sulphate resisting Portland cement", "Single grade"),
        new("Cement", "IS 8041:1990", "Rapid hardening Portland cement", "Single grade"),
        new("Cement", "IS 16415:2015", "Composite cement", "Single grade"),
        new("Cement", "IS 3466:1988", "Masonry cement", "Single grade"),
        new("Aggregates and water", "IS 383:2016", "Coarse and fine aggregate for concrete", "Zones I to IV for fine aggregate; graded and single-size coarse aggregate"),
        new("Aggregates and water", "IS 2386 (Parts 1 to 8)", "Methods of test for aggregates for concrete", "Test methods"),
        new("Aggregates and water", "IS 1542:1992", "Sand for plaster", "Grading zones"),
        new("Aggregates and water", "IS 456:2000 cl 5.4", "Water for mixing and curing concrete", "Requirements in the concrete code"),
        new("Concrete", "IS 456:2000", "Plain and reinforced concrete: code of practice", "M10 to M80 grades"),
        new("Concrete", "IS 10262:2019", "Concrete mix proportioning: guidelines", "Mix design method"),
        new("Concrete", "IS 4926:2003", "Ready-mixed concrete: code of practice", "Ready-mixed supply"),
        new("Concrete", "IS 9103:1999", "Concrete admixtures: specification", "Admixture types"),
        new("Reinforcement", "IS 1786:2008", "High strength deformed steel bars and wires for concrete reinforcement", "Fe 415, Fe 500, Fe 500D, Fe 550, Fe 550D and the S grades"),
        new("Reinforcement", "IS 432 (Part 1):1982", "Mild steel and medium tensile steel bars and hard-drawn steel wire for concrete reinforcement", "Plain mild steel bars, Fe 250"),
        new("Reinforcement", "IS 2502:1963", "Code of practice for bending and fixing of bars for concrete reinforcement", "Bending, hooks and fixing"),
        new("Reinforcement", "SP 34:1987", "Handbook on concrete reinforcement and detailing", "Detailing and bar schedules"),
        new("Reinforcement", "IS 13920:2016", "Ductile design and detailing of reinforced concrete structures subjected to seismic forces", "Seismic detailing"),
        new("Reinforcement", "IS 1566:1982", "Plain hard-drawn steel wire fabric for concrete reinforcement", "Welded wire fabric"),
        new("Reinforcement", "IS 280:2006", "Mild steel wire for general engineering purposes", "Binding wire"),
        new("Structural steel", "IS 2062:2011", "Hot rolled medium and high tensile structural steel", "E250, E300, E350, E410 and E450 grades"),
        new("Structural steel", "IS 800:2007", "General construction in steel: code of practice", "Limit state design"),
        new("Masonry", "IS 1077:1992", "Common burnt clay building bricks", "Classes 3.5 to 40"),
        new("Masonry", "IS 12894:2002", "Pulverized fuel ash lime bricks", "Classes 7.5 to 12.5"),
        new("Masonry", "IS 2185 (Part 1):2005", "Concrete masonry units: hollow and solid concrete blocks", "Hollow and solid blocks"),
        new("Masonry", "IS 2212:1991", "Brickwork: code of practice", "Brickwork construction"),
        new("Masonry", "IS 2250:1981", "Preparation and use of masonry mortars: code of practice", "Mortar mixes"),
        new("Masonry", "IS 1597 (Part 1):1992", "Construction of stone masonry: rubble stone masonry", "Rubble masonry"),
        new("Finishes", "IS 1661:1972", "Application of cement and cement-lime plaster finishes: code of practice", "Plastering"),
        new("Finishes", "IS 15622:2017", "Pressed ceramic tiles: specification", "Ceramic and vitrified tile groups by water absorption"),
        new("Finishes", "IS 1237:2012", "Cement concrete flooring tiles", "Flooring tiles"),
        new("Finishes", "IS 777:1988", "Glazed earthenware tiles", "Wall tiles"),
        new("Finishes", "IS 15477:2019", "Adhesives for tiles", "Tile adhesive classes"),
        new("Finishes", "IS 1443:1972", "Laying and finishing of cement concrete flooring tiles: code of practice", "Tile laying"),
        new("Finishes", "IS 2395 (Part 1):1994", "Painting of concrete, masonry and plaster surfaces: code of practice", "Preparation and painting"),
        new("Glass", "IS 14900:2018", "Transparent float glass", "Float glass"),
        new("Glass", "IS 2553 (Part 1):2018", "Safety glass: general purpose", "Toughened and laminated glass")
    ];

    public static IReadOnlyList<string> Categories => All.Select(item => item.Category).Distinct().ToArray();

    public static IReadOnlyList<IsStandard> Find(string? category, string? text) => All
        .Where(item => string.IsNullOrWhiteSpace(category) || item.Category.Equals(category, StringComparison.OrdinalIgnoreCase))
        .Where(item => string.IsNullOrWhiteSpace(text) ||
            $"{item.Number} {item.Title} {item.Classes}".Contains(text.Trim(), StringComparison.OrdinalIgnoreCase))
        .ToArray();
}
