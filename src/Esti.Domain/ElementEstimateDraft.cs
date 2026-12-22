using System.Globalization;

namespace Esti.Domain;

public sealed record ElementDraftDecision(string ActivityId, decimal? ContractQuantity, string? CoveringActivityId, string Reference)
{
    public string? SpecificationSourceId { get; init; }
}

public static class ElementEstimateDraft
{
    private static string CadNote(MeasuredElement element) =>
        string.Concat(new[] { element.CadLength, element.CadArea, element.CadCount }.OfType<CadRowEvidence>().Select(row => $" · {row.Describe()}"));

    private sealed record Dimensions(string Description, long Count, decimal A, decimal? B = null, decimal? C = null, bool Deduct = false);

    public static bool HasMeasuredScope(ProjectProfile profile)
    {
        var enabled = EnabledFamilies(profile);
        return (profile.MeasuredElements ?? []).Any(element => enabled.Contains(element.FamilyId)) ||
            (enabled.Contains("finishes") && profile.RoomFinishes is { Count: > 0 });
    }

    private static HashSet<string> EnabledFamilies(ProjectProfile profile) =>
        (profile.ElementSetup?.Families ?? []).Where(family => family.Enabled)
            .Select(family => family.FamilyId).ToHashSet(StringComparer.Ordinal);

