namespace Esti.Domain;

public sealed record ProjectSpecification(string SourceId, string Code, string Specification, string Unit, string Source,
    string Category, IReadOnlyList<string> ParentSpecifications)
{
    public WorkDefinition? CatalogueWork { get; init; }
}

public sealed record AgreementWork(string SourceId, string Code, string Specification, string Unit, string Source,
    IReadOnlyList<string> ParentSpecifications, decimal? BaseRate, decimal? OverrideRate)
{
    public decimal? Rate => OverrideRate ?? BaseRate;
}

public sealed record AgreementSchedule(string Contractor, string BaseVersion, long Revision,
    IReadOnlyList<AgreementWork> Works, string? FrozenVersion = null)
{
    public bool IsFrozen => FrozenVersion is not null;
    public string? ContractorCode { get; init; }
    public IReadOnlyList<AgreementSchedule> PreviousVersions { get; init; } = [];

    public IEnumerable<AgreementSchedule> FrozenVersions() =>
        IsFrozen ? PreviousVersions.Append(this) : PreviousVersions;
}
