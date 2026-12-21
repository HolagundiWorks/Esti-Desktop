using Esti.Domain;

namespace Esti.Application;

/// <summary>What the project already knows about an Esti CAD Kit takeoff before it becomes an estimate draft.</summary>
public sealed record CadTakeoffReview(int Rows, IReadOnlyList<string> MatchedFloors, IReadOnlyList<string> UnmatchedFloors,
    bool AlreadyImported, bool RevisesImportedDrawing)
{
    /// <summary>Compares the CAD floors with the project's levels and its earlier imports. Nothing is changed.</summary>
    public static CadTakeoffReview Build(CadTakeoffBatch batch, ProjectProfile profile)
    {
        var levels = (profile.BuildingSetup?.Buildings ?? []).SelectMany(building => building.Levels)
            .Select(level => Normal(level.Name)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var floors = batch.Rows.Select(row => row.Floor.Trim()).Where(floor => floor.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToArray();
        var already = (profile.CadTakeoffImports ?? []).Contains(batch.ContentHash, StringComparer.OrdinalIgnoreCase);
        var revises = !already && (profile.CadTakeoffDrawings ?? []).Contains(batch.DrawingId.ToString("D"), StringComparer.OrdinalIgnoreCase);
        return new(batch.Rows.Count, floors.Where(floor => levels.Contains(Normal(floor))).ToArray(),
            floors.Where(floor => !levels.Contains(Normal(floor))).ToArray(), already, revises);
    }

    private static string Normal(string value) => value.Trim();

    public string Describe()
    {
        var lines = new List<string>();
        if (AlreadyImported) lines.Add("This exact CAD file was already imported into the project. It cannot be imported again.");
        else if (RevisesImportedDrawing)
            lines.Add("This drawing was imported before and its content has changed. Review the quantities as a new revision; earlier estimates are not altered.");
        lines.Add(UnmatchedFloors.Count == 0
            ? $"All {MatchedFloors.Count} CAD floor(s) match a project level."
            : $"{UnmatchedFloors.Count} CAD floor(s) match no project level and keep the CAD name: {string.Join(", ", UnmatchedFloors)}.");
        return string.Join(" ", lines);
    }
}
