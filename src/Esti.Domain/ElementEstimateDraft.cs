using System.Globalization;

namespace Esti.Domain;

public sealed record ElementDraftDecision(string ActivityId, decimal? ContractQuantity, string? CoveringActivityId, string Reference);

public static class ElementEstimateDraft
{
    public static (WorkDefinition[] Resources, DraftItem[] Items) Build(Project project,
        IReadOnlyList<ElementDraftDecision>? decisions = null)
    {
        var profile = project.Details.Profile;
        var enabled = (profile.ElementSetup?.Families ?? []).Where(family => family.Enabled)
            .Select(family => family.FamilyId).ToHashSet(StringComparer.Ordinal);
        var specs = (profile.Specifications ?? []).ToDictionary(item => item.SourceId, StringComparer.Ordinal);
        var resources = new Dictionary<(string, long), WorkDefinition>();
        var items = new List<DraftItem>();
        foreach (var element in profile.MeasuredElements ?? [])
        {
            if (!enabled.Contains(element.FamilyId)) continue;
            var geometry = MeasuredElementQuantities.Calculate(element, profile.BuildingSetup, profile.ElementSetup, profile.MeasuredElementTypes);
            Add(geometry.ActivityId, element.Name, geometry.Net, geometry.Unit, geometry.Specification?.SourceId,
                $"{geometry.MeasurementSource} · {geometry.Formula} (v{geometry.FormulaVersion}) · " +
                $"Gross {Metric(geometry.Gross)}; deductions {Metric(geometry.Deductions)} {geometry.Unit}", element.LengthEvidence);
            foreach (var finish in WallFinishQuantities.Calculate(element, geometry))
                Add(finish.ActivityId, $"{element.Name} · Face {finish.Finish.Face} · {finish.Finish.Layer}", finish.Net, "m²",
                    finish.Finish.SpecificationSourceId, $"{finish.Finish.MeasurementSource} · {finish.Finish.Basis} · " +
                    $"Gross {Metric(finish.Gross)}; deductions {Metric(finish.Deductions)} m²", element.LengthEvidence);
            foreach (var bar in ReinforcementTakeoff.Calculate(element))
                Add(bar.ActivityId, $"{element.Name} · Bar {bar.Bar.Mark}", bar.TotalMassKg, "kg", null,
                    $"{bar.ApprovedReference} · {bar.TotalCount} × {Metric(bar.Bar.CuttingLengthMetres)} m × {Metric(bar.Bar.UnitMassKgPerMetre)} kg/m");
        }
        if (enabled.Contains("finishes"))
            foreach (var finish in profile.RoomFinishes ?? [])
                Add($"{finish.Id}:room-finish", $"{finish.Room} · {finish.Surface}", finish.NetArea, "m²",
                    finish.SpecificationSourceId, $"{finish.Source} · Gross {Metric(finish.GrossArea)}; excluded {Metric(finish.ExcludedArea)} m²");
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
                    (decision.ContractQuantity is null && decision.CoveringActivityId is null))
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
                var row = item.Rows.Single();
                var notes = $"{row.Notes} · Geometric quantity {row.A} · Contract reference {decision.Reference.Trim()}";
                if (coverage is not null) notes += $" · Covered by activity {decision.CoveringActivityId}";
                items[index] = item with { CoveredBy = coverage, Rows = [row with
                    { A = decision.ContractQuantity is { } value ? Metric(value) : row.A, Notes = notes }] };
            }
        }
        return (resources.Values.ToArray(), items.ToArray());

        void Add(string activityId, string description, decimal quantity, string unit, string? source, string trace,
            DrawingEvidence? drawing = null)
        {
            if (quantity == 0) return;
            var template = unit switch { "m²" => "area", "kg" => "weight", _ => "volume" };
            var spec = source is null ? null : specs.GetValueOrDefault(source);
            var work = spec?.CatalogueWork;
            if (work is not null && !MeasurementCalculator.Compatible(work.Unit, MeasurementTemplate.Find(template))) work = null;
            if (work is not null)
            {
                var key = (work.Id, work.Version);
                if (resources.TryGetValue(key, out var pinned) && pinned != work)
                    throw new ArgumentException("Element specifications contain conflicting definitions for one rate version.");
                resources[key] = work;
            }
            var quantitySource = $"Activity {activityId} · {trace}";
            if (source is not null) quantitySource += $" · Specification {spec?.Code ?? source}";
            if (drawing is not null)
                quantitySource += $" · Drawing {drawing.DrawingId} · SHA-256 {drawing.Hash} · Page {drawing.Page} · Entity {drawing.Entity}";
            if (work is null) quantitySource += " · Rate requires review";
            var row = new MeasurementRow(Guid.NewGuid().ToString("N"), description, false, "1", Metric(quantity), "", "", "", quantitySource);
            items.Add(new DraftItem(Guid.NewGuid().ToString("N"), "Measured elements", "", description, template,
                work?.Id, work?.Version, [row]) { ElementActivityId = activityId, SourceDrawing = drawing });
        }

        static string Metric(decimal value) => value.ToString(CultureInfo.InvariantCulture);
    }
}
