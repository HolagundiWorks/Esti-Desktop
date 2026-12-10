namespace Esti.Domain;

public sealed record BimSorLink(string Document, string Code, string Activity, IReadOnlyList<string> Families,
    string? Review = null);

public static class BimSorCrosswalk
{
    private static readonly BimSorLink[] Links =
    [
        new("WORKS1.pdf", "1.6.1", "Manual excavation", ["earthworks", "foundations"], "Alternative to mechanical excavation."),
        new("WORKS1.pdf", "1.16.1", "Mechanical excavation", ["earthworks", "foundations"], "Alternative to manual excavation."),
        new("WORKS1.pdf", "1.10", "Backfill", ["earthworks", "foundations"]),
        new("WORKS1.pdf", "1.12", "Sand fill", ["earthworks", "substructure"]),
        new("WORKS1.pdf", "2.1.2", "PCC levelling course", ["foundations", "substructure"]),
        new("WORKS1.pdf", "2.1.3", "PCC levelling course", ["foundations", "substructure"]),
        new("WORKS1.pdf", "2.2.1.1", "Foundation concrete", ["foundations"], "Review reinforcement and formwork separately."),
        new("WORKS1.pdf", "2.2.2.1", "Foundation concrete", ["foundations"], "Review reinforcement and formwork separately."),
        new("WORKS1.pdf", "2.2.3.1", "Foundation concrete", ["foundations"], "Review reinforcement and formwork separately."),
        new("WORKS3.pdf", "4.1", "Anti-termite treatment", ["protection", "foundations"], "Apply only when specified."),
        new("WORKS3.pdf", "6.1", "Foundation masonry", ["substructure", "foundations"]),
        new("WORKS3.pdf", "6.4", "Foundation masonry", ["substructure", "foundations"], "Verify the source area unit before measurement."),
        new("WORKS3.pdf", "6.8", "Superstructure masonry", ["masonry", "partitions"]),
        new("WORKS3.pdf", "6.26", "AAC masonry", ["masonry", "partitions"]),
        new("WORKS3.pdf", "6.31", "AAC masonry", ["masonry", "partitions"], "Includes RCC bands. Review coverage before billing them separately."),
        new("WORKS3.pdf", "6.32", "Area-based blockwork", ["masonry", "partitions"]),
        new("WORKS3.pdf", "6.33", "Area-based blockwork", ["masonry", "partitions"]),
        new("WORKS3.pdf", "6.34", "Area-based blockwork", ["masonry", "partitions"]),
        new("WORKS3.pdf", "7.1.1", "Sheet roofing", ["roofing"]),
        new("WORKS3.pdf", "11.32", "Reinforcement", ["foundations", "rcc-vertical", "rcc-horizontal", "slabs", "stairs"]),
        new("WORKS3.pdf", "11.33", "Cut-and-bend reinforcement", ["foundations", "rcc-vertical", "rcc-horizontal", "slabs", "stairs"]),
        new("WORKS3.pdf", "11.54", "Aluminium formwork", ["foundations", "rcc-vertical", "rcc-horizontal", "slabs", "stairs"]),
        new("WORKS3.pdf", "15.4", "Retaining wall waterproofing", ["protection", "substructure"]),
        new("WORKS3.pdf", "15.5", "Below-grade waterproofing", ["protection", "foundations", "substructure"]),
        new("WORKS3.pdf", "15.6", "Water tank waterproofing", ["protection", "services"]),
        new("WORKS3.pdf", "18.1", "Aluminium glazing sections", ["commercial-envelope"]),
        new("WORKS3.pdf", "18.2", "Structural glazing", ["commercial-envelope"])
    ];

    private static readonly IReadOnlyDictionary<string, BimSorLink> ByCode =
        Links.ToDictionary(item => item.Code, StringComparer.Ordinal);

    public static BimSorLink? Find(ProjectSpecification specification) =>
        ByCode.TryGetValue(specification.Code, out var row) &&
        string.Equals(specification.Source.Split('·', 2)[0].Trim(), row.Document, StringComparison.OrdinalIgnoreCase)
            ? row : null;
}
