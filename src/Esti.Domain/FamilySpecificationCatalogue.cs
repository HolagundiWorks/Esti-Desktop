namespace Esti.Domain;

public static class FamilySpecificationCatalogue
{
    public static bool IsCompatible(string family, string unit)
    {
        string[] templates = family switch
        {
            "slabs" or "rcc-vertical" or "rcc-horizontal" or "foundations" => ["volume", "weight", "area"],
            "stairs" => ["volume", "weight", "area"],
            "masonry" => ["volume", "area"],
            "finishes" => ["area", "length"],
            "commercial-envelope" => ["area", "weight"],
            "fabrication" => ["weight", "length", "area"],
            "earthworks" => ["volume", "area"],
            _ => []
        };
        return templates.Length == 0 ? MeasurementTemplate.ForRateUnit(unit).Count > 0 :
            templates.Any(template => MeasurementCalculator.Compatible(unit, MeasurementTemplate.Find(template)));
    }

    public static bool IsRelated(string family, ProjectSpecification specification)
    {
        if (!IsCompatible(family, specification.Unit)) return false;
        if (BimSorCrosswalk.Find(specification) is { } mapped)
            return mapped.Families.Contains(family, StringComparer.Ordinal);
        string[] terms = family switch
        {
            "earthworks" => ["earth work", "earthwork", "excavation", "backfill", "site clearing"],
            "foundations" => ["foundation", "footing", "raft", "pile cap", "piling"],
            "rcc-vertical" => ["column", "shear wall", "retaining wall", "vertical rcc"],
            "rcc-horizontal" => ["beam", "lintel", "horizontal rcc"],
            "slabs" => ["slab", "rcc flooring"],
            "stairs" => ["stair", "tread", "riser", "ramp"],
            "masonry" => ["masonry", "brick work", "brickwork", "block work", "blockwork", "brick wall"],
            "openings" => ["door", "window", "shutter", "ventilator"],
            "finishes" => ["finish", "paint", "plaster", "tile", "flooring", "ceiling", "skirting"],
            "fabrication" => ["fabricat", "structural steel", "steel work", "railing", "weld"],
            "commercial-envelope" => ["glazing", "cladding", "curtain wall", "aluminium composite"],
            "substructure" => ["pedestal", "plinth", "foundation masonry", "basement retaining"],
            "roofing" => ["roofing", "roof covering", "roof sheet", "flashing", "gutter"],
            "external-openings" => ["external door", "window", "ventilator"],
            "partitions" => ["partition", "internal wall", "gypsum board"],
            "protection" => ["waterproof", "anti-termite", "damp proof", "joint sealing"],
            "services" => ["water supply", "drainage", "sanitary", "pipe fitting", "wash basin", "water closet"],
            "external-development" => ["paving", "kerb", "compound wall", "entrance gate", "external drain"],
            "special-works" => ["energy conservation", "thermal insulation", "specialised installation"],
            "existing-works" => ["dismantling", "demolition", "renovation", "repair"],
            _ => []
        };
        return specification.ParentSpecifications.Append(specification.Specification).Append(specification.Category)
            .Any(text => terms.Any(term => text.Contains(term, StringComparison.OrdinalIgnoreCase)));
    }
}
