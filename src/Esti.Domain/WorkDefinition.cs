namespace Esti.Domain;

public sealed record WorkDefinition(string Id, long Version, string Name, string Unit, string Catalogue,
    string Edition, string Source, string Rights, string CreatedUtc)
{
    public WorkDefinition() : this("", 0, "", "", "", "", "", "", "") { }
    public string Code { get; init; } = "";
    public string Currency { get; init; } = "";
    public string Rate { get; init; } = "";
    public string OriginalRate { get; init; } = "";
    public string OriginalUnit { get; init; } = "";
    public string Label => Code.Length == 0 ? $"{Name} · {Unit} · v{Version} · {Catalogue} {Edition}"
        : $"{Code} · {Name} · {RateLabel} · {Catalogue} {Edition}";

    private string RateLabel => Rate.Length == 0 ? "Unpriced"
        : Unit.Length == 0 ? $"{Rupee.Symbol} {Rate} (unit unspecified)" : $"{Rupee.Symbol} {Rate}/{Unit}";
}