    public static (WorkDefinition[] Resources, DraftItem[] Items) Build(Project project,
        IReadOnlyList<ElementDraftDecision>? decisions = null)
    {
        var profile = project.Details.Profile;
        var enabled = EnabledFamilies(profile);
        var buildings = (profile.BuildingSetup?.Buildings ?? []).ToDictionary(item => item.Id, StringComparer.Ordinal);
        var specs = (profile.Specifications ?? []).ToDictionary(item => item.SourceId, StringComparer.Ordinal);
        var resources = new Dictionary<(string, long), WorkDefinition>();
        var items = new List<DraftItem>();
        foreach (var element in profile.MeasuredElements ?? [])
        {
            if (!enabled.Contains(element.FamilyId)) continue;
            var geometry = MeasuredElementQuantities.Calculate(element, profile.BuildingSetup, profile.ElementSetup, profile.MeasuredElementTypes);
            Add(element.BuildingId, element.BaseLevelId, geometry.ActivityId, element.Name, geometry.Net, geometry.Unit, geometry.Specification?.SourceId,
                $"{geometry.MeasurementSource} · {geometry.Formula} (v{geometry.FormulaVersion}) · " +
                $"Gross {Metric(geometry.Gross)}; deductions {Metric(geometry.Deductions)} {geometry.Unit}{CadNote(element)}", element.LengthEvidence ?? element.CountEvidence,
                geometry.Specification?.Scope, Inputs(element, geometry));
            foreach (var finish in WallFinishQuantities.Calculate(element, geometry))
                Add(element.BuildingId, element.BaseLevelId, finish.ActivityId, $"{element.Name} · Face {finish.Finish.Face} · {finish.Finish.Layer}", finish.Net, "m²",
                    finish.Finish.SpecificationSourceId, $"{finish.Finish.MeasurementSource} · {finish.Finish.Basis} · " +
                    $"Gross {Metric(finish.Gross)}; deductions {Metric(finish.Deductions)} m²", element.LengthEvidence ?? element.CountEvidence);
            foreach (var finish in WallFinishQuantities.Calculate(element, geometry).Where(item => item.Reveals > 0))
                Add(element.BuildingId, element.BaseLevelId, $"{finish.ActivityId}:reveals",
                    $"{element.Name} · Face {finish.Finish.Face} · {finish.Finish.Layer} reveals", finish.Reveals, "m²",
                    finish.Finish.SpecificationSourceId, $"{finish.Finish.MeasurementSource} · Depth {Metric(finish.Finish.RevealDepthMetres!.Value)} m · " +
                    (finish.Finish.RevealsIncludeSill ? "jambs, head and sill" : "jambs and head"), element.LengthEvidence ?? element.CountEvidence);
            foreach (var bar in ReinforcementTakeoff.Calculate(element))
                Add(element.BuildingId, element.BaseLevelId, bar.ActivityId, $"{element.Name} · Bar {bar.Bar.Mark}", bar.TotalMassKg, "kg", null,
                    $"{bar.ApprovedReference} · {bar.TotalCount} × {Metric(bar.Bar.CuttingLengthMetres)} m × {Metric(bar.Bar.UnitMassKgPerMetre)} kg/m",
                    inputs: ("steel", [new($"Bar {bar.Bar.Mark}", bar.TotalCount, bar.Bar.CuttingLengthMetres, bar.Bar.UnitMassKgPerMetre)]));
        }
        if (enabled.Contains("finishes"))
            foreach (var finish in profile.RoomFinishes ?? [])
            {
                Add(finish.BuildingId, finish.LevelId, $"{finish.Id}:room-finish", $"{finish.Room} · {finish.Surface}", finish.NetArea, "m²",
                    finish.SpecificationSourceId, $"{finish.Source} · Gross {Metric(finish.GrossArea)}; excluded {Metric(finish.ExcludedArea)} m²");
                foreach (var layer in finish.Layers ?? [])
                    Add(finish.BuildingId, finish.LevelId, $"{finish.Id}:room-finish:{layer.Id}", $"{finish.Room} · {finish.Surface} · {layer.Name}",
                        finish.NetArea, "m²", layer.SpecificationSourceId,
                        $"{finish.Source} · Gross {Metric(finish.GrossArea)}; excluded {Metric(finish.ExcludedArea)} m²");
            }
        if (items.Count == 0) throw new ArgumentException("Save measurements for at least one enabled element or room finish.");
        if (decisions is { Count: > 0 })
        {
            var byActivity = items.ToDictionary(item => item.ElementActivityId!, StringComparer.Ordinal);
            var chosen = new Dictionary<string, ElementDraftDecision>(StringComparer.Ordinal);
            foreach (var decision in decisions)
            {
                if (decision is null || string.IsNullOrWhiteSpace(decision.ActivityId) ||
                    !byActivity.ContainsKey(decision.ActivityId) || !chosen.TryAdd(decision.ActivityId, decision) ||
                    string.IsNullOrWhiteSpace(decision.Reference) || decision.ContractQuantity is <= 0 ||
                    (decision.ContractQuantity is null && decision.CoveringActivityId is null && decision.SpecificationSourceId is null))
                    throw new ArgumentException("Provide one documented contract decision per affected activity.");
            }
            for (var index = 0; index < items.Count; index++)
            {
                var item = items[index];
                if (!chosen.TryGetValue(item.ElementActivityId!, out var decision)) continue;
                CompositeRateCoverage? coverage = null;
                if (decision.CoveringActivityId is { } key)
                {
                    if (!byActivity.TryGetValue(key, out var covering) || key == decision.ActivityId ||
                        chosen.GetValueOrDefault(key)?.CoveringActivityId is not null)
                        throw new ArgumentException("Composite coverage must identify a different activity that is billed directly.");
                    coverage = new(covering.Id, decision.Reference.Trim());
                }
                var row = item.Rows[0];
                var geometric = MeasurementCalculator.Calculate(item).Net!.Value;
                var notes = $"Geometric quantity {Metric(geometric)} · Contract reference {decision.Reference.Trim()}";
                if (coverage is not null) notes += $" · Covered by activity {decision.CoveringActivityId}";
                if (decision.SpecificationSourceId is { } source)
                {
                    if (!specs.TryGetValue(source, out var replacement) ||
                        !MeasurementCalculator.Compatible(replacement.Unit, MeasurementTemplate.Find(item.Template)))
                        throw new ArgumentException("Choose a saved work specification with a unit compatible with this activity.");
                    var work = Pin(replacement, item.Template);
                    item = item with { ResourceId = work?.Id, ResourceVersion = work?.Version };
                    notes += $" · Activity specification override {replacement.Code} · {replacement.Source}";
                    if (BimSorCrosswalk.Find(replacement)?.Review is { } review) notes += $" · Review: {review}";
                    if (work is null) notes += " · Override rate requires review";
                }
                var rows = item.Rows.Select(entry => entry with { Notes = $"{entry.Notes} · {notes}" }).ToArray();
                if (decision.ContractQuantity is { } value)
                {
                    item = item with { Template = DirectTemplate(MeasurementTemplate.Find(item.Template).Unit) };
                    rows = [row with { Count = "1", A = Metric(value), B = "", C = "", Notes = $"{row.Notes} · {notes}" }];
                }
                items[index] = item with { CoveredBy = coverage, Rows = rows };
            }
        }
        var used = items.Where(item => item.ResourceId is not null && item.ResourceVersion is not null)
            .Select(item => (item.ResourceId!, item.ResourceVersion!.Value)).ToHashSet();
        return (resources.Where(entry => used.Contains(entry.Key)).Select(entry => entry.Value).ToArray(), items.ToArray());

        WorkDefinition? Pin(ProjectSpecification? specification, string template)
        {
            if (specification?.CatalogueWork is not { } work ||
                !MeasurementCalculator.Compatible(work.Unit, MeasurementTemplate.Find(template))) return null;
            var key = (work.Id, work.Version);
            if (resources.TryGetValue(key, out var pinned) && pinned != work)
                throw new ArgumentException("Element specifications contain conflicting definitions for one rate version.");
            resources[key] = work;
            return work;
        }

        void Add(string buildingId, string levelId, string activityId, string description, decimal quantity, string unit, string? source,
            string trace, DrawingEvidence? drawing = null, SpecificationScope? scope = null,
            (string Template, Dimensions[] Rows)? inputs = null)
        {
            if (quantity == 0) return;
            var template = inputs?.Template ?? DirectTemplate(unit);
            var spec = source is null ? null : specs.GetValueOrDefault(source);
            var work = Pin(spec, template);
            var quantitySource = $"Activity {activityId} · {trace}";
            if (source is not null) quantitySource += $" · Specification {spec?.Code ?? source}";
            if (spec is not null && BimSorCrosswalk.Find(spec)?.Review is { } review) quantitySource += $" · Review: {review}";
            if (scope is not null) quantitySource += $" · Specification scope {scope}";
            if (drawing is not null)
                quantitySource += $" · Drawing {drawing.DrawingId} · SHA-256 {drawing.Hash} · Page {drawing.Page} · Entity {drawing.Entity}";
            if (work is null) quantitySource += " · Rate requires review";
            var rows = (inputs?.Rows ?? [new(description, 1, quantity)]).Select(input =>
                new MeasurementRow(Guid.NewGuid().ToString("N"), input.Description, input.Deduct,
                    input.Count.ToString(CultureInfo.InvariantCulture), Metric(input.A),
                    input.B is { } b ? Metric(b) : "", input.C is { } c ? Metric(c) : "", "", quantitySource)).ToArray();
            var building = buildings.GetValueOrDefault(buildingId);
            var level = building?.Levels.FirstOrDefault(item => item.Id == levelId);
            items.Add(new DraftItem(Guid.NewGuid().ToString("N"), building?.Name ?? "Measured elements", level?.Name ?? "", description, template,
                work?.Id, work?.Version, rows) { ElementActivityId = activityId, SourceDrawing = drawing });
        }

        static string Metric(decimal value) => value.ToString(CultureInfo.InvariantCulture);
    }

