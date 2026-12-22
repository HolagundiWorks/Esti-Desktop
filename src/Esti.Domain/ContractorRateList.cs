namespace Esti.Domain;

/// <summary>One agreed rate in a contractor's rate list. <see cref="ItemId"/> is the SOR row it prices, when known.</summary>
public sealed record ContractorRateLine(string Code, string Description, string Unit, decimal Rate, string ItemId = "")
{
    [System.Text.Json.Serialization.JsonIgnore]
    public string Key => ItemId.Length > 0 ? ItemId : $"{Code}|{Unit}".ToUpperInvariant();

    public bool Prices(AgreementWork work) => ItemId.Length > 0 ? ItemId == work.SourceId
        : Code.Equals(work.Code, StringComparison.OrdinalIgnoreCase) && Unit.Equals(work.Unit, StringComparison.OrdinalIgnoreCase);
}

/// <summary>A published contractor rate list. Published versions are never changed; a correction is a new version.</summary>
public sealed record ContractorRateVersion(int Number, string Note, DateTimeOffset PublishedAt, IReadOnlyList<ContractorRateLine> Lines)
{
    public const int MaxLines = 5_000;

    [System.Text.Json.Serialization.JsonIgnore]
    public string Label => $"v{Number} · {PublishedAt.ToLocalTime():d MMM yyyy}" + (Note.Length > 0 ? $" · {Note}" : "");

    public static IReadOnlyList<ContractorRateLine> Validate(IReadOnlyList<ContractorRateLine> lines)
    {
        if (lines.Count is 0 or > MaxLines) throw new ArgumentException($"A rate list needs 1 to {MaxLines:N0} rates.");
        var trimmed = lines.Select(line => line with { Code = line.Code?.Trim() ?? "", Description = line.Description?.Trim() ?? "",
            Unit = line.Unit?.Trim() ?? "", ItemId = line.ItemId?.Trim() ?? "" }).ToArray();
        if (trimmed.Any(line => line.Code.Length == 0 || line.Unit.Length == 0 || line.Rate < 0))
            throw new ArgumentException("Every rate needs a code, a unit and a nonnegative amount.");
        var repeated = trimmed.GroupBy(line => line.Key, StringComparer.OrdinalIgnoreCase).FirstOrDefault(group => group.Count() > 1);
        if (repeated is not null) throw new ArgumentException($"Work {repeated.First().Code} is listed more than once.");
        return trimmed;
    }
}

public static class ContractorRates
{
    /// <summary>The rate for a tender item, matched on work code and billing unit, or null when the list has none.</summary>
    public static decimal? Find(IReadOnlyList<ContractorRateLine> lines, string code, string unit) => code.Length == 0 ? null
        : lines.FirstOrDefault(line => line.Code.Equals(code, StringComparison.OrdinalIgnoreCase)
            && line.Unit.Equals(unit, StringComparison.OrdinalIgnoreCase))?.Rate;
}
