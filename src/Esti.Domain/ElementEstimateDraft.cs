using System.Globalization;

namespace Esti.Domain;

public static class ElementEstimateDraft
{
    public static (WorkDefinition[] Resources, DraftItem[] Items) Build(Project project)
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
            var geometry = MeasuredElementQuantities.Calculate(element, profile.BuildingSetup, profile.ElementSetup);
            Add(geometry.ActivityId, element.Name, geometry.Net, geometry.Unit, geometry.Specification?.SourceId,
                $"{geometry.MeasurementSource} · {geometry.Formula} (v{geometry.FormulaVersion}) · " +
                $"Gross {Metric(geometry.Gross)}; deductions {Metric(geometry.Deductions)} {geometry.Unit}");
            foreach (var finish in WallFinishQuantities.Calculate(element, geometry))
                Add(finish.ActivityId, $"{element.Name} · Face {finish.Finish.Face} · {finish.Finish.Layer}", finish.Net, "m²",
                    finish.Finish.SpecificationSourceId, $"{finish.Finish.MeasurementSource} · {finish.Finish.Basis} · " +
                    $"Gross {Metric(finish.Gross)}; deductions {Metric(finish.Deductions)} m²");
            foreach (var bar in ReinforcementTakeoff.Calculate(element))
                Add(bar.ActivityId, $"{element.Name} · Bar {bar.Bar.Mark}", bar.TotalMassKg, "kg", null,
                    $"{bar.ApprovedReference} · {bar.TotalCount} × {Metric(bar.Bar.CuttingLengthMetres)} m × {Metric(bar.Bar.UnitMassKgPerMetre)} kg/m");
        }
        if (items.Count == 0) throw new ArgumentException("Save measurements for at least one enabled element.");
        return (resources.Values.ToArray(), items.ToArray());

        void Add(string activityId, string description, decimal quantity, string unit, string? source, string trace)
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
            if (work is null) quantitySource += " · Rate requires review";
            var row = new MeasurementRow(Guid.NewGuid().ToString("N"), description, false, "1", Metric(quantity), "", "", "", quantitySource);
            items.Add(new DraftItem(Guid.NewGuid().ToString("N"), "Measured elements", "", description, template,
                work?.Id, work?.Version, [row]));
        }

        static string Metric(decimal value) => value.ToString(CultureInfo.InvariantCulture);
    }
}