    private static string DirectTemplate(string unit) => unit switch { "m²" => "area", "kg" => "weight", _ => "volume" };

    private static (string Template, Dimensions[] Rows)? Inputs(MeasuredElement element, ElementQuantity geometry)
    {
        var row = new Dimensions(element.Name, element.Count, element.Length, element.BreadthOrThickness, element.FootingThickness);
        if (MeasuredElement.SupportsAreaPlane(element.Kind))
            return (element.AreaPlane switch { AreaPlane.BreadthHeight => "breadth-height", AreaPlane.LengthHeight => "wall", _ => "floor" }, [row]);
        if (element.Kind == MeasuredElementKind.FabricatedMember)
            return ("steel", [row with { B = element.ApprovedUnitMass }]);
        if (element.Kind == MeasuredElementKind.MasonryWall)
        {
            if (element.OpeningArea > 0) return null;
            var gross = row with { C = geometry.Steps.Single(step => step.Id == "height").Value };
            var openings = (element.WallOpenings ?? []).Select(opening =>
                new Dimensions($"Opening {opening.Mark}", 1, opening.RoughWidthMetres,
                    element.BreadthOrThickness, opening.RoughHeightMetres, Deduct: true));
            return ("masonry", [gross, .. openings]);
        }
        return (element.Kind switch
        {
            MeasuredElementKind.RectangularSlab or MeasuredElementKind.StairLanding or MeasuredElementKind.StairWaist => "slab",
            MeasuredElementKind.RectangularColumn => "column",
            MeasuredElementKind.RectangularBeam => "beam",
            _ => "excavation"
        }, [row]);
    }
}
