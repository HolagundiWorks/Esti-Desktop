using Esti.Domain;

namespace Esti.Application;

/// <summary>What removing an assembly does to its work item: the measured quantity now, the quantity after, and the manual rows that stay.</summary>
public sealed record AssemblyRemovalImpact(decimal? Before, decimal? After, string Unit, int ManualRows)
{
    public string Describe() =>
        $"The measured quantity changes from {Format(Before)} to {Format(After)} {Unit}. " +
        (ManualRows == 0 ? "No manual measurement rows remain, so the item will need new measurements before it can be issued."
            : $"{ManualRows} manual measurement row(s) are kept.");

    private static string Format(decimal? value) => value?.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) ?? "unresolved";
}

public static class AssemblyImpact
{
    /// <summary>The effect of removing the assembly and the row it generates, without changing the draft.</summary>
    public static AssemblyRemovalImpact OfRemoving(DraftItem item)
    {
        var remaining = item.Rows.Where(row => !row.AssemblyOutput).ToArray();
        var after = item with { Assembly = null, Rows = remaining };
        return new(Net(item), remaining.Length == 0 ? 0m : Net(after), MeasurementTemplate.Find(item.Template).Unit, remaining.Length);
    }

    private static decimal? Net(DraftItem item) => MeasurementCalculator.Calculate(item).Net;
}
