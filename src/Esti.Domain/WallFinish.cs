namespace Esti.Domain;

public enum WallFace { A, B }
public enum FinishLayer { Plaster, Paint, Cladding }
public enum FinishAreaBasis { GrossFace, DeductAllMeasuredOpenings }

public sealed record WallFinish(WallFace Face, FinishLayer Layer, FinishAreaBasis Basis,
    string SpecificationSourceId, string MeasurementSource);

public sealed record WallFinishQuantity(string ActivityId, WallFinish Finish, decimal Gross, decimal Deductions, decimal Net);

public static class WallFinishQuantities
{
    public static void Validate(MeasuredElement wall)
    {
        if (wall.Finishes is null) return;
        var slots = new HashSet<(WallFace, FinishLayer)>();
        if (wall.Kind != MeasuredElementKind.MasonryWall || wall.Finishes.Any(finish =>
            finish is null || !Enum.IsDefined(finish.Face) || !Enum.IsDefined(finish.Layer) ||
            !Enum.IsDefined(finish.Basis) || string.IsNullOrWhiteSpace(finish.SpecificationSourceId) ||
            string.IsNullOrWhiteSpace(finish.MeasurementSource) || !slots.Add((finish.Face, finish.Layer))))
            throw new ArgumentException("Assign at most one specification per wall face and finish layer, with a measurement source.");
    }

    public static IReadOnlyList<WallFinishQuantity> Calculate(MeasuredElement wall, ElementQuantity geometry)
    {
        Validate(wall);
        if (wall.Finishes is not { Count: > 0 } finishes) return [];
        if (geometry.ElementId != wall.Id) throw new ArgumentException("The finish must use its host wall geometry.");
        var faceArea = geometry.Steps.Single(step => step.Id == "face").Value;
        var openingArea = geometry.Steps.Single(step => step.Id == "openings").Value;
        return finishes.Select(finish =>
        {
            var deductions = finish.Basis == FinishAreaBasis.DeductAllMeasuredOpenings ? openingArea : 0;
            return new WallFinishQuantity($"{wall.Id}:finish:{finish.Face}:{finish.Layer}", finish,
                faceArea, deductions, faceArea - deductions);
        }).ToArray();
    }
}
