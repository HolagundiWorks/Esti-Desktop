using Esti.Domain;

namespace Esti.Infrastructure;

public static class DxfTotals
{
    /// <summary>
    /// The length, area or count of every shape on a layer, in m, m² or each. Area takes closed shapes only.
    /// </summary>
    public static decimal Total(this DxfTakeoff drawing, string layer, string measure, decimal metresPerUnit)
    {
        var shapes = drawing.Paths.Where(path => path.Layer == layer).ToArray();
        if (measure == "Count") return shapes.Length;
        var chosen = measure == "Area" ? shapes.Where(path => path.Closed && path.Points.Count >= 3).ToArray()
            : shapes.Where(path => path.Points.Count >= 2).ToArray();
        if (chosen.Length == 0)
            throw new ArgumentException(measure == "Area" ? "That layer has no closed shapes." : "That layer has no lines.");
        return chosen.Sum(path => new DrawingEvidence("layer", "", 1, measure, measure == "Area" ? "m²" : "m",
            metresPerUnit, path.Points).Quantity());
    }
}
